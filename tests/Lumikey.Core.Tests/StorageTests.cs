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
    public void SaveAndLoad_RoundTripsEverything()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        var profile = new ProfileService(store).Create("Mein Profil");
        profile.Effect = EffectType.Zones;
        profile.ZoneColors = [new(1, 2, 3), new(4, 5, 6)];
        profile.KeyColors["Escape"] = new RgbColor(255, 0, 0);
        profile.Speed = 2.5;
        profile.Brightness = 40;

        var registry = new KeyboardRegistry(store);
        var keyboard = registry.Register("{abc}", "Testtastatur", supportsRgb: true);
        keyboard.Nickname = "Büro";
        keyboard.ProfileId = profile.Id;
        keyboard.LightingEnabled = false;
        store.Save();

        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.ProfilesFileName)));
        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.KeyboardsFileName)));
        Assert.IsTrue(File.Exists(Path.Combine(_dir, LumikeyStore.SettingsFileName)));
        Assert.IsFalse(Directory.EnumerateFiles(_dir, "*.tmp").Any(), "keine temporären Dateien übrig");

        var reloaded = new LumikeyStore(_dir);
        reloaded.Load();

        var p = reloaded.Profiles.Single(x => x.Id == profile.Id);
        Assert.AreEqual("Mein Profil", p.Name);
        Assert.AreEqual(EffectType.Zones, p.Effect);
        CollectionAssert.AreEqual(new[] { new RgbColor(1, 2, 3), new RgbColor(4, 5, 6) }, p.ZoneColors);
        Assert.AreEqual(new RgbColor(255, 0, 0), p.KeyColors["escape"], "Tastennamen ohne Groß-/Kleinschreibung");
        Assert.AreEqual(2.5, p.Speed);
        Assert.AreEqual(40, p.Brightness);

        var k = reloaded.Keyboards.Single();
        Assert.AreEqual("Büro", k.DisplayName);
        Assert.AreEqual(profile.Id, k.ProfileId);
        Assert.IsFalse(k.LightingEnabled);
        Assert.IsTrue(k.SupportsRgb);
    }

    [TestMethod]
    public void Json_IsReadableByHumans()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        store.Save();

        var json = File.ReadAllText(store.ProfilesPath);
        StringAssert.Contains(json, "\"Effect\": \"Static\"");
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
              { "Id": "{{id}}", "Name": "  ", "Speed": 99, "Brightness": -5, "PrimaryColor": "#f00",
                "KeyColors": { "w": "#00FF00", "W": "#0000FF" } },
              { "Id": "{{id}}", "Name": "Doppelt" }
            ]
            """);
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.SettingsFileName), """{ "DefaultProfileId": "00000000-0000-0000-0000-000000000001", "FramesPerSecond": 500 }""");
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.KeyboardsFileName), """[ { "Key": "k1", "ProfileId": "00000000-0000-0000-0000-000000000002" }, { "Key": "" } ]""");

        var store = new LumikeyStore(_dir);
        store.Load();

        Assert.AreEqual(2, store.Profiles.Count);
        var first = store.Profiles[0];
        Assert.AreEqual("Unbenanntes Profil", first.Name);
        Assert.AreEqual(RgbProfile.MaxSpeed, first.Speed);
        Assert.AreEqual(0, first.Brightness);
        Assert.AreEqual(new RgbColor(255, 0, 0), first.PrimaryColor);
        Assert.AreEqual(1, first.KeyColors.Count);
        Assert.AreNotEqual(store.Profiles[0].Id, store.Profiles[1].Id, "doppelte IDs werden neu vergeben");
        Assert.AreEqual(store.Profiles[0].Id, store.Settings.DefaultProfileId, "ungültiges Standardprofil wird ersetzt");
        Assert.AreEqual(60, store.Settings.FramesPerSecond);
        Assert.AreEqual(1, store.Keyboards.Count, "Einträge ohne Schlüssel werden verworfen");
        Assert.IsNull(store.Keyboards[0].ProfileId, "Verweis auf fehlendes Profil wird entfernt");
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
