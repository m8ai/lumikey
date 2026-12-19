namespace Lumikey.Core.Via;

/// <summary>
/// Effektliste der VIA-Firmware. Die Nummer eines Effekts ist sein Index in der Liste,
/// 0 bedeutet "aus". Die Reihenfolge hängt davon ab, welche Effekte in die Firmware kompiliert
/// wurden; die Liste hier entspricht der Standard-Firmware von Keychron (Q-, V-, K-Pro-Serie).
/// </summary>
public static class ViaEffects
{
    public const int Off = 0;
    public const int SolidColor = 1;

    public static IReadOnlyList<string> Keychron { get; } =
    [
        "Aus",
        "Einfarbig",
        "Atmen",
        "Band Spiral Val",
        "Farbzyklus (alle)",
        "Farbzyklus links–rechts",
        "Farbzyklus oben–unten",
        "Regenbogen-Chevron",
        "Farbzyklus außen–innen",
        "Farbzyklus außen–innen (doppelt)",
        "Farbzyklus Windrad",
        "Farbzyklus Spirale",
        "Doppel-Leuchtfeuer",
        "Regenbogen-Leuchtfeuer",
        "Jellybean-Regentropfen",
        "Pixelregen",
        "Tipp-Heatmap",
        "Digitaler Regen",
        "Reaktiv einfach",
        "Reaktiv Multiwide",
        "Reaktiv Multinexus",
        "Splash",
        "Solid Splash",
    ];

    public const int Breathing = 2;
    public const int CycleAll = 4;
    public const int CycleLeftRight = 5;

    public static string NameOf(int effect) =>
        effect >= 0 && effect < Keychron.Count ? Keychron[effect] : $"Effekt {effect}";
}
