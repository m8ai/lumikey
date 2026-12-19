using Lumikey.Core.Models;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Services;

/// <summary>Eine Anleitung, wie sie angezeigt wird: mitgeliefert (evtl. geändert) oder eigene.</summary>
public sealed record GuideInfo(
    string Id,
    string Manufacturer,
    string Model,
    string PartNumbers,
    string Source,
    string Text,
    bool IsBuiltIn,
    bool IsModified)
{
    public string DisplayName => $"{Manufacturer} {Model}".Trim();
    public bool IsCustom => !IsBuiltIn;
}

/// <summary>Alle Tastenkürzel-Anleitungen: mitgelieferte plus eigene bzw. geänderte des Benutzers.</summary>
public sealed class GuideLibrary(LumikeyStore store)
{
    public const string CustomPrefix = "eigene-";

    public IReadOnlyList<GuideInfo> All()
    {
        var result = new List<GuideInfo>();
        foreach (var builtIn in LightingGuides.BuiltIn)
        {
            result.Add(Info(builtIn, FindEntry(builtIn.Id)));
        }

        foreach (var entry in store.Guides.Where(e => LightingGuides.Get(e.Id) is null))
        {
            result.Add(new GuideInfo(entry.Id, entry.Manufacturer, entry.Model, "", "Eigene Anleitung", entry.Text, IsBuiltIn: false, IsModified: false));
        }

        return result
            .OrderBy(g => g.Manufacturer, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(g => g.Model, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public GuideInfo? Get(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        if (LightingGuides.Get(id) is { } builtIn)
        {
            return Info(builtIn, FindEntry(builtIn.Id));
        }

        return FindEntry(id) is { } entry
            ? new GuideInfo(entry.Id, entry.Manufacturer, entry.Model, "", "Eigene Anleitung", entry.Text, false, false)
            : null;
    }

    /// <summary>Anleitung für eine Tastatur: fest zugeordnet, sonst automatisch nach USB-Kennung.</summary>
    public GuideInfo? ForKeyboard(KeyboardEntry keyboard) =>
        Get(keyboard.GuideId) ?? Get(LightingGuides.Find(keyboard.VendorId, keyboard.ProductId)?.Id);

    /// <summary>Automatisch erkannte Anleitung (ohne feste Zuordnung).</summary>
    public static BuiltInGuide? Detected(KeyboardEntry keyboard) => LightingGuides.Find(keyboard.VendorId, keyboard.ProductId);

    /// <summary>Speichert Text (und bei eigenen Anleitungen Hersteller/Modell). Unveränderte mitgelieferte Anleitungen werden nicht gespeichert.</summary>
    public void Save(string id, string manufacturer, string model, string text)
    {
        var normalized = LightingGuides.Normalize(text ?? "");
        var builtIn = LightingGuides.Get(id);
        var entry = FindEntry(id);

        if (builtIn is not null)
        {
            if (normalized == builtIn.Text)
            {
                if (entry is not null)
                {
                    store.Guides.Remove(entry);
                }

                return;
            }

            manufacturer = builtIn.Manufacturer;
            model = builtIn.Model;
        }

        if (entry is null)
        {
            entry = new GuideEntry { Id = id };
            store.Guides.Add(entry);
        }

        entry.Manufacturer = string.IsNullOrWhiteSpace(manufacturer) ? "Eigene" : manufacturer.Trim();
        entry.Model = string.IsNullOrWhiteSpace(model) ? "Neue Tastatur" : model.Trim();
        entry.Text = normalized;
    }

    /// <summary>Legt eine leere eigene Anleitung an und gibt ihre Id zurück.</summary>
    public string CreateCustom(string manufacturer = "Eigene", string model = "Neue Tastatur", string text = "")
    {
        var id = CustomPrefix + Guid.NewGuid().ToString("N")[..8];
        store.Guides.Add(new GuideEntry
        {
            Id = id,
            Manufacturer = manufacturer,
            Model = model,
            Text = LightingGuides.Normalize(text),
        });
        return id;
    }

    /// <summary>Mitgelieferte Anleitung: Änderungen verwerfen. Eigene Anleitung: löschen und Zuordnungen lösen.</summary>
    public void ResetOrDelete(string id)
    {
        if (FindEntry(id) is { } entry)
        {
            store.Guides.Remove(entry);
        }

        if (LightingGuides.Get(id) is null)
        {
            foreach (var keyboard in store.Keyboards.Where(k => string.Equals(k.GuideId, id, StringComparison.OrdinalIgnoreCase)))
            {
                keyboard.GuideId = null;
            }
        }
    }

    private GuideEntry? FindEntry(string id) =>
        store.Guides.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    private static GuideInfo Info(BuiltInGuide builtIn, GuideEntry? entry) =>
        new(builtIn.Id, builtIn.Manufacturer, builtIn.Model, builtIn.PartNumbers,
            entry is null ? builtIn.Source : $"Von dir geändert · ursprünglich: {builtIn.Source}",
            entry?.Text ?? builtIn.Text, IsBuiltIn: true, IsModified: entry is not null);
}
