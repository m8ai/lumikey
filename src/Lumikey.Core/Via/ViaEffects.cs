namespace Lumikey.Core.Via;

/// <summary>Ein Beleuchtungseffekt der QMK-Firmware: fester Schlüssel (QMK-Name) und deutscher Anzeigename.</summary>
public sealed record ViaEffectInfo(string Key, string Name);

/// <summary>
/// Effekte der QMK-Firmware. VIA überträgt Effekte als Nummer; welche Nummer zu welchem Effekt gehört,
/// hängt davon ab, welche Effekte in die Firmware kompiliert wurden (gezählt in QMK-Reihenfolge ab 1, 0 = aus).
/// Deshalb speichern Profile den Effekt als Schlüssel, und erst ein <see cref="ViaEffectCatalog"/>
/// der jeweiligen Tastatur macht daraus eine Nummer.
/// </summary>
public static class ViaEffects
{
    public const int Off = 0;

    public const string SolidColor = "solid_color";
    public const string Breathing = "breathing";
    public const string CycleAll = "cycle_all";
    public const string CycleLeftRight = "cycle_left_right";

    /// <summary>Alle bekannten Effekte in QMK-Reihenfolge (quantum/rgb_matrix/animations/rgb_matrix_effects.inc).</summary>
    public static IReadOnlyList<ViaEffectInfo> All { get; } =
    [
        new(SolidColor, "Einfarbig"),
        new("alphas_mods", "Buchstaben + Sondertasten"),
        new("gradient_up_down", "Verlauf oben–unten"),
        new("gradient_left_right", "Verlauf links–rechts"),
        new(Breathing, "Atmen"),
        new("band_sat", "Band (Sättigung)"),
        new("band_val", "Band (Helligkeit)"),
        new("band_pinwheel_sat", "Band Windrad (Sättigung)"),
        new("band_pinwheel_val", "Band Windrad (Helligkeit)"),
        new("band_spiral_sat", "Band Spirale (Sättigung)"),
        new("band_spiral_val", "Band Spirale (Helligkeit)"),
        new(CycleAll, "Farbzyklus (alle)"),
        new(CycleLeftRight, "Farbzyklus links–rechts"),
        new("cycle_up_down", "Farbzyklus oben–unten"),
        new("rainbow_moving_chevron", "Regenbogen-Chevron"),
        new("cycle_out_in", "Farbzyklus außen–innen"),
        new("cycle_out_in_dual", "Farbzyklus außen–innen (doppelt)"),
        new("cycle_pinwheel", "Farbzyklus Windrad"),
        new("cycle_spiral", "Farbzyklus Spirale"),
        new("dual_beacon", "Doppel-Leuchtfeuer"),
        new("rainbow_beacon", "Regenbogen-Leuchtfeuer"),
        new("rainbow_pinwheels", "Regenbogen-Windräder"),
        new("raindrops", "Regentropfen"),
        new("jellybean_raindrops", "Jellybean-Regentropfen"),
        new("hue_breathing", "Farbton atmen"),
        new("hue_pendulum", "Farbton-Pendel"),
        new("hue_wave", "Farbton-Welle"),
        new("pixel_rain", "Pixelregen"),
        new("pixel_flow", "Pixelfluss"),
        new("pixel_fractal", "Pixel-Fraktal"),
        new("typing_heatmap", "Tipp-Heatmap"),
        new("digital_rain", "Digitaler Regen"),
        new("solid_reactive_simple", "Reaktiv einfach"),
        new("solid_reactive", "Reaktiv"),
        new("solid_reactive_wide", "Reaktiv breit"),
        new("solid_reactive_multiwide", "Reaktiv Multiwide"),
        new("solid_reactive_cross", "Reaktiv Kreuz"),
        new("solid_reactive_multicross", "Reaktiv Multikreuz"),
        new("solid_reactive_nexus", "Reaktiv Nexus"),
        new("solid_reactive_multinexus", "Reaktiv Multinexus"),
        new("splash", "Splash"),
        new("multisplash", "Multisplash"),
        new("solid_splash", "Solid Splash"),
        new("solid_multisplash", "Solid Multisplash"),
    ];

    public static bool IsKnown(string? key) => key is not null && All.Any(e => e.Key == key);

    public static string NameOf(string key) => All.FirstOrDefault(e => e.Key == key)?.Name ?? key;
}

/// <summary>Welche Effekte eine Firmware enthält, in ihrer Reihenfolge. Nummer = Position + 1.</summary>
public sealed class ViaEffectCatalog
{
    private ViaEffectCatalog(string name, IReadOnlyList<string> keys)
    {
        Name = name;
        Keys = keys;
    }

    public string Name { get; }

    /// <summary>Effekt-Schlüssel; Index 0 entspricht Nummer 1.</summary>
    public IReadOnlyList<string> Keys { get; }

    /// <summary>VIA-Nummer des Effekts, oder null, wenn die Firmware ihn nicht enthält.</summary>
    public int? NumberOf(string key)
    {
        for (var i = 0; i < Keys.Count; i++)
        {
            if (Keys[i] == key)
            {
                return i + 1;
            }
        }

        return null;
    }

    public string? KeyOf(int number) => number >= 1 && number <= Keys.Count ? Keys[number - 1] : null;

    /// <summary>Standard-Firmware von Keychron (Q-, V-, K-Pro-Serie) und darauf aufbauende, z. B. Montech MKey PRO (22 Effekte).</summary>
    public static ViaEffectCatalog Keychron { get; } = new("Keychron",
    [
        ViaEffects.SolidColor, ViaEffects.Breathing, "band_spiral_val", ViaEffects.CycleAll, ViaEffects.CycleLeftRight,
        "cycle_up_down", "rainbow_moving_chevron", "cycle_out_in", "cycle_out_in_dual", "cycle_pinwheel", "cycle_spiral",
        "dual_beacon", "rainbow_beacon", "jellybean_raindrops", "pixel_rain", "typing_heatmap", "digital_rain",
        "solid_reactive_simple", "solid_reactive_multiwide", "solid_reactive_multinexus", "splash", "solid_splash",
    ]);

    /// <summary>
    /// QMK-Firmware mit allen Effekten, die ohne Tastendruck-Auswertung auskommen (30 Effekte),
    /// z. B. Ducky ProjectD 65/75 und Tinker 75.
    /// </summary>
    public static ViaEffectCatalog Qmk { get; } = new("QMK", ViaEffects.All
        .Select(e => e.Key)
        .TakeWhile(key => key != "typing_heatmap")
        .ToList());

    /// <summary>
    /// Katalog anhand der USB-Hersteller-ID. 0x3434 = Keychron; 0x362D = Montech MKey PRO (z. B. MK75DB),
    /// deren Firmware dieselbe Effektliste hat. Alle anderen: QMK-Standard.
    /// </summary>
    public static ViaEffectCatalog ForVendor(ushort vendorId) => vendorId is 0x3434 or 0x362D ? Keychron : Qmk;

    /// <summary>Liest die Hersteller-ID aus einem Windows-Gerätepfad ("...VID_3434&amp;PID_...").</summary>
    public static ushort? VendorIdFromDevicePath(string devicePath)
    {
        var index = devicePath.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
        return index >= 0 && index + 8 <= devicePath.Length
            && ushort.TryParse(devicePath.AsSpan(index + 4, 4), System.Globalization.NumberStyles.HexNumber, null, out var vid)
                ? vid
                : null;
    }
}
