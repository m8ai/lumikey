using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class LightingGuideTests
{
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
    public void CherryK5V2_HasBuiltInGuideWithLightingShortcuts()
    {
        var guide = LightingGuides.Find(0x1C6C, 0xC00C);
        Assert.IsNotNull(guide);
        StringAssert.Contains(guide.Model, "K5V2");

        var lines = LightingGuides.Parse(guide.Text);
        var shortcuts = lines.Where(l => l.Kind == GuideLineKind.Shortcut).ToList();
        Assert.IsTrue(shortcuts.Count >= 10);
        Assert.IsTrue(shortcuts.Any(s => s.Keys!.Contains("LED ON/OFF") && s.Text.Contains("ein- oder ausschalten")));
        Assert.IsTrue(lines.Any(l => l.Kind == GuideLineKind.Heading));
        Assert.IsTrue(shortcuts.All(s => s.Keys!.StartsWith("FN", StringComparison.Ordinal)));

        Assert.IsNull(LightingGuides.Find(0x3434, 0x0333), "Keychron V3 wird über VIA gesteuert und hat keine Anleitung");
        Assert.IsNull(LightingGuides.Find(null, null));
    }

    [TestMethod]
    public void Parse_RecognizesHeadingsShortcutsAndNotes()
    {
        var lines = LightingGuides.Parse("# Licht\r\n\r\nFN + F1 | Licht an\nNur per Kabel.\n|kaputt\nFN + F2 |\n");

        Assert.AreEqual(5, lines.Count);
        Assert.AreEqual(new GuideLine(GuideLineKind.Heading, "Licht"), lines[0]);
        Assert.AreEqual(new GuideLine(GuideLineKind.Shortcut, "Licht an", "FN + F1"), lines[1]);
        Assert.AreEqual(new GuideLine(GuideLineKind.Note, "Nur per Kabel."), lines[2]);
        Assert.AreEqual(GuideLineKind.Note, lines[3].Kind, "Ohne Tasten vor dem Strich ist es ein Hinweis");
        Assert.AreEqual(GuideLineKind.Note, lines[4].Kind, "Ohne Wirkung nach dem Strich ist es ein Hinweis");
        Assert.AreEqual(0, LightingGuides.Parse(null).Count);
    }

    [TestMethod]
    public void Registry_StoresUsbIdsAndKeepsOwnGuide()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lumikey-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new LumikeyStore(dir);
            store.Load();
            var registry = new KeyboardRegistry(store);
            var entry = registry.Register("{abc}", "K5 RGB", supportsRgb: false, vendorId: 0x1C6C, productId: 0xC00C);
            entry.LightingGuide = "FN + X | Test";
            store.Save();

            var reloaded = new LumikeyStore(dir);
            reloaded.Load();
            var again = new KeyboardRegistry(reloaded).Register("{abc}", "K5 RGB", supportsRgb: false);
            Assert.AreEqual(0x1C6C, again.VendorId, "Ohne neue Kennung bleibt die gespeicherte erhalten");
            Assert.AreEqual(0xC00C, again.ProductId);
            Assert.AreEqual("FN + X | Test", again.LightingGuide);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
