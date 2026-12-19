using System.Collections.Concurrent;
using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.App.Hardware;

/// <summary>
/// Verwaltet alle angeschlossenen VIA-Tastaturen (z. B. Keychron). Die Effekte laufen in der
/// Tastatur selbst; Lumikey überträgt nur Effekt, Farbe, Helligkeit und Geschwindigkeit, wenn sie sich ändern.
/// </summary>
public sealed class ViaService : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, Target> _targets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Fehlermeldungen (aus Hintergrund-Threads).</summary>
    public event Action<string>? Error;

    public bool IsAttached(string key) => _targets.ContainsKey(key);

    /// <summary>Effektliste der Tastatur (abhängig vom Hersteller), oder null, wenn sie nicht verbunden ist.</summary>
    public ViaEffectCatalog? CatalogOf(string key) => _targets.TryGetValue(key, out var target) ? target.Catalog : null;

    /// <summary>Öffnet die VIA-Schnittstelle und prüft die Firmware. Liefert null, wenn keine Beleuchtung steuerbar ist.</summary>
    public async Task<ViaCapabilities?> AttachAsync(string key, string devicePath)
    {
        if (_targets.TryGetValue(key, out var existing))
        {
            return existing.Client.Capabilities;
        }

        var transport = await Task.Run(() => HidRawTransport.Open(devicePath));
        if (transport is null)
        {
            return null;
        }

        try
        {
            var client = new ViaLightingClient(transport);
            var caps = await client.ProbeAsync();
            if (caps is null)
            {
                await transport.DisposeAsync();
                return null;
            }

            var vendor = ViaEffectCatalog.VendorIdFromDevicePath(devicePath);
            var catalog = vendor is { } vid ? ViaEffectCatalog.ForVendor(vid) : ViaEffectCatalog.Qmk;
            var target = new Target(transport, client, catalog);
            if (!_targets.TryAdd(key, target))
            {
                await transport.DisposeAsync();
                return _targets[key].Client.Capabilities;
            }

            return caps;
        }
        catch (Exception ex)
        {
            await transport.DisposeAsync();
            Error?.Invoke($"VIA-Tastatur konnte nicht geöffnet werden: {ex.Message}");
            return null;
        }
    }

    public void Detach(string key)
    {
        if (_targets.TryRemove(key, out var target))
        {
            _ = target.DisposeAsync().AsTask();
        }
    }

    /// <summary>Setzt den gewünschten Zustand; gesendet wird im Hintergrund, immer nur der neueste Stand.</summary>
    public void Apply(string key, RgbProfile profile, bool enabled, bool force = false)
    {
        if (_targets.TryGetValue(key, out var target))
        {
            target.Request(ViaStateMapper.FromProfile(profile, enabled, target.Catalog), force, msg => Error?.Invoke(msg));
        }
    }

    /// <summary>Speichert die aktuelle Beleuchtung dauerhaft in der Tastatur.</summary>
    public async Task SaveAsync(string key)
    {
        if (_targets.TryGetValue(key, out var target))
        {
            await target.SaveAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var key in _targets.Keys)
        {
            if (_targets.TryRemove(key, out var target))
            {
                await target.DisposeAsync();
            }
        }
    }

    private sealed class Target(HidRawTransport transport, ViaLightingClient client, ViaEffectCatalog catalog) : IAsyncDisposable
    {
        public ViaEffectCatalog Catalog { get; } = catalog;

        private readonly object _gate = new();
        private readonly SemaphoreSlim _io = new(1, 1);
        private ViaLightingState? _desired;
        private bool _force;
        private bool _pumping;

        public ViaLightingClient Client { get; } = client;

        public void Request(ViaLightingState state, bool force, Action<string> onError)
        {
            lock (_gate)
            {
                _desired = state;
                _force |= force;
                if (_pumping)
                {
                    return;
                }

                _pumping = true;
            }

            _ = Task.Run(() => PumpAsync(onError));
        }

        private async Task PumpAsync(Action<string> onError)
        {
            while (true)
            {
                ViaLightingState state;
                bool force;
                lock (_gate)
                {
                    if (_desired is not { } next)
                    {
                        _pumping = false;
                        return;
                    }

                    state = next;
                    force = _force;
                    _desired = null;
                    _force = false;
                }

                await _io.WaitAsync();
                try
                {
                    await Client.ApplyAsync(state, force);
                }
                catch (Exception ex)
                {
                    onError($"Beleuchtung konnte nicht übertragen werden: {ex.Message}");
                }
                finally
                {
                    _io.Release();
                }
            }
        }

        public async Task SaveAsync()
        {
            await _io.WaitAsync();
            try
            {
                await Client.SaveAsync();
            }
            finally
            {
                _io.Release();
            }
        }

        public ValueTask DisposeAsync() => transport.DisposeAsync();
    }
}
