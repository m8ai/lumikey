using Lumikey.Core.Models;

namespace Lumikey.Core.Lighting;

/// <summary>
/// Eine LED: Position auf der Tastatur (normiert 0..1, links oben = 0/0) und optional
/// der Name der Taste, zu der sie gehört.
/// </summary>
public readonly record struct LampContext(double X, double Y, string? KeyName = null);

/// <summary>
/// Berechnet die Farbe jeder LED für einen Zeitpunkt. Rein rechnerisch, ohne Hardware –
/// wird für die echte Tastatur und für die Vorschau in der App gleichermaßen genutzt.
/// </summary>
public static class EffectEngine
{
    /// <summary>Basisfrequenz in Hz bei Geschwindigkeit 1 für Atmen.</summary>
    public const double BreathingHz = 0.25;

    /// <summary>Grad Farbton pro Sekunde bei Geschwindigkeit 1.</summary>
    public const double HueDegreesPerSecond = 60;

    public static bool IsAnimated(RgbProfile profile) => profile.Effect is
        EffectType.Breathing or EffectType.SpectrumCycle or EffectType.RainbowWave;

    public static RgbColor ComputeColor(RgbProfile profile, LampContext lamp, double timeSeconds)
    {
        RgbColor color;
        if (lamp.KeyName is { } key && profile.KeyColors.TryGetValue(key, out var keyColor))
        {
            color = keyColor;
        }
        else
        {
            color = ComputeEffect(profile, lamp, timeSeconds);
        }

        return color.Scale(profile.Brightness / 100.0);
    }

    public static void ComputeFrame(RgbProfile profile, IReadOnlyList<LampContext> lamps, double timeSeconds, Span<RgbColor> output)
    {
        if (output.Length < lamps.Count)
        {
            throw new ArgumentException("Der Ausgabepuffer ist zu klein.", nameof(output));
        }

        for (var i = 0; i < lamps.Count; i++)
        {
            output[i] = ComputeColor(profile, lamps[i], timeSeconds);
        }
    }

    private static RgbColor ComputeEffect(RgbProfile p, LampContext lamp, double t)
    {
        var x = Math.Clamp(lamp.X, 0, 1);
        var speed = Math.Clamp(p.Speed, RgbProfile.MinSpeed, RgbProfile.MaxSpeed);

        switch (p.Effect)
        {
            case EffectType.Static:
                return p.PrimaryColor;

            case EffectType.Breathing:
                {
                    // 0 → Sekundärfarbe, 1 → Primärfarbe, weicher Kosinus-Verlauf
                    var level = 0.5 - 0.5 * Math.Cos(2 * Math.PI * BreathingHz * speed * t);
                    return RgbColor.Lerp(p.SecondaryColor, p.PrimaryColor, level);
                }

            case EffectType.SpectrumCycle:
                return RgbColor.FromHsv(t * HueDegreesPerSecond * speed);

            case EffectType.RainbowWave:
                return RgbColor.FromHsv(x * 360 - t * HueDegreesPerSecond * 2 * speed);

            case EffectType.Gradient:
                return RgbColor.Lerp(p.PrimaryColor, p.SecondaryColor, x);

            case EffectType.Zones:
                {
                    if (p.ZoneColors.Count == 0)
                    {
                        return p.PrimaryColor;
                    }

                    var index = Math.Min((int)(x * p.ZoneColors.Count), p.ZoneColors.Count - 1);
                    return p.ZoneColors[index];
                }

            default:
                return p.PrimaryColor;
        }
    }
}
