using Windows.Devices.Enumeration;
using Windows.Devices.Lights;

namespace Lumikey.App.Hardware;

/// <summary>Eine aktuell angeschlossene Tastatur.</summary>
public sealed class DetectedKeyboard
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public LampArray? LampArray { get; init; }

    /// <summary>Geräteschnittstelle für VIA (Raw HID, Usage Page 0xFF60), falls vorhanden.</summary>
    public string? ViaDevicePath { get; init; }

    /// <summary>USB-Herstellerkennung (VID), falls bekannt.</summary>
    public int? VendorId { get; init; }

    /// <summary>USB-Produktkennung (PID), falls bekannt.</summary>
    public int? ProductId { get; init; }

    public bool SupportsRgb => LampArray is not null;
    public int LampCount => LampArray?.LampCount ?? 0;
    public string HardwareId => VendorId is { } v && ProductId is { } p ? $"VID {v:X4} / PID {p:X4}" : "–";
}

/// <summary>
/// Findet angeschlossene Tastaturen über die Windows-Geräteverwaltung:
/// alle HID-Tastaturen und zusätzlich alle Dynamic-Lighting-Geräte (LampArray) vom Typ Tastatur.
/// Einträge desselben physischen Geräts werden über die Container-ID zusammengefasst.
/// </summary>
public sealed class KeyboardDiscovery : IDisposable
{
    private const string ContainerIdProperty = "System.Devices.ContainerId";

    /// <summary>Container-ID, die Windows für fest eingebaute Geräte (z. B. Laptop-Tastatur) verwendet.</summary>
    private static readonly Guid BuiltInContainer = Guid.Parse("00000000-0000-0000-ffff-ffffffffffff");

    private readonly object _gate = new();
    private readonly Dictionary<string, DeviceInformation> _hidDevices = [];
    private readonly Dictionary<string, DeviceInformation> _lampDevices = [];
    private readonly Dictionary<string, DeviceInformation> _viaDevices = [];
    private readonly Dictionary<string, LampArray?> _lampArrays = [];
    private readonly Dictionary<Guid, string> _containerNames = [];
    private DeviceWatcher? _hidWatcher;
    private DeviceWatcher? _lampWatcher;
    private DeviceWatcher? _viaWatcher;
    private CancellationTokenSource? _rebuildDelay;

    /// <summary>Wird (auf einem Hintergrund-Thread) ausgelöst, wenn sich die Liste geändert hat.</summary>
    public event Action<IReadOnlyList<DetectedKeyboard>>? KeyboardsChanged;

    public void Start()
    {
        string[] props = [ContainerIdProperty];

        _hidWatcher = DeviceInformation.CreateWatcher(HidSelector(0x0001, 0x0006), props);
        _lampWatcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector(), props);

        _viaWatcher = DeviceInformation.CreateWatcher(
            HidSelector(Lumikey.Core.Via.ViaProtocol.RawHidUsagePage, Lumikey.Core.Via.ViaProtocol.RawHidUsage), props);

        Hook(_hidWatcher, _hidDevices);
        Hook(_lampWatcher, _lampDevices);
        Hook(_viaWatcher, _viaDevices);

        _hidWatcher.Start();
        _lampWatcher.Start();
        _viaWatcher.Start();
    }

    /// <summary>Erzwingt eine neue Suche.</summary>
    public void Refresh()
    {
        Stop();
        lock (_gate)
        {
            _hidDevices.Clear();
            _lampDevices.Clear();
            _viaDevices.Clear();
        }

        Start();
    }

    /// <summary>
    /// Gleicher Suchausdruck wie HidDevice.GetDeviceSelector(usagePage, usageId): alle aktiven HID-Schnittstellen
    /// mit dieser Verwendung. Selbst gebaut, damit die HID-API von Windows nicht eingebunden werden muss.
    /// </summary>
    internal static string HidSelector(int usagePage, int usageId) =>
        "System.Devices.InterfaceClassGuid:=\"{4D1E55B2-F16F-11CF-88CB-001111000030}\" AND " +
        "System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True AND " +
        $"System.DeviceInterface.Hid.UsagePage:={usagePage} AND System.DeviceInterface.Hid.UsageId:={usageId}";

    private void Hook(DeviceWatcher watcher, Dictionary<string, DeviceInformation> target)
    {
        watcher.Added += (_, info) =>
        {
            lock (_gate)
            {
                target[info.Id] = info;
            }

            ScheduleRebuild();
        };
        watcher.Updated += (_, update) =>
        {
            lock (_gate)
            {
                if (target.TryGetValue(update.Id, out var info))
                {
                    info.Update(update);
                }
            }

            ScheduleRebuild();
        };
        watcher.Removed += (_, update) =>
        {
            lock (_gate)
            {
                target.Remove(update.Id);
            }

            ScheduleRebuild();
        };
        watcher.EnumerationCompleted += (_, _) => ScheduleRebuild();
    }

    /// <summary>Fasst viele schnell aufeinanderfolgende Ereignisse zu einem Neuaufbau zusammen.</summary>
    private void ScheduleRebuild()
    {
        CancellationTokenSource cts;
        lock (_gate)
        {
            _rebuildDelay?.Cancel();
            cts = _rebuildDelay = new CancellationTokenSource();
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(250, cts.Token);
                var list = await BuildAsync();
                if (!cts.IsCancellationRequested)
                {
                    KeyboardsChanged?.Invoke(list);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private async Task<IReadOnlyList<DetectedKeyboard>> BuildAsync()
    {
        List<DeviceInformation> hid;
        List<DeviceInformation> lamps;
        List<DeviceInformation> via;
        lock (_gate)
        {
            hid = [.. _hidDevices.Values];
            lamps = [.. _lampDevices.Values];
            via = [.. _viaDevices.Values];
        }

        var result = new Dictionary<string, (string Name, LampArray? Lamps)>(StringComparer.OrdinalIgnoreCase);
        var viaPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var usbIds = new Dictionary<string, (int? Vid, int? Pid)>(StringComparer.OrdinalIgnoreCase);
        foreach (var info in hid.Concat(via))
        {
            var ids = Lumikey.Core.Services.LightingGuides.IdsFromDevicePath(info.Id);
            if (ids.VendorId is not null)
            {
                usbIds.TryAdd(KeyFor(info, out _), ids);
            }
        }

        foreach (var info in via)
        {
            viaPaths[KeyFor(info, out _)] = info.Id;
        }

        foreach (var info in lamps)
        {
            var lampArray = await GetLampArrayAsync(info.Id);
            if (lampArray is null || lampArray.LampArrayKind != LampArrayKind.Keyboard)
            {
                continue;
            }

            var key = KeyFor(info, out var container);
            var name = await NameForAsync(info, container);
            result[key] = (name, lampArray);
            usbIds[key] = (lampArray.HardwareVendorId, lampArray.HardwareProductId);
        }

        foreach (var info in hid)
        {
            var key = KeyFor(info, out var container);
            if (result.ContainsKey(key))
            {
                continue;
            }

            result[key] = (await NameForAsync(info, container), null);
        }

        // VIA-Schnittstelle ohne erkannte Tastatur-Schnittstelle (selten) trotzdem aufnehmen.
        foreach (var info in via)
        {
            var key = KeyFor(info, out var container);
            if (!result.ContainsKey(key))
            {
                result[key] = (await NameForAsync(info, container), null);
            }
        }

        return result
            .Select(kv => new DetectedKeyboard
            {
                Key = kv.Key,
                Name = kv.Value.Name,
                LampArray = kv.Value.Lamps,
                ViaDevicePath = viaPaths.GetValueOrDefault(kv.Key),
                VendorId = usbIds.TryGetValue(kv.Key, out var ids) ? ids.Vid : null,
                ProductId = usbIds.TryGetValue(kv.Key, out var ids2) ? ids2.Pid : null,
            })
            .OrderByDescending(k => k.SupportsRgb)
            .ThenBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string KeyFor(DeviceInformation info, out Guid? container)
    {
        container = info.Properties.TryGetValue(ContainerIdProperty, out var value) && value is Guid g ? g : null;
        return container is { } c ? c.ToString("B") : info.Id;
    }

    private async Task<string> NameForAsync(DeviceInformation info, Guid? container)
    {
        if (container == BuiltInContainer)
        {
            return "Integrierte Tastatur";
        }

        if (container is { } c)
        {
            lock (_gate)
            {
                if (_containerNames.TryGetValue(c, out var cached))
                {
                    return cached;
                }
            }

            try
            {
                var containerInfo = await DeviceInformation.CreateFromIdAsync(
                    c.ToString("B"), [], DeviceInformationKind.DeviceContainer);
                if (!string.IsNullOrWhiteSpace(containerInfo.Name))
                {
                    lock (_gate)
                    {
                        _containerNames[c] = containerInfo.Name;
                    }

                    return containerInfo.Name;
                }
            }
            catch (Exception)
            {
                // Container-Name nicht lesbar – Gerätenamen verwenden.
            }
        }

        return string.IsNullOrWhiteSpace(info.Name) ? "Unbekannte Tastatur" : info.Name;
    }

    private async Task<LampArray?> GetLampArrayAsync(string id)
    {
        lock (_gate)
        {
            if (_lampArrays.TryGetValue(id, out var cached))
            {
                return cached;
            }
        }

        LampArray? lampArray = null;
        try
        {
            lampArray = await LampArray.FromIdAsync(id);
        }
        catch (Exception)
        {
            // Gerät gerade nicht zugreifbar – beim nächsten Durchlauf erneut versuchen.
            return null;
        }

        lock (_gate)
        {
            _lampArrays[id] = lampArray;
        }

        return lampArray;
    }

    private void Stop()
    {
        foreach (var watcher in new[] { _hidWatcher, _lampWatcher, _viaWatcher })
        {
            if (watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted })
            {
                watcher.Stop();
            }
        }

        _hidWatcher = null;
        _lampWatcher = null;
        _viaWatcher = null;
    }

    public void Dispose()
    {
        Stop();
        lock (_gate)
        {
            _rebuildDelay?.Cancel();
        }
    }
}
