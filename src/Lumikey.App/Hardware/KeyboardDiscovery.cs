using Lumikey.Core.Services;
using Lumikey.Core.Via;

namespace Lumikey.App.Hardware;

/// <summary>Eine angeschlossene Tastatur mit VIA-Schnittstelle.</summary>
public sealed record DetectedKeyboard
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
/// Findet angeschlossene Tastaturen mit VIA-Schnittstelle und meldet An- und Abstecken.
/// Schlüssel ist die Container-ID des physischen Geräts. Von allen anderen Tastaturen wird nur die USB-Kennung gemeldet,
/// damit der Reiter „RGB Shortcuts“ ihre Anleitung als angeschlossen markieren kann.
/// </summary>
public sealed class KeyboardDiscovery : IDisposable
{
    private readonly object _gate = new();
    private IDisposable? _watch;
    private CancellationTokenSource? _scanDelay;

    /// <summary>Wird (auf einem Hintergrund-Thread) nach jeder Suche ausgelöst: VIA-Tastaturen und USB-Kennungen aller Tastaturen.</summary>
    public event Action<IReadOnlyList<DetectedKeyboard>, IReadOnlySet<(int Vid, int Pid)>>? KeyboardsChanged;

    public void Start()
    {
        _watch = HidDevices.Watch(() => ScheduleScan(250));
        ScheduleScan(0);
    }

    /// <summary>Erzwingt eine neue Suche.</summary>
    public void Refresh() => ScheduleScan(0);

    /// <summary>Eine Tastatur meldet beim Anstecken mehrere Schnittstellen nacheinander: Die Wartezeit fasst sie zu einer Suche zusammen.</summary>
    private void ScheduleScan(int delayMilliseconds)
    {
        CancellationTokenSource cts;
        lock (_gate)
        {
            _scanDelay?.Cancel();
            cts = _scanDelay = new CancellationTokenSource();
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMilliseconds, cts.Token);
                var (keyboards, usbIds) = Scan();
                cts.Token.ThrowIfCancellationRequested();
                KeyboardsChanged?.Invoke(keyboards, usbIds);
            }
            catch (OperationCanceledException)
            {
                // Eine neuere Suche ist schon unterwegs.
            }
        });
    }

    private static (List<DetectedKeyboard> Keyboards, HashSet<(int Vid, int Pid)> UsbIds) Scan()
    {
        var keyboards = new Dictionary<string, DetectedKeyboard>(StringComparer.OrdinalIgnoreCase);
        var usbIds = new HashSet<(int, int)>();
        foreach (var device in HidDevices.List())
        {
            var (vendorId, productId) = LightingGuides.IdsFromDevicePath(device.Path);

            // Usage Page 1, Usage 6 = jede HID-Tastatur
            if (device.HasUsage(0x01, 0x06) && vendorId is { } vid && productId is { } pid)
            {
                usbIds.Add((vid, pid));
            }

            if (device.HasUsage(ViaProtocol.RawHidUsagePage, ViaProtocol.RawHidUsage))
            {
                var key = device.ContainerId?.ToString("B") ?? device.Path;
                keyboards[key] = new DetectedKeyboard
                {
                    Key = key,
                    Name = HidDevices.ProductName(device) ?? "Unbekannte Tastatur",
                    ViaDevicePath = device.Path,
                    VendorId = vendorId,
                    ProductId = productId,
                };
            }
        }

        return (keyboards.Values.OrderBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), usbIds);
    }

    public void Dispose()
    {
        _watch?.Dispose();
        lock (_gate)
        {
            _scanDelay?.Cancel();
        }
    }
}
