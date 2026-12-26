using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Lighting;

/// <summary>Eine Taste in der Vorschau: Position auf der Tastatur (normiert 0..1, links oben = 0/0).</summary>
public readonly record struct LampContext(double X, double Y);

/// <summary>
/// Ahmt die Firmware-Effekte für die Vorschau in der App nach. Es ist eine Annäherung:
/// Das echte Bild berechnet die Tastatur selbst.
/// </summary>
public static class EffectEngine
{
    /// <summary>Atemzüge pro Sekunde bei Geschwindigkeit 1.</summary>
    public const double BreathingHz = 0.25;

    /// <summary>Grad Farbton pro Sekunde bei Geschwindigkeit 1.</summary>
    public const double HueDegreesPerSecond = 60;

    /// <summary>Seitenverhältnis der Tastatur, damit Kreise und Spiralen rund aussehen.</summary>
    private const double Aspect = 0.35;

    public static bool IsAnimated(RgbProfile profile) => ViaEffects.Get(profile.Effect).IsAnimated;

    public static RgbColor ComputeColor(RgbProfile profile, LampContext lamp, double timeSeconds) =>
        ComputeEffect(profile, lamp, timeSeconds * Math.Clamp(profile.Speed, RgbProfile.MinSpeed, RgbProfile.MaxSpeed))
            .Scale(profile.Brightness / 100.0);

    /// <param name="t">Zeit in Sekunden, bereits mit der Geschwindigkeit verrechnet.</param>
    private static RgbColor ComputeEffect(RgbProfile profile, LampContext lamp, double t)
    {
        var color = profile.Color;
        var (hue, sat, val) = ViaStateMapper.ToHsv(color);
        var x = Math.Clamp(lamp.X, 0, 1);
        var y = Math.Clamp(lamp.Y, 0, 1);
        double dx = x - 0.5, dy = (y - 0.5) * Aspect;
        var distance = Math.Sqrt(dx * dx + dy * dy) * 2;       // 0 = Mitte, 1 = Rand
        var angle = Math.Atan2(dy, dx) * 180 / Math.PI;         // Grad
        var spin = t * HueDegreesPerSecond * 2;                 // Grad

        RgbColor Rainbow(double degrees) => RgbColor.FromHsv(degrees);
        RgbColor Shifted(double degrees) => RgbColor.FromHsv(hue + degrees, sat, val);

        switch (profile.Effect)
        {
            case ViaEffects.Breathing:
                return color.Scale(0.5 - 0.5 * Math.Cos(2 * Math.PI * BreathingHz * t));
            case "gradient_up_down":
                return Shifted(y * 90);
            case "gradient_left_right":
                return Shifted(x * 180);

            case "band_val":
                return color.Scale(Band(x - t * 0.3));
            case "band_sat":
                return RgbColor.Lerp(RgbColor.White.Scale(val), color, Band(x - t * 0.3));
            case "band_pinwheel_val":
                return color.Scale(Band((angle - spin) / 360));
            case "band_pinwheel_sat":
                return RgbColor.Lerp(RgbColor.White.Scale(val), color, Band((angle - spin) / 360));
            case "band_spiral_val":
                return color.Scale(Band((angle - spin) / 360 + distance));
            case "band_spiral_sat":
                return RgbColor.Lerp(RgbColor.White.Scale(val), color, Band((angle - spin) / 360 + distance));

            case ViaEffects.CycleAll:
                return Rainbow(t * HueDegreesPerSecond);
            case ViaEffects.CycleLeftRight:
                return Rainbow(x * 360 - spin);
            case "cycle_up_down":
                return Rainbow(y * 360 - spin);
            case "rainbow_moving_chevron":
                return Rainbow((x + Math.Abs(y - 0.5) * 0.5) * 360 - spin);
            case "cycle_out_in":
                return Rainbow(distance * 360 + spin);
            case "cycle_out_in_dual":
                return Rainbow(Math.Abs(Math.Abs(dx) - 0.25) * 1080 + spin);
            case "cycle_pinwheel":
                return Rainbow(angle + spin);
            case "cycle_spiral":
                return Rainbow(distance * 360 - angle - spin);
            case "dual_beacon":
                return Rainbow((dx * Math.Cos(spin / 60) + dy * Math.Sin(spin / 60)) * 360);
            case "rainbow_beacon":
                return Rainbow((dx * Math.Cos(spin / 60) + dy * Math.Sin(spin / 60)) * 720 + spin);
            case "rainbow_pinwheels":
                return Rainbow(Math.Atan2(dy, Math.Abs(dx) - 0.25) * 180 / Math.PI + spin);

            case "hue_breathing":
                return Shifted(20 * Math.Sin(t));
            case "hue_pendulum":
                return Shifted(30 * Math.Sin(t) * (x - 0.5) * 2);
            case "hue_wave":
                return Shifted(24 * Math.Sin(2 * Math.PI * x - t * 2));

            case "raindrops":
                return Shifted(Noise(lamp, t) * 120);
            case "jellybean_raindrops":
                return RgbColor.FromHsv(Noise(lamp, t) * 360, 0.5 + 0.5 * Noise(lamp, t + 100));
            case "pixel_rain":
                return Noise(lamp, t) < 0.4 ? RgbColor.Black : Rainbow(Noise(lamp, t + 100) * 360);
            case "pixel_flow":
                return Noise(new LampContext(Math.Floor(x * 18), Math.Floor(y * 6)), Math.Floor(t * 4) - x * 4) < 0.4
                    ? RgbColor.Black : Rainbow(Noise(lamp, 0) * 360);
            case "pixel_fractal":
                return Noise(new LampContext(Math.Floor(Math.Abs(dx) * 18), Math.Floor(y * 6)), Math.Floor(t * 3)) < 0.5 ? RgbColor.Black : color;
            case "digital_rain":
                {
                    var fall = Fraction(y - t * 0.6 + Noise(new LampContext(Math.Floor(x * 18), 0), 0));
                    return fall > 0.93 ? RgbColor.White : new RgbColor(0, 255, 0).Scale((fall - 0.4) / 0.6);
                }

            case "typing_heatmap":
                {
                    // Oft gedrückte Tasten werden warm, die übrigen bleiben kühl oder dunkel.
                    var heat = Math.Clamp(1.1 - Math.Abs(dx + 0.1) * 3 - Math.Abs(y - 0.55) * 1.2, 0, 1);
                    return RgbColor.FromHsv(240 * (1 - heat), 1, Math.Min(1, heat * 2));
                }

            default:
                return ViaEffects.Get(profile.Effect).OnKeyPress ? KeyPress(profile.Effect, lamp, t) : color;
        }

        // Tipp-Effekte: Die Vorschau tut so, als würde alle 1,5 Sekunden irgendwo eine Taste gedrückt.
        RgbColor KeyPress(string effect, LampContext key, double time)
        {
            const double interval = 1.5;
            var press = Math.Floor(time / interval);
            var age = time / interval - press;
            double px = 0.1 + 0.6 * Hash(press, 1), py = 0.3 + 0.5 * Hash(press, 2);
            double ddx = Math.Abs(key.X - px), ddy = Math.Abs(key.Y - py) * Aspect;
            var away = Math.Sqrt(ddx * ddx + ddy * ddy);

            var level = effect switch
            {
                "splash" or "multisplash" or "solid_splash" or "solid_multisplash" =>
                    Math.Clamp(1 - Math.Abs(away - age) * 6, 0, 1) * (1 - age),
                "solid_reactive_wide" or "solid_reactive_multiwide" => Math.Clamp(1 - away * 6, 0, 1) * (1 - age),
                "solid_reactive_cross" or "solid_reactive_multicross" or "solid_reactive_nexus" or "solid_reactive_multinexus" =>
                    Math.Min(ddx, ddy) < 0.03 ? Math.Clamp(1 - away * 2.5, 0, 1) * (1 - age) : 0,
                _ => away < 0.04 ? 1 - age : 0,
            };
            return effect is "splash" or "multisplash" ? RgbColor.FromHsv(age * 360, 1, level) : color.Scale(level);
        }
    }

    /// <summary>Heller Streifen, der sich je Einheit einmal wiederholt.</summary>
    private static double Band(double position) => Math.Max(0, 1 - Math.Abs(Fraction(position) - 0.5) * 4);

    private static double Fraction(double value) => value - Math.Floor(value);

    /// <summary>Zufallswert je Taste, der etwa alle 1,5 Sekunden wechselt (je Taste zeitversetzt).</summary>
    private static double Noise(LampContext lamp, double t)
    {
        var seed = Hash(lamp.X * 97, lamp.Y * 57);
        return Hash(seed * 1000, Math.Floor(t / 1.5 + seed * 7));
    }

    private static double Hash(double a, double b) => Fraction(Math.Abs(Math.Sin(a * 12.9898 + b * 78.233) * 43758.5453));
}
