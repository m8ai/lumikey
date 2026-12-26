using Lumikey.Core.Services;
using Lumikey.Core.Via;
using Windows.Devices.Enumeration;

namespace Lumikey.App.Hardware;

/// <summary>Eine angeschlossene Tastatur mit VIA-Schnittstelle.</summary>
public sealed class DetectedKeyboard
{
    public required string Key { get; init; }
    public required string Name { get; init; }

    /// <summary>Geräteschnittstelle für VIA (Raw HID, Usage Page 0xFF60).</summary>
    public required string ViaDevicePath { get; init; }

    /// <summary>USB-Herstellerkennung (VID), falls bekannt.</summary>
    public int? VendorId { get; init; }

    /// <summary>USB-Produktkennung (PID), falls bekannt.</summary>
    public int? ProductId { get; init; }

    public string HardwareId => VendorId is { } v && ProductId is { } p ? $"VID {v:X4} / PID {p:X4}" : "–";
}

/// <summary>
/// Findet angeschlossene Tastaturen mit VIA-Schnittstelle über die Windows-Geräteverwaltung.
/// Schlüssel ist die Container-ID des physischen Geräts. Von allen anderen Tastaturen wird nur die USB-Kennung gemeldet,
/// damit der Reiter „RGB Shortcuts“ ihre Anleitung als angeschlossen markieren kann.
/// </summary>
public sealed class KeyboardDiscovery : IDisposable
{
    private const string ContainerIdProperty = "System.Devices.ContainerId";

    private readonly object _gate = new();
    private readonly Dictionary<string, DeviceInformation> _devices = [];
    private readonly Dictionary<string, DeviceInformation> _allKeyboards = [];
    private readonly Dictionary<Guid, string> _containerNames = [];
    private DeviceWatcher? _watcher;
    private DeviceWatcher? _allWatcher;
    private CancellationTokenSource? _rebuildDelay;

    /// <summary>Wird (auf einem Hintergrund-Thread) ausgelöst, wenn sich etwas geändert hat: VIA-Tastaturen und USB-Kennungen aller Tastaturen.</summary>
    public event Action<IReadOnlyList<DetectedKeyboard>, IReadOnlySet<(int Vid, int Pid)>>? KeyboardsChanged;

    public void Start()
    {
        _watcher = DeviceInformation.CreateWatcher(
            HidSelector(ViaProtocol.RawHidUsagePage, ViaProtocol.RawHidUsage), [ContainerIdProperty]);
        Hook(_watcher, _devices);
        _watcher.Start();

        // Usage Page 1, Usage 6 = jede HID-Tastatur
        _allWatcher = DeviceInformation.CreateWatcher(HidSelector(0x01, 0x06), [ContainerIdProperty]);
        Hook(_allWatcher, _allKeyboards);
        _allWatcher.Start();
    }

    /// <summary>Erzwingt eine neue Suche.</summary>
    public void Refresh()
    {
        Stop();
        lock (_gate)
        {
            _devices.Clear();
            _allKeyboards.Clear();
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
                    KeyboardsChanged?.Invoke(list, ConnectedUsbIds());
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private HashSet<(int Vid, int Pid)> ConnectedUsbIds()
    {
        var ids = new HashSet<(int, int)>();
        lock (_gate)
        {
            foreach (var path in _allKeyboards.Keys)
            {
                if (LightingGuides.IdsFromDevicePath(path) is ({ } vid, { } pid))
                {
                    ids.Add((vid, pid));
                }
            }
        }

        return ids;
    }

    private async Task<IReadOnlyList<DetectedKeyboard>> BuildAsync()
    {
        List<DeviceInformation> devices;
        lock (_gate)
        {
            devices = [.. _devices.Values];
        }

        var result = new Dictionary<string, DetectedKeyboard>(StringComparer.OrdinalIgnoreCase);
        foreach (var info in devices)
        {
            var key = KeyFor(info, out var container);
            var (vendorId, productId) = LightingGuides.IdsFromDevicePath(info.Id);
            result[key] = new DetectedKeyboard
            {
                Key = key,
                Name = await NameForAsync(info, container),
                ViaDevicePath = info.Id,
                VendorId = vendorId,
                ProductId = productId,
            };
        }

        return result.Values.OrderBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static string KeyFor(DeviceInformation info, out Guid? container)
    {
        container = info.Properties.TryGetValue(ContainerIdProperty, out var value) && value is Guid g ? g : null;
        return container is { } c ? c.ToString("B") : info.Id;
    }

    private async Task<string> NameForAsync(DeviceInformation info, Guid? container)
    {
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

    private void Stop()
    {
        foreach (var watcher in new[] { _watcher, _allWatcher })
        {
            if (watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted })
            {
                watcher.Stop();
            }
        }

        _watcher = null;
        _allWatcher = null;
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
