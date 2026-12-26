namespace Lumikey.Core.Lighting;

/// <summary>
/// Eine Taste im Vorschau-Layout. Position und Größe in Tasteneinheiten (1 = normale Taste).
/// </summary>
public sealed record KeyDefinition(string Label, double X, double Y, double Width = 1, double Height = 1)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

/// <summary>Deutsches Tastaturlayout (ISO, ohne Ziffernblock) für die Vorschau.</summary>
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

    /// <summary>LED-Kontexte für die Vorschau: Mittelpunkt jeder Taste, normiert auf 0..1.</summary>
    public IReadOnlyList<LampContext> ToLampContexts() =>
        Keys.Select(k => new LampContext(k.CenterX / Width, k.CenterY / Height)).ToList();

    public static KeyboardLayout GermanTkl { get; } = new(BuildGermanTkl());

    private static List<KeyDefinition> BuildGermanTkl()
    {
        var keys = new List<KeyDefinition>();
        void Add(string label, double x, double y, double w = 1, double h = 1) =>
            keys.Add(new KeyDefinition(label, x, y, w, h));

        // Reihe 0: Esc und Funktionstasten
        Add("Esc", 0, 0);
        for (var i = 0; i < 12; i++)
        {
            var group = i / 4;
            Add($"F{i + 1}", 2 + group * 4.5 + i % 4, 0);
        }

        Add("Druck", 15.25, 0);
        Add("Rollen", 16.25, 0);
        Add("Pause", 17.25, 0);

        // Reihe 1: Ziffern
        const double r1 = 1.25;
        Add("^", 0, r1);
        for (var i = 1; i <= 10; i++)
        {
            var digit = i % 10;
            Add(digit.ToString(), i, r1);
        }

        Add("ß", 11, r1);
        Add("´", 12, r1);
        Add("⌫", 13, r1, 2);
        Add("Einfg", 15.25, r1);
        Add("Pos1", 16.25, r1);
        Add("Bild↑", 17.25, r1);

        // Reihe 2: QWERTZ
        const double r2 = 2.25;
        Add("Tab", 0, r2, 1.5);
        var row2 = "QWERTZUIOP";
        for (var i = 0; i < row2.Length; i++)
        {
            Add(row2[i].ToString(), 1.5 + i, r2);
        }

        Add("Ü", 11.5, r2);
        Add("+", 12.5, r2);
        Add("Enter", 13.75, r2, 1.25, 2);
        Add("Entf", 15.25, r2);
        Add("Ende", 16.25, r2);
        Add("Bild↓", 17.25, r2);

        // Reihe 3: ASDF
        const double r3 = 3.25;
        Add("Feststell", 0, r3, 1.75);
        var row3 = "ASDFGHJKL";
        for (var i = 0; i < row3.Length; i++)
        {
            Add(row3[i].ToString(), 1.75 + i, r3);
        }

        Add("Ö", 10.75, r3);
        Add("Ä", 11.75, r3);
        Add("#", 12.75, r3);

        // Reihe 4: YXCV
        const double r4 = 4.25;
        Add("⇧", 0, r4, 1.25);
        Add("<", 1.25, r4);
        var row4 = "YXCVBNM";
        for (var i = 0; i < row4.Length; i++)
        {
            Add(row4[i].ToString(), 2.25 + i, r4);
        }

        Add(",", 9.25, r4);
        Add(".", 10.25, r4);
        Add("-", 11.25, r4);
        Add("⇧", 12.25, r4, 2.75);
        Add("↑", 16.25, r4);

        // Reihe 5: Leertastenreihe
        const double r5 = 5.25;
        Add("Strg", 0, r5, 1.25);
        Add("Win", 1.25, r5, 1.25);
        Add("Alt", 2.5, r5, 1.25);
        Add("Leertaste", 3.75, r5, 6.25);
        Add("AltGr", 10, r5, 1.25);
        Add("Win", 11.25, r5, 1.25);
        Add("Menü", 12.5, r5, 1.25);
        Add("Strg", 13.75, r5, 1.25);
        Add("←", 15.25, r5);
        Add("↓", 16.25, r5);
        Add("→", 17.25, r5);

        return keys;
    }
}
