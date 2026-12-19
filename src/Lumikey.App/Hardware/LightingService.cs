using System.Collections.Concurrent;
using System.Diagnostics;
using Lumikey.Core.Lighting;
using Lumikey.Core.Models;
using Windows.Devices.Lights;
using WinColor = Windows.UI.Color;

namespace Lumikey.App.Hardware;

/// <summary>
/// Steuert die LEDs aller RGB-Tastaturen über die Windows-API "Dynamic Lighting" (LampArray).
/// Läuft in einer eigenen Schleife im Hintergrund und berechnet die Farben mit der <see cref="EffectEngine"/>.
/// </summary>
public sealed class LightingService : IDisposable
{
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(250);

    private readonly ConcurrentDictionary<string, Target> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _cts = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Task _loop;
    private volatile int _fps;

    public LightingService(int framesPerSecond)
    {
        _fps = Math.Clamp(framesPerSecond, 10, 60);
        _loop = Task.Run(RunAsync);
    }

    /// <summary>Meldet Fehler aus der Hintergrundschleife (z. B. Gerät entfernt).</summary>
    public event Action<string>? Error;

    public void Attach(string key, LampArray lampArray)
    {
        if (_targets.TryGetValue(key, out var existing) && ReferenceEquals(existing.Lamps, lampArray))
        {
            return;
        }

        _targets[key] = new Target(lampArray);
    }

    public void Detach(string key) => _targets.TryRemove(key, out _);

    /// <summary>Setzt Profil und Ein/Aus für eine Tastatur. Das Profil wird als Kopie übernommen.</summary>
    public void Apply(string key, RgbProfile profile, bool enabled)
    {
        if (_targets.TryGetValue(key, out var target))
        {
            target.Profile = profile.Clone();
            target.Enabled = enabled;
            target.Dirty = true;
        }
    }

    public bool IsAvailable(string key) => _targets.TryGetValue(key, out var t) && SafeIsAvailable(t.Lamps);

    private async Task RunAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            var frameStart = _clock.Elapsed;
            foreach (var (key, target) in _targets)
            {
                try
                {
                    Render(target, frameStart.TotalSeconds);
                }
                catch (Exception ex)
                {
                    Error?.Invoke($"Beleuchtung konnte nicht gesetzt werden: {ex.Message}");
                    _targets.TryRemove(key, out _);
                }
            }

            // Ohne Dynamic-Lighting-Tastatur (z. B. nur VIA) gibt es nichts zu berechnen: selten nachsehen.
            var delay = _targets.IsEmpty
                ? IdleInterval
                : TimeSpan.FromSeconds(1.0 / _fps) - (_clock.Elapsed - frameStart);
            try
            {
                await Task.Delay(delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(1), _cts.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static void Render(Target target, double time)
    {
        var profile = target.Profile;
        if (profile is null)
        {
            return;
        }

        var lamps = target.Lamps;
        var available = SafeIsAvailable(lamps);
        if (available != target.WasAvailable)
        {
            // Steuerung wurde (wieder) freigegeben – Zustand neu senden.
            target.WasAvailable = available;
            target.Dirty = true;
        }

        if (!available)
        {
            return;
        }

        if (!target.Enabled)
        {
            if (target.Dirty)
            {
                Array.Fill(target.Buffer, default);
                lamps.SetColorsForIndices(target.Buffer, target.Indices);
                lamps.IsEnabled = false;
                target.Dirty = false;
            }

            return;
        }

        if (!lamps.IsEnabled)
        {
            lamps.IsEnabled = true;
            target.Dirty = true;
        }

        // Statische Profile nur bei Änderung bzw. einmal pro Sekunde senden.
        var animated = EffectEngine.IsAnimated(profile);
        if (!animated && !target.Dirty && time - target.LastSent < 1.0)
        {
            return;
        }

        for (var i = 0; i < target.Contexts.Length; i++)
        {
            var c = EffectEngine.ComputeColor(profile, target.Contexts[i], time);
            target.Buffer[i] = WinColor.FromArgb(255, c.R, c.G, c.B);
        }

        lamps.SetColorsForIndices(target.Buffer, target.Indices);
        target.LastSent = time;
        target.Dirty = false;
    }

    private static bool SafeIsAvailable(LampArray lamps)
    {
        try
        {
            return lamps.IsAvailable;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException)
        {
        }

        _cts.Dispose();
    }

    private sealed class Target
    {
        public Target(LampArray lamps)
        {
            Lamps = lamps;
            Contexts = BuildContexts(lamps);
            Indices = Enumerable.Range(0, Contexts.Length).ToArray();
            Buffer = new WinColor[Contexts.Length];
        }

        public LampArray Lamps { get; }
        public LampContext[] Contexts { get; }
        public int[] Indices { get; }
        public WinColor[] Buffer { get; }
        public volatile RgbProfile? Profile;
        public volatile bool Enabled = true;
        public volatile bool Dirty = true;
        public bool WasAvailable;
        public double LastSent = double.NegativeInfinity;

        /// <summary>Normiert die LED-Positionen auf 0..1 und ordnet ihnen Tastennamen zu.</summary>
        private static LampContext[] BuildContexts(LampArray lamps)
        {
            var count = lamps.LampCount;
            var box = lamps.BoundingBox;
            var names = new string?[count];

            var candidates = KeyboardLayout.GermanTkl.Keys.Select(k => k.Name)
                .Concat(Enum.GetNames<Windows.System.VirtualKey>());
            foreach (var name in candidates)
            {
                if (!KeyNames.TryGetVirtualKey(name, out var vk))
                {
                    continue;
                }

                foreach (var index in lamps.GetIndicesForKey(vk))
                {
                    if (index >= 0 && index < count)
                    {
                        names[index] ??= name;
                    }
                }
            }

            var contexts = new LampContext[count];
            for (var i = 0; i < count; i++)
            {
                var position = lamps.GetLampInfo(i).Position;
                var x = box.X > 0 ? position.X / box.X : (count > 1 ? (double)i / (count - 1) : 0);
                var y = box.Y > 0 ? position.Y / box.Y : 0.5;
                contexts[i] = new LampContext(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1), names[i]);
            }

            return contexts;
        }
    }
}
