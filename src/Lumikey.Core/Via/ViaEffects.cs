namespace Lumikey.Core.Via;

/// <summary>Ein Beleuchtungseffekt der QMK-Firmware.</summary>
/// <param name="Key">Fester Schlüssel (QMK-Name).</param>
/// <param name="Name">Deutscher Anzeigename.</param>
/// <param name="UsesColor">Verwendet die Farbe des Profils (sonst bestimmt die Tastatur die Farben selbst).</param>
/// <param name="OnKeyPress">Leuchtet nur beim Tippen.</param>
public sealed record ViaEffectInfo(string Key, string Name, bool UsesColor = true, bool OnKeyPress = false)
{
    /// <summary>Bewegt sich, hat also eine Geschwindigkeit.</summary>
    public bool IsAnimated => Key is not (ViaEffects.SolidColor or "alphas_mods");
}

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
        new(CycleAll, "Farbzyklus (alle)", UsesColor: false),
        new(CycleLeftRight, "Regenbogenwelle links–rechts", UsesColor: false),
        new("cycle_up_down", "Regenbogenwelle oben–unten", UsesColor: false),
        new("rainbow_moving_chevron", "Regenbogen-Chevron", UsesColor: false),
        new("cycle_out_in", "Farbzyklus außen–innen", UsesColor: false),
        new("cycle_out_in_dual", "Farbzyklus außen–innen (doppelt)", UsesColor: false),
        new("cycle_pinwheel", "Farbzyklus Windrad", UsesColor: false),
        new("cycle_spiral", "Farbzyklus Spirale", UsesColor: false),
        new("dual_beacon", "Doppel-Leuchtfeuer", UsesColor: false),
        new("rainbow_beacon", "Regenbogen-Leuchtfeuer", UsesColor: false),
        new("rainbow_pinwheels", "Regenbogen-Windräder", UsesColor: false),
        new("raindrops", "Regentropfen"),
        new("jellybean_raindrops", "Jellybean-Regentropfen", UsesColor: false),
        new("hue_breathing", "Farbton atmen"),
        new("hue_pendulum", "Farbton-Pendel"),
        new("hue_wave", "Farbton-Welle"),
        new("pixel_rain", "Pixelregen", UsesColor: false),
        new("pixel_flow", "Pixelfluss", UsesColor: false),
        new("pixel_fractal", "Pixel-Fraktal"),
        new("typing_heatmap", "Tipp-Heatmap", UsesColor: false, OnKeyPress: true),
        new("digital_rain", "Digitaler Regen", UsesColor: false),
        new("solid_reactive_simple", "Reaktiv einfach", OnKeyPress: true),
        new("solid_reactive", "Reaktiv", OnKeyPress: true),
        new("solid_reactive_wide", "Reaktiv breit", OnKeyPress: true),
        new("solid_reactive_multiwide", "Reaktiv Multiwide", OnKeyPress: true),
        new("solid_reactive_cross", "Reaktiv Kreuz", OnKeyPress: true),
        new("solid_reactive_multicross", "Reaktiv Multikreuz", OnKeyPress: true),
        new("solid_reactive_nexus", "Reaktiv Nexus", OnKeyPress: true),
        new("solid_reactive_multinexus", "Reaktiv Multinexus", OnKeyPress: true),
        new("splash", "Splash", UsesColor: false, OnKeyPress: true),
        new("multisplash", "Multisplash", UsesColor: false, OnKeyPress: true),
        new("solid_splash", "Solid Splash", OnKeyPress: true),
        new("solid_multisplash", "Solid Multisplash", OnKeyPress: true),
    ];

    public static bool IsKnown(string? key) => key is not null && All.Any(e => e.Key == key);

    /// <summary>Beschreibung des Effekts; unbekannte Schlüssel gelten als "Einfarbig".</summary>
    public static ViaEffectInfo Get(string key) => All.FirstOrDefault(e => e.Key == key) ?? All[0];

    public static string NameOf(string key) => Get(key).Name;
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

    /// <summary>Ältere Keychron-Firmware (VIA-Protokoll 10, z. B. V3) kennt nur die ersten 13 Effekte.</summary>
    public static ViaEffectCatalog KeychronOld { get; } = new("Keychron (ältere Firmware)", Keychron.Keys.Take(13).ToList());

    /// <summary>
    /// QMK-Firmware mit allen Effekten, die ohne Tastendruck-Auswertung auskommen (30 Effekte),
    /// z. B. Ducky ProjectD 65/75 und Tinker 75.
    /// </summary>
    public static ViaEffectCatalog Qmk { get; } = new("QMK", ViaEffects.All
        .Select(e => e.Key)
        .TakeWhile(key => key != "typing_heatmap")
        .ToList());

    /// <summary>
    /// Effektliste einer Tastatur. 0x3434 = Keychron; 0x362D = Montech MKey PRO (z. B. MK75DB), deren Firmware
    /// dieselbe Liste hat. Alle anderen: QMK-Standard.
    /// </summary>
    public static ViaEffectCatalog For(int? vendorId, int? protocolVersion) => vendorId switch
    {
        0x3434 when protocolVersion < ViaProtocol.FirstChannelProtocol => KeychronOld,
        0x3434 or 0x362D => Keychron,
        _ => Qmk,
    };

    /// <summary>Der gewünschte Effekt, falls die Tastatur ihn kennt, sonst der ähnlichste einfache.</summary>
    public string Resolve(string key) => NumberOf(key) is not null ? key
        : ViaEffects.Get(key).UsesColor ? ViaEffects.SolidColor : ViaEffects.CycleAll;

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
