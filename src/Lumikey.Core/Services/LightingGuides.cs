using System.Text.RegularExpressions;

namespace Lumikey.Core.Services;

/// <summary>Art einer Zeile in einer Tastenkürzel-Anleitung.</summary>
public enum GuideLineKind
{
    /// <summary>Zwischenüberschrift ("# Text").</summary>
    Heading,

    /// <summary>Tastenkombination mit Wirkung ("Tasten | Wirkung").</summary>
    Shortcut,

    /// <summary>Freier Hinweistext.</summary>
    Note,
}

/// <summary>Eine angezeigte Zeile einer Anleitung.</summary>
public sealed record GuideLine(GuideLineKind Kind, string Text, string? Keys = null);

/// <summary>Mitgelieferte Anleitung für ein bestimmtes Tastaturmodell.</summary>
public sealed record BuiltInGuide(string Model, string Source, string Text);

/// <summary>
/// Anleitungen, mit welchen Tasten sich die Beleuchtung direkt an der Tastatur bedienen lässt.
/// Gedacht für Tastaturen, deren Beleuchtung Lumikey nicht selbst steuern kann.
/// </summary>
/// <remarks>
/// Textformat (eine Zeile je Eintrag):
/// <c># Überschrift</c>, <c>Tasten | Wirkung</c>, alle anderen Zeilen sind Hinweise. Leere Zeilen werden ignoriert.
/// </remarks>
public static partial class LightingGuides
{
    private const string CherryK5V2Text = """
        # Grundlagen
        Alle Einstellungen nimmst du direkt an der Tastatur vor: FN gedrückt halten und die Taste mit dem passenden Zusatz-Aufdruck drücken.
        FN halten | Zeigt an, welcher Beleuchtungsmodus gerade aktiv ist
        FN + LED ON/OFF (Feststelltaste) | Beleuchtung ein- oder ausschalten
        FN + USB 2/3 (3 Sekunden halten) | In den USB-3-Modus wechseln – maximale Helligkeit, nur an einem USB-3-Anschluss sinnvoll

        # Helligkeit und Geschwindigkeit
        FN + ☀+ | Heller (mehrmals drücken)
        FN + ☀− | Dunkler (mehrmals drücken)
        FN + E-SPEED + | Effekte schneller
        FN + E-SPEED - | Effekte langsamer

        # Effekte
        FN + Welle (≋) | Wellen-Effekte durchschalten (7 Varianten)
        FN + Fingerabdruck | Tipp-Effekte durchschalten (6 Varianten, die 7. schaltet sie aus). Tipp: Grundbeleuchtung dunkler stellen, dann sieht man sie besser.

        # Eigene Farben
        FN + K-LED | Eigene Farbeinstellungen anzeigen (aus K-COLOR und BG COLOR)
        FN + BG COLOR | Hintergrundfarbe aller Tasten wählen: Farbe auf der Palette antippen, Leertaste zeigt weitere Farben. Danach FN + K-LED.
        FN + K-COLOR | Einzelne Tasten färben: Wenn FN blinkt, die gewünschten Tasten drücken, dann FN. Farbe auf der Palette wählen (Leertaste = weitere Farben). Danach FN + K-LED.
        FN + K-MASK | Nur die mit K-COLOR gefärbten Tasten bleiben aktiv, alle anderen sind gesperrt
        FN + CLEAR ALL | Eigene Farbeinstellungen löschen (wechselt in den K-LED-Modus mit Tipp-Effekt)

        # Sonstiges
        FN + WIN LOCK | Windows-Taste sperren oder entsperren
        FN + FACTORY RESET (2 Sekunden halten) | Werkseinstellungen – löscht alle Einstellungen der Tastatur
        Die Zusatz-Aufdrucke stehen auf der Vorderseite der Tastenkappen. Genaueres im Handbuch auf cherryxtrfy.com.
        """;

    private static readonly Dictionary<(int Vid, int Pid), BuiltInGuide> Known = new()
    {
        [(0x1C6C, 0xC00C)] = new BuiltInGuide(
            "Cherry Xtrfy K5V2",
            "Kurzanleitung CHERRY XTRFY K5V2 und Handbuch Xtrfy K5 Compact",
            Normalize(CherryK5V2Text)),
    };

    /// <summary>Mitgelieferte Anleitung für eine USB-Kennung, falls vorhanden.</summary>
    public static BuiltInGuide? Find(int? vendorId, int? productId) =>
        vendorId is { } v && productId is { } p && Known.TryGetValue((v, p), out var guide) ? guide : null;

    /// <summary>Zerlegt den Anleitungstext in anzeigbare Zeilen.</summary>
    public static IReadOnlyList<GuideLine> Parse(string? text)
    {
        var lines = new List<GuideLine>();
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                var heading = line.TrimStart('#').Trim();
                if (heading.Length > 0)
                {
                    lines.Add(new GuideLine(GuideLineKind.Heading, heading));
                }

                continue;
            }

            var separator = line.IndexOf('|');
            if (separator > 0 && separator < line.Length - 1)
            {
                var keys = line[..separator].Trim();
                var action = line[(separator + 1)..].Trim();
                if (keys.Length > 0 && action.Length > 0)
                {
                    lines.Add(new GuideLine(GuideLineKind.Shortcut, action, keys));
                    continue;
                }
            }

            lines.Add(new GuideLine(GuideLineKind.Note, line));
        }

        return lines;
    }

    /// <summary>Liest Hersteller- und Produktkennung aus einem Windows-Gerätepfad ("VID_1C6C&amp;PID_C00C").</summary>
    public static (int? VendorId, int? ProductId) IdsFromDevicePath(string? path)
    {
        var match = path is null ? Match.Empty : UsbIds().Match(path);
        return match.Success
            ? (Convert.ToInt32(match.Groups[1].Value, 16), Convert.ToInt32(match.Groups[2].Value, 16))
            : (null, null);
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");

    [GeneratedRegex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex UsbIds();
}
