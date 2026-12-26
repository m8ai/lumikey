using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class StorageTests
{
    private string _dir = "";

    [TestInitialize]
    public void Setup()
    {
        _dir = Path.Combine(Path.GetTempPath(), "lumikey-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [TestMethod]
    public void FirstStart_CreatesDefaultProfilesAndDefault()
    {
        var store = new LumikeyStore(_dir);
        store.Load();

        Assert.IsTrue(store.Profiles.Count >= 3);
        Assert.IsNotNull(store.Settings.DefaultProfileId);
        Assert.AreEqual(store.Profiles[0].Id, store.Settings.DefaultProfileId);
        Assert.AreEqual(0, store.LoadWarnings.Count);
    }

    [TestMethod]
    public void Save_WritesOnlyChangedFiles()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        store.Save();
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(store.ProfilesPath, old);
        File.SetLastWriteTimeUtc(store.SettingsPath, old);

        store.Settings.StartInTray = !store.Settings.StartInTray;
        store.Save();

        Assert.AreEqual(old, File.GetLastWriteTimeUtc(store.ProfilesPath), "unveränderte Datei bleibt unangetastet");
        Assert.AreNotEqual(old, File.GetLastWriteTimeUtc(store.SettingsPath), "geänderte Datei wird geschrieben");
    }

    [TestMethod]
    public void SaveAndLoad_RoundTripsEverything()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        var profile = new ProfileService(store).Create("Mein Profil");
        profile.Effect = "cycle_spiral";
        profile.Color = new RgbColor(1, 2, 3);
        profile.Speed = 2.5;
        profile.Brightness = 40;

        var registry = new KeyboardRegistry(store);
        var keyboard = registry.Register("{abc}", "Testtastatur");
        keyboard.Nickname = "Büro";
        keyboard.ProfileId = profile.Id;
        keyboard.LightingEnabled = false;
        keyboard.ViaProtocolVersion = 10;
        store.Save();

        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.ProfilesFileName)));
        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.KeyboardsFileName)));
        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.SettingsFileName)));
        Assert.IsFalse(Directory.EnumerateFiles(_dir, "*.tmp").Any(), "keine temporären Dateien übrig");

        var reloaded = new LumikeyStore(_dir);
        reloaded.Load();

        var p = reloaded.Profiles.Single(x => x.Id == profile.Id);
        Assert.AreEqual("Mein Profil", p.Name);
        Assert.AreEqual("cycle_spiral", p.Effect);
        Assert.AreEqual(new RgbColor(1, 2, 3), p.Color);
        Assert.AreEqual(2.5, p.Speed);
        Assert.AreEqual(40, p.Brightness);

        var k = reloaded.Keyboards.Single();
        Assert.AreEqual("Büro", k.DisplayName);
        Assert.AreEqual(profile.Id, k.ProfileId);
        Assert.IsFalse(k.LightingEnabled);
        Assert.IsTrue(k.SupportsVia);
        Assert.AreEqual(10, k.ViaProtocolVersion);
    }

    [TestMethod]
    public void Json_IsReadableByHumans()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        store.Save();

        var json = File.ReadAllText(store.ProfilesPath);
        StringAssert.Contains(json, "\"ViaEffect\": \"solid_color\"");
        StringAssert.Contains(json, "\"PrimaryColor\": \"#");
        StringAssert.Contains(json, "Eisblau");
    }

    [TestMethod]
    public void CorruptFile_IsBackedUpAndDefaultsLoaded()
    {
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.ProfilesFileName), "{ das ist kein json");

        var store = new LumikeyStore(_dir);
        store.Load();

        Assert.IsTrue(store.Profiles.Count > 0);
        Assert.AreEqual(1, store.LoadWarnings.Count);
        Assert.AreEqual(1, Directory.EnumerateFiles(_dir, "lumikey-profile.defekt-*.json").Count());
    }

    [TestMethod]
    public void HandEditedValues_AreRepaired()
    {
        var id = Guid.NewGuid();
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.ProfilesFileName), $$"""
            [
              { "Id": "{{id}}", "Name": "  ", "Speed": 99, "Brightness": -5, "PrimaryColor": "#f00", "ViaEffect": "gibt_es_nicht" },
              { "Id": "{{id}}", "Name": "Doppelt" }
            ]
            """);
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.SettingsFileName), """{ "DefaultProfileId": "00000000-0000-0000-0000-000000000001" }""");
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.KeyboardsFileName), """[ { "Key": "k1", "SupportsVia": true, "ProfileId": "00000000-0000-0000-0000-000000000002" }, { "Key": "" } ]""");

        var store = new LumikeyStore(_dir);
        store.Load();

        Assert.AreEqual(2, store.Profiles.Count);
        var first = store.Profiles[0];
        Assert.AreEqual("Unbenanntes Profil", first.Name);
        Assert.AreEqual(RgbProfile.MaxSpeed, first.Speed);
        Assert.AreEqual(0, first.Brightness);
        Assert.AreEqual(new RgbColor(255, 0, 0), first.Color);
        Assert.AreEqual("solid_color", first.Effect, "unbekannter Effekt → Einfarbig");
        Assert.AreNotEqual(store.Profiles[0].Id, store.Profiles[1].Id, "doppelte IDs werden neu vergeben");
        Assert.AreEqual(store.Profiles[0].Id, store.Settings.DefaultProfileId, "ungültiges Standardprofil wird ersetzt");
        Assert.AreEqual(1, store.Keyboards.Count, "Einträge ohne Schlüssel werden verworfen");
        Assert.IsNull(store.Keyboards[0].ProfileId, "Verweis auf fehlendes Profil wird entfernt");
    }

    [TestMethod]
    public void OldFiles_AreConvertedOnLoad()
    {
        // So sahen die Dateien bis v1.0.12 aus.
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.ProfilesFileName), """
            [
              { "Name": "Atmen", "Effect": "Breathing", "PrimaryColor": "#FF0000", "SecondaryColor": "#000000", "Speed": 1.7, "ZoneColors": [], "KeyColors": {}, "ViaEffect": null },
              { "Name": "Welle", "Effect": "RainbowWave", "ViaEffect": null },
              { "Name": "Zyklus", "Effect": "SpectrumCycle", "ViaEffect": null },
              { "Name": "Gewählt", "Effect": "SpectrumCycle", "ViaEffect": "jellybean_raindrops" },
              { "Name": "Weiß", "Effect": "Static", "PrimaryColor": "#FFFFFF", "KeyColors": { "W": "#00FF00" }, "ViaEffect": null },
              { "Name": "Zonen", "Effect": "Zones", "PrimaryColor": "#FFFFFF", "ZoneColors": [ "#00FF00", "#0000FF" ] },
              { "Name": "Ohne VIA-Feld", "Effect": "Breathing" }
            ]
            """);
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.SettingsFileName), """{ "FramesPerSecond": 30, "CloseToTray": false }""");
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.KeyboardsFileName), """
            [ { "Key": "v3", "DeviceName": "Keychron V3", "SupportsRgb": false, "SupportsVia": true },
              { "Key": "rx", "DeviceName": "USB Receiver", "SupportsRgb": false, "SupportsVia": false } ]
            """);

        var store = new LumikeyStore(_dir);
        store.Load();
        Assert.AreEqual(0, store.LoadWarnings.Count);
        CollectionAssert.AreEqual(
            new[] { "breathing", "cycle_left_right", "cycle_all", "jellybean_raindrops", "solid_color", "solid_color", "breathing" },
            store.Profiles.Select(p => p.Effect).ToArray());
        Assert.AreEqual(new RgbColor(255, 0, 0), store.Profiles[0].Color);
        Assert.AreEqual(1.7, store.Profiles[0].Speed);
        Assert.AreEqual(new RgbColor(0, 255, 0), store.Profiles[5].Color, "erste Zonenfarbe, wie bisher auf der Tastatur");
        Assert.IsFalse(store.Settings.CloseToTray);
        Assert.AreEqual("Keychron V3", store.Keyboards.Single().DeviceName, "nicht steuerbare Einträge entfallen");

        store.Save();
        var json = File.ReadAllText(store.ProfilesPath);
        Assert.IsFalse(json.Contains("\"Effect\"") || json.Contains("ZoneColors") || json.Contains("KeyColors"));
        var again = new LumikeyStore(_dir);
        again.Load();
        CollectionAssert.AreEqual(store.Profiles.Select(p => p.Effect).ToArray(), again.Profiles.Select(p => p.Effect).ToArray());
    }

    [TestMethod]
    public void EmptyProfileList_RecreatesDefaults()
    {
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.ProfilesFileName), "[]");
        var store = new LumikeyStore(_dir);
        store.Load();
        Assert.IsTrue(store.Profiles.Count > 0);
    }
}
