namespace Lumikey.Core.Lighting;

/// <summary>
/// Eine Taste im Vorschau-Layout. Position und Größe in Tasteneinheiten (1 = normale Taste).
/// <see cref="Name"/> entspricht dem Namen von Windows.System.VirtualKey bzw. "OemNNN" für Sondertasten.
/// </summary>
public sealed record KeyDefinition(string Name, string Label, double X, double Y, double Width = 1, double Height = 1)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

/// <summary>Deutsches Tastaturlayout (ISO, ohne Ziffernblock) für Vorschau und Tastenauswahl.</summary>
public sealed class KeyboardLayout
{
    private KeyboardLayout(IReadOnlyList<KeyDefinition> keys)
    {
        Keys = keys;
        Width = keys.Max(k => k.X + k.Width);
        Height = keys.Max(k => k.Y + k.Height);
    }

    public IReadOnlyList<KeyDefinition> Keys { get; }
    public double Width { get; }
    public double Height { get; }

    public KeyDefinition? Find(string name) =>
        Keys.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Anzeigename einer Taste (z. B. "Leertaste"); unbekannte Namen werden unverändert zurückgegeben.</summary>
    public string LabelFor(string name) => Find(name)?.Label switch
    {
        null => name,
        "" => name,
        var label => label,
    };

    /// <summary>LED-Kontexte für die Vorschau: Mittelpunkt jeder Taste, normiert auf 0..1.</summary>
    public IReadOnlyList<LampContext> ToLampContexts() =>
        Keys.Select(k => new LampContext(k.CenterX / Width, k.CenterY / Height, k.Name)).ToList();

    public static KeyboardLayout GermanTkl { get; } = new(BuildGermanTkl());

    private static List<KeyDefinition> BuildGermanTkl()
    {
        var keys = new List<KeyDefinition>();
        void Add(string name, string label, double x, double y, double w = 1, double h = 1) =>
            keys.Add(new KeyDefinition(name, label, x, y, w, h));

        // Reihe 0: Esc und Funktionstasten
        Add("Escape", "Esc", 0, 0);
        for (var i = 0; i < 12; i++)
        {
            var group = i / 4;
            Add($"F{i + 1}", $"F{i + 1}", 2 + group * 4.5 + i % 4, 0);
        }

        Add("Snapshot", "Druck", 15.25, 0);
        Add("Scroll", "Rollen", 16.25, 0);
        Add("Pause", "Pause", 17.25, 0);

        // Reihe 1: Ziffern
        const double r1 = 1.25;
        Add("Oem220", "^", 0, r1);
        for (var i = 1; i <= 10; i++)
        {
            var digit = i % 10;
            Add($"Number{digit}", digit.ToString(), i, r1);
        }

        Add("Oem219", "ß", 11, r1);
        Add("Oem221", "´", 12, r1);
        Add("Back", "⌫", 13, r1, 2);
        Add("Insert", "Einfg", 15.25, r1);
        Add("Home", "Pos1", 16.25, r1);
        Add("PageUp", "Bild↑", 17.25, r1);

        // Reihe 2: QWERTZ
        const double r2 = 2.25;
        Add("Tab", "Tab", 0, r2, 1.5);
        var row2 = "QWERTZUIOP";
        for (var i = 0; i < row2.Length; i++)
        {
            Add(row2[i].ToString(), row2[i].ToString(), 1.5 + i, r2);
        }

        Add("Oem186", "Ü", 11.5, r2);
        Add("Oem187", "+", 12.5, r2);
        Add("Enter", "Enter", 13.75, r2, 1.25, 2);
        Add("Delete", "Entf", 15.25, r2);
        Add("End", "Ende", 16.25, r2);
        Add("PageDown", "Bild↓", 17.25, r2);

        // Reihe 3: ASDF
        const double r3 = 3.25;
        Add("CapitalLock", "Feststell", 0, r3, 1.75);
        var row3 = "ASDFGHJKL";
        for (var i = 0; i < row3.Length; i++)
        {
            Add(row3[i].ToString(), row3[i].ToString(), 1.75 + i, r3);
        }

        Add("Oem192", "Ö", 10.75, r3);
        Add("Oem222", "Ä", 11.75, r3);
        Add("Oem191", "#", 12.75, r3);

        // Reihe 4: YXCV
        const double r4 = 4.25;
        Add("LeftShift", "⇧", 0, r4, 1.25);
        Add("Oem226", "<", 1.25, r4);
        var row4 = "YXCVBNM";
        for (var i = 0; i < row4.Length; i++)
        {
            Add(row4[i].ToString(), row4[i].ToString(), 2.25 + i, r4);
        }

        Add("Oem188", ",", 9.25, r4);
        Add("Oem190", ".", 10.25, r4);
        Add("Oem189", "-", 11.25, r4);
        Add("RightShift", "⇧", 12.25, r4, 2.75);
        Add("Up", "↑", 16.25, r4);

        // Reihe 5: Leertastenreihe
        const double r5 = 5.25;
        Add("LeftControl", "Strg", 0, r5, 1.25);
        Add("LeftWindows", "Win", 1.25, r5, 1.25);
        Add("LeftMenu", "Alt", 2.5, r5, 1.25);
        Add("Space", "Leertaste", 3.75, r5, 6.25);
        Add("RightMenu", "AltGr", 10, r5, 1.25);
        Add("RightWindows", "Win", 11.25, r5, 1.25);
        Add("Application", "Menü", 12.5, r5, 1.25);
        Add("RightControl", "Strg", 13.75, r5, 1.25);
        Add("Left", "←", 15.25, r5);
        Add("Down", "↓", 16.25, r5);
        Add("Right", "→", 17.25, r5);

        return keys;
    }
}
