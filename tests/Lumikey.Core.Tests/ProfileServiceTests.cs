using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class ProfileServiceTests
{
    private static (LumikeyStore Store, ProfileService Service) Create(params string[] names)
    {
        // Speicher wird nicht geschrieben – ein nicht existierender Pfad genügt.
        var store = new LumikeyStore(Path.Combine(Path.GetTempPath(), "lumikey-nie-angelegt", Guid.NewGuid().ToString("N")));
        store.Profiles.AddRange(names.Select(n => new RgbProfile { Name = n }));
        if (store.Profiles.Count > 0)
        {
            store.Settings.DefaultProfileId = store.Profiles[0].Id;
        }

        return (store, new ProfileService(store));
    }

    [TestMethod]
    public void Create_GeneratesUniqueNames()
    {
        var (store, service) = Create("Neues Profil");
        var p = service.Create();
        Assert.AreEqual("Neues Profil 2", p.Name);
        Assert.AreEqual(2, store.Profiles.Count);
        Assert.AreEqual("neues profil 3", service.Create("neues profil").Name,
            "Duplikatprüfung ohne Groß-/Kleinschreibung, eingegebene Schreibweise bleibt erhalten");
    }

    [TestMethod]
    public void Duplicate_CopiesDeeplyWithNewIdAndName()
    {
        var (store, service) = Create("Basis", "Andere");
        var source = store.Profiles[0];
        source.KeyColors["W"] = new RgbColor(1, 1, 1);
        source.ZoneColors.Add(new RgbColor(2, 2, 2));

        var copy = service.Duplicate(source);

        Assert.AreNotEqual(source.Id, copy.Id);
        Assert.AreEqual("Basis (Kopie)", copy.Name);
        Assert.AreEqual(1, store.Profiles.IndexOf(copy), "Kopie steht direkt hinter dem Original");

        copy.KeyColors["W"] = new RgbColor(9, 9, 9);
        copy.ZoneColors[0] = new RgbColor(9, 9, 9);
        Assert.AreEqual(new RgbColor(1, 1, 1), source.KeyColors["W"]);
        Assert.AreEqual(new RgbColor(2, 2, 2), source.ZoneColors[0]);

        Assert.AreEqual("Basis (Kopie) 2", service.Duplicate(source).Name);
    }

    [TestMethod]
    public void ValidateName_ChecksEmptyLengthAndDuplicates()
    {
        var (store, service) = Create("Rot", "Blau");
        Assert.IsNotNull(service.ValidateName(""));
        Assert.IsNotNull(service.ValidateName("   "));
        Assert.IsNotNull(service.ValidateName(new string('x', ProfileService.MaxNameLength + 1)));
        Assert.IsNotNull(service.ValidateName("blau"));
        Assert.IsNull(service.ValidateName("Grün"));
        Assert.IsNull(service.ValidateName("Rot", except: store.Profiles[0]), "eigener Name ist erlaubt");
    }

    [TestMethod]
    public void Rename_TrimsAndRejectsDuplicates()
    {
        var (store, service) = Create("Rot", "Blau");
        service.Rename(store.Profiles[0], "  Feuer  ");
        Assert.AreEqual("Feuer", store.Profiles[0].Name);
        Assert.ThrowsExactly<ArgumentException>(() => service.Rename(store.Profiles[0], "Blau"));
    }

    [TestMethod]
    public void Delete_LastProfileIsRefused()
    {
        var (store, service) = Create("Einzig");
        Assert.IsFalse(service.Delete(store.Profiles[0]));
        Assert.AreEqual(1, store.Profiles.Count);
    }

    [TestMethod]
    public void Delete_ReassignsDefaultAndKeyboards()
    {
        var (store, service) = Create("A", "B");
        var a = store.Profiles[0];
        var b = store.Profiles[1];
        var keyboard = new KeyboardEntry { Key = "k", ProfileId = a.Id };
        store.Keyboards.Add(keyboard);

        Assert.IsTrue(service.Delete(a));

        Assert.AreEqual(b.Id, store.Settings.DefaultProfileId);
        Assert.IsNull(keyboard.ProfileId);
        Assert.AreSame(b, service.ResolveFor(keyboard));
    }

    [TestMethod]
    public void ResolveFor_UsesAssignedOrDefault()
    {
        var (store, service) = Create("A", "B");
        var keyboard = new KeyboardEntry { Key = "k" };
        Assert.AreSame(store.Profiles[0], service.ResolveFor(keyboard));

        keyboard.ProfileId = store.Profiles[1].Id;
        Assert.AreSame(store.Profiles[1], service.ResolveFor(keyboard));

        service.SetDefault(store.Profiles[1]);
        keyboard.ProfileId = Guid.NewGuid(); // verwaistes Profil
        Assert.AreSame(store.Profiles[1], service.ResolveFor(keyboard));
    }

    [TestMethod]
    public void KeyboardRegistry_RegistersUpdatesAndForgets()
    {
        var (store, _) = Create("A");
        var registry = new KeyboardRegistry(store);

        var first = registry.Register("{X}", "Gerät A", supportsRgb: true);
        var again = registry.Register("{x}", "Gerät A (neu)", supportsRgb: false);

        Assert.AreSame(first, again, "Schlüssel ohne Groß-/Kleinschreibung");
        Assert.AreEqual("Gerät A (neu)", again.DeviceName);
        Assert.IsTrue(again.SupportsRgb, "einmal erkannte RGB-Fähigkeit bleibt erhalten");
        Assert.AreEqual(1, store.Keyboards.Count);

        Assert.IsTrue(registry.Forget("{X}"));
        Assert.AreEqual(0, store.Keyboards.Count);
        Assert.ThrowsExactly<ArgumentException>(() => registry.Register(" ", "x", false));
    }
}
