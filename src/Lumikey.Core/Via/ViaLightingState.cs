using Lumikey.Core.Models;

namespace Lumikey.Core.Via;

/// <summary>Was an eine VIA-Tastatur gesendet wird. Die Tastatur berechnet den Effekt selbst.</summary>
public readonly record struct ViaLightingState(byte Effect, byte Speed, byte Brightness, byte Hue, byte Saturation)
{
    public bool IsOff => Effect == ViaEffects.Off;
}

/// <summary>Übersetzt ein Lumikey-Profil in die Einstellungen einer VIA-Tastatur.</summary>
public static class ViaStateMapper
{
    /// <summary>
    /// Effekt, Farbe, Helligkeit und Geschwindigkeit für die Tastatur.
    /// Einzeltastenfarben kennt VIA nicht; Farbverlauf und Zonen werden einfarbig (erste Farbe) dargestellt.
    /// Die Effektnummer kommt aus der Effektliste der Tastatur; kennt sie den gewünschten Effekt nicht,
    /// wird der passende automatische Effekt verwendet (notfalls "Einfarbig").
    /// </summary>
    public static ViaLightingState FromProfile(RgbProfile profile, bool enabled, ViaEffectCatalog catalog)
    {
        if (!enabled)
        {
            return new ViaLightingState(ViaEffects.Off, 0, 0, 0, 0);
        }

        var color = profile.Effect == EffectType.Zones && profile.ZoneColors.Count > 0
            ? profile.ZoneColors[0]
            : profile.PrimaryColor;
        var (hue, saturation, value) = ToHsv(color);

        var key = EffectKeyFor(profile, catalog);
        var effect = catalog.NumberOf(key) ?? 1;

        // VIA kennt Farbton + Sättigung; der Hellwert der Farbe wird bei einfarbigen Effekten
        // in die Helligkeit eingerechnet (dunkles Blau = Blau mit wenig Helligkeit).
        // Bei Farbzyklen bestimmt die Tastatur die Farbe – dann zählt nur die Helligkeit des Profils.
        var usesColorValue = key is ViaEffects.SolidColor or ViaEffects.Breathing;
        var brightness = profile.Brightness / 100.0 * (usesColorValue ? value : 1.0);

        return new ViaLightingState(
            Effect: (byte)Math.Clamp(effect, 1, 255),
            Speed: MapSpeed(profile.Speed),
            Brightness: (byte)Math.Round(Math.Clamp(brightness, 0, 1) * 255),
            Hue: (byte)Math.Round(hue / 360.0 * 255),
            Saturation: (byte)Math.Round(saturation * 255));
    }

    /// <summary>Gewählter Effekt, falls die Tastatur ihn kennt, sonst der automatische.</summary>
    public static string EffectKeyFor(RgbProfile profile, ViaEffectCatalog catalog)
    {
        if (profile.ViaEffect is { } chosen && catalog.NumberOf(chosen) is not null)
        {
            return chosen;
        }

        var automatic = AutomaticEffect(profile.Effect);
        return catalog.NumberOf(automatic) is not null ? automatic : ViaEffects.SolidColor;
    }

    /// <summary>
    /// Was eine VIA-Tastatur von diesem Profil nicht darstellen kann (VIA überträgt nur eine Farbe pro Effekt),
    /// oder null, wenn alles darstellbar ist.
    /// </summary>
    public static string? Limitation(RgbProfile profile)
    {
        var lost = new List<string>();
        if (profile.ViaEffect is null && profile.Effect == EffectType.Zones && profile.ZoneColors.Distinct().Count() > 1)
        {
            lost.Add("Zonen (es leuchtet die erste Zonenfarbe)");
        }

        if (profile.ViaEffect is null && profile.Effect == EffectType.Gradient && profile.PrimaryColor != profile.SecondaryColor)
        {
            lost.Add("Farbverlauf (es leuchtet die linke Farbe)");
        }

        if (profile.KeyColors.Count > 0)
        {
            lost.Add("Einzeltastenfarben (sie entfallen)");
        }

        return lost.Count == 0 ? null : string.Join(", ", lost);
    }

    public static string AutomaticEffect(EffectType effect) => effect switch
    {
        EffectType.Breathing => ViaEffects.Breathing,
        EffectType.SpectrumCycle => ViaEffects.CycleAll,
        EffectType.RainbowWave => ViaEffects.CycleLeftRight,
        _ => ViaEffects.SolidColor,
    };

    /// <summary>Lumikey-Geschwindigkeit 0,1–5 (1 = normal) → QMK 0–255 (128 = normal).</summary>
    public static byte MapSpeed(double speed)
    {
        speed = Math.Clamp(speed, RgbProfile.MinSpeed, RgbProfile.MaxSpeed);
        var value = speed <= 1
            ? (speed - RgbProfile.MinSpeed) / (1 - RgbProfile.MinSpeed) * 128
            : 128 + (speed - 1) / (RgbProfile.MaxSpeed - 1) * 127;
        return (byte)Math.Round(Math.Clamp(value, 0, 255));
    }

    /// <summary>RGB → Farbton (0–360), Sättigung (0–1), Hellwert (0–1).</summary>
    public static (double Hue, double Saturation, double Value) ToHsv(RgbColor color)
    {
        double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue = 0;
        if (delta > 0)
        {
            if (max == r)
            {
                hue = 60 * ((g - b) / delta % 6);
            }
            else if (max == g)
            {
                hue = 60 * ((b - r) / delta + 2);
            }
            else
            {
                hue = 60 * ((r - g) / delta + 4);
            }
        }

        if (hue < 0)
        {
            hue += 360;
        }

        var saturation = max == 0 ? 0 : delta / max;
        return (hue, saturation, max);
    }
}
