using Lumikey.Core.Models;
using Lumikey.Core.Services;

namespace Lumikey.Core.Storage;

/// <summary>
/// Alle Daten der App. Liegen als JSON-Dateien im Datenverzeichnis
/// (standardmäßig der Ordner der .exe-Datei).
/// </summary>
public sealed class LumikeyStore
{
    public const string ProfilesFileName = "lumikey-profile.json";
    public const string KeyboardsFileName = "lumikey-tastaturen.json";
    public const string SettingsFileName = "lumikey-einstellungen.json";
    public const string GuidesFileName = "lumikey-anleitungen.json";

    private readonly object _gate = new();

    public LumikeyStore(string dataDirectory)
    {
        DataDirectory = dataDirectory;
    }

    public string DataDirectory { get; }
    public string ProfilesPath => Path.Combine(DataDirectory, ProfilesFileName);
    public string KeyboardsPath => Path.Combine(DataDirectory, KeyboardsFileName);
    public string SettingsPath => Path.Combine(DataDirectory, SettingsFileName);
    public string GuidesPath => Path.Combine(DataDirectory, GuidesFileName);

    public List<RgbProfile> Profiles { get; private set; } = [];
    public List<KeyboardEntry> Keyboards { get; private set; } = [];
    public AppSettings Settings { get; private set; } = new();

    /// <summary>Eigene und geänderte Tastenkürzel-Anleitungen.</summary>
    public List<GuideEntry> Guides { get; private set; } = [];

    /// <summary>Hinweise beim Laden (z. B. beschädigte Datei gesichert).</summary>
    public List<string> LoadWarnings { get; } = [];

    /// <summary>
    /// Datenverzeichnis neben der .exe-Datei. Bewusst über den Prozesspfad statt AppContext.BaseDirectory,
    /// denn eine entpackende Single-File-EXE läuft aus einem Cache-Ordner.
    /// </summary>
    public static string DefaultDataDirectory =>
        Path.GetDirectoryName(Environment.ProcessPath) is { Length: > 0 } dir ? dir : AppContext.BaseDirectory;

    public void Load()
    {
        lock (_gate)
        {
            LoadWarnings.Clear();

            var profiles = JsonFileStore.Load(ProfilesPath, () => new List<RgbProfile>());
            Note(profiles.CorruptBackupPath, ProfilesFileName);
            Profiles = profiles.Value.Where(p => p is not null).ToList();

            var keyboards = JsonFileStore.Load(KeyboardsPath, () => new List<KeyboardEntry>());
            Note(keyboards.CorruptBackupPath, KeyboardsFileName);
            Keyboards = keyboards.Value
                .Where(k => k is not null && !string.IsNullOrWhiteSpace(k.Key))
                .GroupBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            var settings = JsonFileStore.Load(SettingsPath, () => new AppSettings());
            Note(settings.CorruptBackupPath, SettingsFileName);
            Settings = settings.Value;

            var guides = JsonFileStore.Load(GuidesPath, () => new List<GuideEntry>());
            Note(guides.CorruptBackupPath, GuidesFileName);
            Guides = guides.Value
                .Where(g => g is not null && !string.IsNullOrWhiteSpace(g.Id))
                .GroupBy(g => g.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            Repair(createDefaults: !profiles.FileExisted || Profiles.Count == 0);
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            JsonFileStore.Save(ProfilesPath, Profiles);
            JsonFileStore.Save(KeyboardsPath, Keyboards);
            JsonFileStore.Save(SettingsPath, Settings);
            JsonFileStore.Save(GuidesPath, Guides);
        }
    }

    /// <summary>Stellt sicher, dass Profile gültig sind und Verweise passen.</summary>
    private void Repair(bool createDefaults)
    {
        if (createDefaults)
        {
            Profiles = DefaultProfiles.Create();
        }

        // Doppelte IDs auflösen
        var seen = new HashSet<Guid>();
        foreach (var profile in Profiles)
        {
            profile.Normalize();
            if (profile.Id == Guid.Empty || !seen.Add(profile.Id))
            {
                profile.Id = Guid.NewGuid();
                seen.Add(profile.Id);
            }
        }

        if (Settings.DefaultProfileId is not { } id || Profiles.All(p => p.Id != id))
        {
            Settings.DefaultProfileId = Profiles[0].Id;
        }

        var library = new GuideLibrary(this);
        foreach (var keyboard in Keyboards)
        {
            // v1.0.5 speicherte eigene Anleitungen direkt an der Tastatur: als eigene Anleitung übernehmen.
            if (!string.IsNullOrWhiteSpace(keyboard.LightingGuide))
            {
                var name = string.IsNullOrWhiteSpace(keyboard.Nickname) ? keyboard.DeviceName : keyboard.Nickname!;
                keyboard.GuideId = library.CreateCustom("Eigene", string.IsNullOrWhiteSpace(name) ? "Tastatur" : name, keyboard.LightingGuide);
            }

            keyboard.LightingGuide = null;
            if (keyboard.GuideId is { } guideId && library.Get(guideId) is null)
            {
                keyboard.GuideId = null;
            }

            if (keyboard.ProfileId is { } pid && Profiles.All(p => p.Id != pid))
            {
                keyboard.ProfileId = null;
            }
        }

        // Bis v1.0.12 standen auch nicht steuerbare Tastaturen in der Liste (z. B. Funkempfänger).
        Keyboards.RemoveAll(k => !k.SupportsVia);
    }

    private void Note(string? backupPath, string fileName)
    {
        if (backupPath is not null)
        {
            LoadWarnings.Add($"Die Datei {fileName} war beschädigt und wurde als {Path.GetFileName(backupPath)} gesichert. Es wurden Standardwerte geladen.");
        }
    }
}
