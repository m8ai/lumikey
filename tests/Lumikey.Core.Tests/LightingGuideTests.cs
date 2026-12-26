using System.Text.Json;
using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class LightingGuideTests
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
    public void IdsFromDevicePath_ReadsVidAndPid()
    {
        var (vid, pid) = LightingGuides.IdsFromDevicePath(
            @"\\?\HID#VID_1C6C&PID_C00C&MI_02&Col01#8&1bd68522&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}\KBD");
        Assert.AreEqual(0x1C6C, vid);
        Assert.AreEqual(0xC00C, pid);

        Assert.AreEqual((null, null), LightingGuides.IdsFromDevicePath("SWD\\SYNTHETICGAMEPAD0"));
        Assert.AreEqual((null, null), LightingGuides.IdsFromDevicePath(null));
    }

    [TestMethod]
    public void BuiltInGuides_CoverAllRequestedModels()
    {
        string[] expected =
        [
            LightingGuides.CherryK5V2Id, LightingGuides.KeychronV3Id, LightingGuides.DuckyOne2SfId,
            LightingGuides.DuckyOne3MiniId, LightingGuides.DuckyTinker75Id, LightingGuides.Akko5087SId,
            LightingGuides.MontechMKeyPro75Id,
        ];
        CollectionAssert.AreEquivalent(expected, LightingGuides.BuiltIn.Select(g => g.Id).ToArray());

        foreach (var guide in LightingGuides.BuiltIn)
        {
            var sections = LightingGuides.ParseSections(guide.Text);
            Assert.IsTrue(sections.Count >= 2, $"{guide.Model}: mindestens zwei Karten");
            var shortcuts = sections.SelectMany(s => s.Lines).Where(l => l.Kind == GuideLineKind.Shortcut).ToList();
            Assert.IsTrue(shortcuts.Count >= 5, $"{guide.Model}: mindestens fünf Tastenkürzel");
            Assert.IsTrue(sections.Any(s => s.Title.Contains("Ein/Aus")), $"{guide.Model}: Karte zum Ein-/Ausschalten");
            Assert.IsFalse(string.IsNullOrWhiteSpace(guide.Source));
        }

        StringAssert.Contains(LightingGuides.Get(LightingGuides.DuckyOne2SfId)!.PartNumbers, "DKME2067ST");
        StringAssert.Contains(LightingGuides.Get(LightingGuides.DuckyTinker75Id)!.PartNumbers, "DKYOTS2025");
    }

    [TestMethod]
    public void Find_RecognizesConnectedModelsByUsbId()
    {
        Assert.AreEqual(LightingGuides.CherryK5V2Id, LightingGuides.Find(0x1C6C, 0xC00C)?.Id);
        Assert.AreEqual(LightingGuides.KeychronV3Id, LightingGuides.Find(0x3434, 0x0333)?.Id);
        Assert.AreEqual(LightingGuides.DuckyTinker75Id, LightingGuides.Find(0x3233, 0x0011)?.Id);
        Assert.AreEqual(LightingGuides.MontechMKeyPro75Id, LightingGuides.Find(0x362D, 0x1701)?.Id);
        Assert.AreEqual(LightingGuides.Akko5087SId, LightingGuides.Find(0x3151, 0x4003)?.Id);
        Assert.IsNull(LightingGuides.Find(0x046D, 0xC548));
        Assert.IsNull(LightingGuides.Find(null, null));
    }

    [TestMethod]
    public void ParseSections_GroupsLinesUnderHeadings()
    {
        var sections = LightingGuides.ParseSections("Vorab\r\n# Licht\r\n\r\nFN + F1 | Licht an\nNur per Kabel.\n|kaputt\nFN + F2 |\n#\n# Leer\n");

        Assert.AreEqual(2, sections.Count, "Leere Abschnitte entfallen");
        Assert.AreEqual("Allgemein", sections[0].Title);
        Assert.AreEqual("Licht", sections[1].Title);
        Assert.AreEqual(new GuideLine(GuideLineKind.Shortcut, "Licht an", "FN + F1"), sections[1].Lines[0]);
        Assert.AreEqual(new GuideLine(GuideLineKind.Note, "Nur per Kabel."), sections[1].Lines[1]);
        Assert.AreEqual(GuideLineKind.Note, sections[1].Lines[2].Kind, "Ohne Tasten vor dem Strich ist es ein Hinweis");
        Assert.AreEqual(GuideLineKind.Note, sections[1].Lines[3].Kind, "Ohne Wirkung nach dem Strich ist es ein Hinweis");
        Assert.AreEqual(0, LightingGuides.ParseSections(null).Count);
    }

    [TestMethod]
    public void Library_ResolvesAutomaticallyOrByAssignment()
    {
        var store = NewStore();
        var library = new GuideLibrary(store);
        var keyboard = new KeyboardRegistry(store).Register("{k5}", "K5 RGB", 0x1C6C, 0xC00C);

        Assert.AreEqual(LightingGuides.CherryK5V2Id, library.ForKeyboard(keyboard)?.Id);

        keyboard.GuideId = LightingGuides.Akko5087SId;
        Assert.AreEqual(LightingGuides.Akko5087SId, library.ForKeyboard(keyboard)?.Id);

        var unknown = new KeyboardRegistry(store).Register("{x}", "Irgendwas");
        Assert.IsNull(library.ForKeyboard(unknown));
    }

    [TestMethod]
    public void Library_EditsBuiltInAndCustomGuidesAndSavesThem()
    {
        var store = NewStore();
        var library = new GuideLibrary(store);

        library.Save(LightingGuides.KeychronV3Id, "x", "y", "# Test\nFn + Z | Etwas");
        var custom = library.CreateCustom("Logitech", "G915");
        library.Save(custom, " Logitech ", " G915 TKL ", "# Ein/Aus\nFn + F5 | Licht");
        var keyboard = new KeyboardRegistry(store).Register("{g}", "G915");
        keyboard.GuideId = custom;
        store.Save();

        var reloaded = NewStore();
        var again = new GuideLibrary(reloaded);
        var v3 = again.Get(LightingGuides.KeychronV3Id)!;
        Assert.IsTrue(v3.IsModified);
        Assert.AreEqual("Keychron", v3.Manufacturer, "Name mitgelieferter Anleitungen bleibt");
        Assert.AreEqual("# Test\nFn + Z | Etwas", v3.Text);

        var g915 = again.Get(custom)!;
        Assert.IsTrue(g915.IsCustom);
        Assert.AreEqual("Logitech G915 TKL", g915.DisplayName);
        Assert.AreEqual(custom, reloaded.Keyboards.Single().GuideId);

        again.ResetOrDelete(LightingGuides.KeychronV3Id);
        Assert.IsFalse(again.Get(LightingGuides.KeychronV3Id)!.IsModified);
        again.ResetOrDelete(custom);
        Assert.IsNull(again.Get(custom));
        Assert.IsNull(reloaded.Keyboards.Single().GuideId, "Zuordnung zur gelöschten Anleitung wird gelöst");
    }

    [TestMethod]
    public void Library_SavingUnchangedBuiltInTextStoresNothing()
    {
        var store = NewStore();
        var library = new GuideLibrary(store);
        library.Save(LightingGuides.CherryK5V2Id, "", "", LightingGuides.Get(LightingGuides.CherryK5V2Id)!.Text.Replace("\n", "\r\n"));
        Assert.AreEqual(0, store.Guides.Count);
    }

    [TestMethod]
    public void Load_MovesOldPerKeyboardGuideIntoLibrary()
    {
        // So hat v1.0.5 eine eigene Anleitung gespeichert.
        var old = new[] { new { Key = "{k5}", DeviceName = "K5 RGB", SupportsVia = true, LightingGuide = "# Alt\nFn + X | Y" } };
        File.WriteAllText(Path.Combine(_dir, LumikeyStore.KeyboardsFileName), JsonSerializer.Serialize(old));

        var store = NewStore();
        var keyboard = store.Keyboards.Single();
        Assert.IsNull(keyboard.LightingGuide);
        Assert.IsNotNull(keyboard.GuideId);
        var guide = new GuideLibrary(store).Get(keyboard.GuideId)!;
        Assert.AreEqual("# Alt\nFn + X | Y", guide.Text);
        Assert.AreEqual("K5 RGB", guide.Model);

        store.Save();
        StringAssert.DoesNotMatch(File.ReadAllText(store.KeyboardsPath), new System.Text.RegularExpressions.Regex("LightingGuide\""));
    }

    private LumikeyStore NewStore()
    {
        var store = new LumikeyStore(_dir);
        store.Load();
        return store;
    }
}
