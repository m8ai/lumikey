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
    /// Effekt, Farbe, Helligkeit und Geschwindigkeit für die Tastatur. Die Effektnummer kommt aus deren Effektliste;
    /// kennt sie den Effekt nicht, wird ein ähnlicher verwendet (<see cref="ViaEffectCatalog.Resolve"/>).
    /// </summary>
    public static ViaLightingState FromProfile(RgbProfile profile, bool enabled, ViaEffectCatalog catalog)
    {
        if (!enabled)
        {
            return new ViaLightingState(ViaEffects.Off, 0, 0, 0, 0);
        }

        var key = catalog.Resolve(profile.Effect);
        var (hue, saturation, value) = ToHsv(profile.Color);
        if (!ViaEffects.Get(key).UsesColor)
        {
            // Die Tastatur bestimmt die Farben selbst. Die Sättigung wirkt aber trotzdem:
            // Mit einer blassen Profilfarbe wäre der Regenbogen weiß.
            saturation = 1;
        }

        // VIA kennt Farbton + Sättigung; der Hellwert der Farbe wird bei einfarbigen Effekten
        // in die Helligkeit eingerechnet (dunkles Blau = Blau mit wenig Helligkeit).
        var usesColorValue = key is ViaEffects.SolidColor or ViaEffects.Breathing;
        var brightness = profile.Brightness / 100.0 * (usesColorValue ? value : 1.0);

        return new ViaLightingState(
            Effect: (byte)(catalog.NumberOf(key) ?? 1),
            Speed: MapSpeed(profile.Speed),
            Brightness: (byte)Math.Round(Math.Clamp(brightness, 0, 1) * 255),
            Hue: (byte)Math.Round(hue / 360.0 * 255),
            Saturation: (byte)Math.Round(saturation * 255));
    }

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
