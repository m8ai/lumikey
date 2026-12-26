using System.Text.RegularExpressions;

namespace Lumikey.Core.Services;

/// <summary>Art einer Zeile in einer Tastenkürzel-Anleitung.</summary>
public enum GuideLineKind
{
    /// <summary>Tastenkombination mit Wirkung ("Tasten | Wirkung").</summary>
    Shortcut,

    /// <summary>Freier Hinweistext.</summary>
    Note,
}

/// <summary>Eine angezeigte Zeile einer Anleitung.</summary>
public sealed record GuideLine(GuideLineKind Kind, string Text, string? Keys = null);

/// <summary>Ein Abschnitt einer Anleitung ("# Überschrift" bis zur nächsten Überschrift), angezeigt als Karte.</summary>
public sealed record GuideSection(string Title, IReadOnlyList<GuideLine> Lines);

/// <summary>Mitgelieferte Anleitung für ein Tastaturmodell.</summary>
/// <param name="Id">Stabiler Schlüssel, unter dem Zuordnungen und Änderungen gespeichert werden.</param>
/// <param name="UsbIds">USB-Kennungen (VID, PID), an denen Lumikey das Modell automatisch erkennt.</param>
public sealed record BuiltInGuide(
    string Id,
    string Manufacturer,
    string Model,
    string PartNumbers,
    string Source,
    string Text,
    IReadOnlyList<(int Vid, int Pid)> UsbIds);

/// <summary>
/// Anleitungen, mit welchen Tasten sich die Beleuchtung direkt an der Tastatur bedienen lässt.
/// Textformat (eine Zeile je Eintrag): <c># Überschrift</c>, <c>Tasten | Wirkung</c>, sonst Hinweis.
/// </summary>
public static partial class LightingGuides
{
    public const string CherryK5V2Id = "cherry-k5v2";
    public const string KeychronV3Id = "keychron-v3";
    public const string MontechMKeyPro75Id = "montech-mkey-pro-75";
    public const string DuckyOne2SfId = "ducky-one2-sf";
    public const string DuckyOne3MiniId = "ducky-one3-mini";
    public const string DuckyTinker75Id = "ducky-tinker75";
    public const string Akko5087SId = "akko-5087s-rgb";

    public static IReadOnlyList<BuiltInGuide> BuiltIn { get; } =
    [
        new(CherryK5V2Id, "Cherry", "Xtrfy K5V2", "CX-K5V2",
            "Kurzanleitung CHERRY XTRFY K5V2 und Handbuch Xtrfy K5 Compact",
            Normalize("""
                # Ein/Aus und Anzeige
                Alle Einstellungen nimmst du direkt an der Tastatur vor: Fn gedrückt halten und die Taste mit dem passenden Zusatz-Aufdruck drücken.
                Fn halten | Zeigt an, welcher Beleuchtungsmodus gerade aktiv ist
                Fn + LED ON/OFF (Feststelltaste) | Beleuchtung ein- oder ausschalten
                Fn + USB 2/3 (3 Sekunden halten) | USB-3-Modus für maximale Helligkeit (nur an einem USB-3-Anschluss)

                # Helligkeit und Tempo
                Fn + ☀+ | Heller (mehrmals drücken)
                Fn + ☀− | Dunkler (mehrmals drücken)
                Fn + E-SPEED + | Effekte schneller
                Fn + E-SPEED - | Effekte langsamer

                # Effekte
                Fn + Welle (≋) | Wellen-Effekte durchschalten (7 Varianten)
                Fn + Fingerabdruck | Tipp-Effekte durchschalten (6 Varianten, die 7. schaltet sie aus)
                Tipp: Grundbeleuchtung dunkler stellen, dann sieht man die Tipp-Effekte besser.

                # Eigene Farben
                Fn + K-LED | Eigene Farbeinstellungen anzeigen
                Fn + BG COLOR | Farbe für alle Tasten: Farbe auf der Palette antippen, Leertaste zeigt weitere Farben
                Fn + K-COLOR | Einzelne Tasten färben: wenn Fn blinkt, Tasten drücken, dann Fn; danach Farbe auf der Palette wählen
                Fn + K-MASK | Nur die mit K-COLOR gefärbten Tasten bleiben aktiv
                Fn + CLEAR ALL | Eigene Farbeinstellungen löschen

                # Sonstiges
                Fn + WIN LOCK | Windows-Taste sperren oder entsperren
                Fn + FACTORY RESET (2 Sekunden halten) | Werkseinstellungen – löscht alle Einstellungen der Tastatur
                Die Zusatz-Aufdrucke stehen auf der Vorderseite der Tastenkappen.
                """),
            [(0x1C6C, 0xC00C)]),

        new(KeychronV3Id, "Keychron", "V3", "V3 (QMK/VIA)",
            "QMK-Standardbelegung der Keychron V3 (Windows-Modus); ältere Firmware kann abweichen",
            Normalize("""
                # Ein/Aus
                Lumikey steuert diese Tastatur auch direkt über VIA (Reiter „Beleuchtung“).
                Fn + Tab | Beleuchtung ein- oder ausschalten
                Fn + Licht-Taste (ganz rechts oben) | Beleuchtung ein- oder ausschalten
                Licht-Taste | Nächster Effekt

                # Effekte
                Fn + Q | Nächster Effekt
                Fn + A | Vorheriger Effekt

                # Helligkeit und Tempo
                Fn + W | Heller
                Fn + S | Dunkler
                Fn + F6 / Fn + F5 | Heller / dunkler (Windows-Modus)
                Fn + T | Effekte schneller
                Fn + G | Effekte langsamer

                # Farbe
                Fn + E | Farbton weiterdrehen
                Fn + D | Farbton zurückdrehen
                Fn + R | Kräftigere Farben (Sättigung +)
                Fn + F | Blassere Farben (Sättigung −)

                # Sonstiges
                Der Schalter an der Seite wählt zwischen Mac- und Windows-Modus. Die Fn-Kürzel oben gelten in beiden.
                Fn + N | N-Key-Rollover ein/aus
                """),
            [(0x3434, 0x0333)]),

        new(MontechMKeyPro75Id, "Montech", "MKey PRO 75", "MK75DB, MK75DY, MK75FB, MK75FY",
            "Handbuch Montech MKey PRO, abgeglichen mit der in einer MK75DB gespeicherten Tastenbelegung",
            Normalize("""
                # Ein/Aus
                Lumikey steuert diese Tastatur auch direkt über VIA (Reiter „Beleuchtung“, nur per USB-Kabel).
                Fn + Esc | Gesamte Beleuchtung ein- oder ausschalten
                Fn + F4 | Licht am Drehknopf ein- oder ausschalten

                # Effekte
                Fn + F1 | Nächster Effekt (22 Effekte)
                Drehknopf drücken | Knopf-Modus wechseln: Lautstärke, Zoom, Beleuchtung
                Drehknopf drehen (Modus Beleuchtung) | Effekt wechseln, wie Fn + F1
                Den Knopf-Modus zeigt das Licht am Knopf: blau-weiß = Lautstärke, rot-weiß = Zoom, bunt = Beleuchtung.

                # Helligkeit und Tempo
                Fn + ↑ | Heller
                Fn + ↓ | Dunkler
                Fn + F2 | Effekte schneller
                Fn + F3 | Effekte langsamer
                Das Handbuch nennt F2 und F3 umgekehrt. Hier steht, was in der Tastatur gespeichert ist.

                # Farbe
                Fn + → | Farbton weiterdrehen
                Fn + ← | Farbton zurückdrehen
                Fn + R | Kräftigere Farben (Sättigung +)
                Fn + F | Blassere Farben (Sättigung −)

                # Sonstiges
                Der Schalter hinten wählt zwischen Windows- und Mac-Modus. Im Mac-Modus gelten F1 bis F4 ohne Fn.
                Fn + Windows | Windows-Taste sperren oder entsperren
                Fn + Umschalt + Z (3 Sekunden halten) | Werkseinstellungen – setzt die Tastatur zurück
                """),
            [(0x362D, 0x1701), (0x362D, 0x1700)]),

        new(DuckyOne2SfId, "Ducky", "One 2 SF / Mecha SF", "DKON1967ST, DKME2067ST",
            "Handbücher Ducky One 2 SF und Ducky Mecha SF (gleiche Tastenkürzel)",
            Normalize("""
                # Ein/Aus
                Fn + Alt + T (3 Sekunden halten) | Gesamte Beleuchtung aus (auch CM1 und CM2)
                Fn + Alt + T | Zum nächsten Modus – der 11. Modus ist „Aus“

                # Effekte
                Fn + Alt + T | Modi der Reihe nach: 1 Welle (Standard), 2 Farbwechsel, 3 Regentropfen, 4 Wellenringe, 5 Zufällig reaktiv, 6 Reaktiv*, 7 Halo*, 8 Atmen*, 9 Volle Beleuchtung*, 10 Radar*, 11 Aus
                * Bei diesen Modi lässt sich die Farbe einstellen.

                # Tempo
                Fn + Alt + J | Effekte langsamer
                Fn + Alt + L | Effekte schneller

                # Farbe (Modi mit *)
                Fn + Alt + Z | Rotanteil ändern (10 Stufen)
                Fn + Alt + X | Grünanteil ändern (10 Stufen)
                Fn + Alt + C | Blauanteil ändern (10 Stufen)
                Fn + Alt + V | Farbwerte löschen
                Fn + Alt + Leertaste | Farbpalette: gewünschte Farbe antippen, alle Tasten übernehmen sie

                # Eigene Farbzonen (CM1/CM2)
                Fn + Alt + G | CM1 durchschalten: an → atmen → aus
                Fn + Alt + B | CM2 durchschalten: an → atmen → aus
                Fn + Alt + Feststelltaste (3 Sekunden halten) | Aufnahme starten, dann G (CM1) oder B (CM2) wählen
                Feststelltaste + Z / X / C | Rot / Grün / Blau der Aufnahmefarbe (10 Stufen)
                Feststelltaste + V | Aufnahmefarbe löschen
                Feststelltaste + Leertaste | Farbpalette
                Jetzt Tasten drücken: Sie leuchten in der gewählten Farbe. Nochmals drücken hebt es auf.
                Feststelltaste + linke Umschalttaste | Aufnahme beenden und speichern

                # Sonstiges
                Fn + Alt + 1 … 6 | Profil 1–6 wählen
                Fn + Alt + linke Win (3 Sekunden) | Windows-Taste sperren oder entsperren
                Linke Win + ↓ (3 Sekunden) | Werkseinstellungen (ANSI- und ISO-Layout)
                Fn + Alt + Strg (3 Sekunden) | Vorführmodus ein/aus
                """),
            []),

        new(DuckyOne3MiniId, "Ducky", "One 3 Mini", "DKON2161ST",
            "Handbuch Ducky One 3 Mini (V9, 2025)",
            Normalize("""
                # Ein/Aus
                Fn + Alt + T (3 Sekunden halten) | Gesamte Beleuchtung aus (auch CM1 und CM2)
                Fn + Alt + T | Zum nächsten Modus – der 12. Modus ist „Aus“

                # Effekte
                Fn + Alt + T | Modi der Reihe nach: 1 Welle (Standard), 2 Farbwechsel, 3 Regentropfen, 4 Wellenringe, 5 Regenbogen reaktiv, 6 Reaktiv*, 7 Halo*, 8 Atmen*, 9 Volle Beleuchtung*, 10 Radar*, 11 Laser*, 12 Aus
                * Bei diesen Modi lässt sich die Farbe einstellen.

                # Tempo
                Fn + Alt + , | Effekte langsamer (Aufdruck „Speed Down“)
                Fn + Alt + / | Effekte schneller (Aufdruck „Speed Up“)
                Die englische Anleitung nennt die beiden Tasten vertauscht – maßgeblich ist der Aufdruck.

                # Farbe (Modi mit *)
                Fn + Alt + Z | Rotanteil ändern (10 Stufen)
                Fn + Alt + X | Grünanteil ändern (10 Stufen)
                Fn + Alt + C | Blauanteil ändern (10 Stufen)
                Fn + Alt + V | Farbwerte löschen
                Fn + Alt + Leertaste | Farbpalette: gewünschte Farbe antippen, alle Tasten übernehmen sie

                # Eigene Farbzonen (CM1/CM2)
                Fn + Alt + G | CM1 durchschalten: an → atmen → aus
                Fn + Alt + B | CM2 durchschalten: an → atmen → aus
                Fn + Alt + Feststelltaste (3 Sekunden halten) | Aufnahme starten, dann G (CM1) oder B (CM2) wählen
                Feststelltaste + Z / X / C | Rot / Grün / Blau der Aufnahmefarbe (10 Stufen)
                Feststelltaste + V | Aufnahmefarbe löschen
                Feststelltaste + Leertaste | Farbpalette
                Jetzt Tasten drücken: Sie leuchten in der gewählten Farbe. Nochmals drücken hebt es auf.
                Feststelltaste + linke Umschalttaste | Aufnahme beenden und speichern

                # Sonstiges
                Fn + Alt + 1 … 6 | Profil 1–6 wählen
                Fn + Alt + Win (3 Sekunden) | Windows-Taste sperren oder entsperren
                Linke Win + rechte Win (3 Sekunden) | Werkseinstellungen
                Fn + rechte Alt + rechte Strg (3 Sekunden) | Vorführmodus (zum Beenden ausstecken)
                """),
            []),

        new(DuckyTinker75Id, "Ducky", "Tinker 75 / Year of the Snake 2025", "ProjectD Tinker 75, DKYOTS2025",
            "Handbuch ProjectD Tinker 75 (auch für die Year-of-the-Snake-Edition)",
            Normalize("""
                # Ein/Aus
                Lumikey steuert diese Tastatur auch direkt über VIA (Reiter „Beleuchtung“).
                Fn + R | Beleuchtung ein- oder ausschalten

                # Effekte
                Fn + T | Nächster Effekt
                Fn + Y | Vorheriger Effekt

                # Helligkeit und Tempo
                Fn + ↑ | Heller
                Fn + ↓ | Dunkler
                Fn + → | Effekte schneller
                Fn + ← | Effekte langsamer

                # Sonstiges
                Die Belegung lässt sich mit VIA ändern. Gilt für die Werkseinstellung.
                """),
            [(0x3233, 0x0011)]),

        new(Akko5087SId, "Akko", "5087S RGB", "5087S RGB (kabelgebunden)",
            "Handbuch Akko 5087S RGB (V2.0)",
            Normalize("""
                # Ein/Aus
                Fn + L | Beleuchtung ein- oder ausschalten

                # Effekte (Taste mehrmals drücken)
                Fn + Einfg | Atmen / Dauerleuchten / Farbverlauf
                Fn + Pos1 | Welle / Zentriert / Aurora
                Fn + Bild↑ | Effekt H / Effekt F / Effekt B
                Fn + Entf | Effekt D / Effekt E / Spaltenverlauf
                Fn + Ende | Effekt A / Effekt I / Effekt C
                Fn + Bild↓ | Wellenringe / APM-Farbwechsel / Regenbogen-Ausbreitung

                # Helligkeit, Tempo und Farbe
                Fn + ↑ | Heller
                Fn + ↓ | Dunkler
                Fn + - | Effekte langsamer
                Fn + + (Taste mit „=“) | Effekte schneller
                Fn + → | Farbe wechseln (nicht bei allen Effekten)
                Fn + ← | Richtung der Animation ändern (nicht bei allen Effekten)

                # Sonstiges
                Fn + linke Win | Windows-Taste sperren
                Linke Win + rechte Win (5 Sekunden) | Werkseinstellungen
                Fn + Q (3 Sekunden) | Windows-Modus
                Fn + O (3 Sekunden) | Mac-Modus
                """),
            [(0x3151, 0x4003)]),
    ];

    /// <summary>Mitgelieferte Anleitung zu einer Id, falls vorhanden.</summary>
    public static BuiltInGuide? Get(string? id) =>
        id is null ? null : BuiltIn.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Mitgelieferte Anleitung für eine USB-Kennung, falls vorhanden.</summary>
    public static BuiltInGuide? Find(int? vendorId, int? productId) =>
        vendorId is { } v && productId is { } p ? BuiltIn.FirstOrDefault(g => g.UsbIds.Contains((v, p))) : null;

    /// <summary>Zerlegt den Anleitungstext in Abschnitte. Zeilen vor der ersten Überschrift landen unter „Allgemein“.</summary>
    public static IReadOnlyList<GuideSection> ParseSections(string? text)
    {
        var sections = new List<GuideSection>();
        string? title = null;
        var lines = new List<GuideLine>();

        void Flush()
        {
            if (lines.Count > 0)
            {
                sections.Add(new GuideSection(title ?? "Allgemein", lines));
            }

            lines = [];
        }

        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                Flush();
                var heading = line.TrimStart('#').Trim();
                title = heading.Length > 0 ? heading : null;
                continue;
            }

            lines.Add(ParseLine(line));
        }

        Flush();
        return sections;
    }

    private static GuideLine ParseLine(string line)
    {
        var separator = line.IndexOf('|');
        if (separator > 0 && separator < line.Length - 1)
        {
            var keys = line[..separator].Trim();
            var action = line[(separator + 1)..].Trim();
            if (keys.Length > 0 && action.Length > 0)
            {
                return new GuideLine(GuideLineKind.Shortcut, action, keys);
            }
        }

        return new GuideLine(GuideLineKind.Note, line);
    }

    /// <summary>Liest Hersteller- und Produktkennung aus einem Windows-Gerätepfad ("VID_1C6C&amp;PID_C00C").</summary>
    public static (int? VendorId, int? ProductId) IdsFromDevicePath(string? path)
    {
        var match = path is null ? Match.Empty : UsbIds().Match(path);
        return match.Success
            ? (Convert.ToInt32(match.Groups[1].Value, 16), Convert.ToInt32(match.Groups[2].Value, 16))
            : (null, null);
    }

    public static string Normalize(string text) => text.Replace("\r\n", "\n").Trim();

    [GeneratedRegex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex UsbIds();
}
