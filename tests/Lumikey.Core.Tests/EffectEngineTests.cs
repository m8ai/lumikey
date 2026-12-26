using Lumikey.Core.Lighting;
using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class EffectEngineTests
{
    private static readonly LampContext Left = new(0, 0.5);
    private static readonly LampContext Right = new(1, 0.5);
    private static readonly RgbColor Red = new(255, 0, 0);

    [TestMethod]
    public void SolidColor_UsesProfileColorEverywhere()
    {
        var p = new RgbProfile { Color = new(10, 20, 30) };
        Assert.AreEqual(new RgbColor(10, 20, 30), EffectEngine.ComputeColor(p, Left, 0));
        Assert.AreEqual(new RgbColor(10, 20, 30), EffectEngine.ComputeColor(p, Right, 123.4));
    }

    [TestMethod]
    public void Brightness_ScalesResult()
    {
        var p = new RgbProfile { Color = new(200, 100, 50), Brightness = 50 };
        Assert.AreEqual(new RgbColor(100, 50, 25), EffectEngine.ComputeColor(p, Left, 0));
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(2.0)]
    public void Breathing_GoesFromDarkToColorAndBack(double speed)
    {
        var p = new RgbProfile { Effect = ViaEffects.Breathing, Color = Red, Speed = speed };
        var halfPeriod = 0.5 / EffectEngine.BreathingHz / speed;
        Assert.AreEqual(RgbColor.Black, EffectEngine.ComputeColor(p, Left, 0));
        Assert.AreEqual(Red, EffectEngine.ComputeColor(p, Left, halfPeriod));
        Assert.AreEqual(RgbColor.Black, EffectEngine.ComputeColor(p, Left, 2 * halfPeriod));
    }

    [TestMethod]
    public void CycleAll_SameColorForAllKeys_ChangesOverTime()
    {
        var p = new RgbProfile { Effect = ViaEffects.CycleAll };
        Assert.AreEqual(EffectEngine.ComputeColor(p, Left, 1), EffectEngine.ComputeColor(p, Right, 1));
        Assert.AreNotEqual(EffectEngine.ComputeColor(p, Left, 0), EffectEngine.ComputeColor(p, Left, 1));
        Assert.AreEqual(Red, EffectEngine.ComputeColor(p, Left, 0));
    }

    [TestMethod]
    public void CycleLeftRight_DiffersAcrossKeyboard()
    {
        var p = new RgbProfile { Effect = ViaEffects.CycleLeftRight };
        Assert.AreEqual(new RgbColor(0, 255, 255), EffectEngine.ComputeColor(p, new LampContext(0.5, 0.5), 0), "Mitte = Farbton 180°");
        Assert.AreNotEqual(EffectEngine.ComputeColor(p, Left, 0), EffectEngine.ComputeColor(p, new LampContext(0.5, 0.5), 0));
    }

    [TestMethod]
    public void EveryEffect_HasItsOwnPreview()
    {
        var lamps = KeyboardLayout.GermanTkl.ToLampContexts();
        foreach (var effect in ViaEffects.All)
        {
            var p = new RgbProfile { Effect = effect.Key, Color = new(0, 140, 255) };
            Assert.AreEqual(effect.IsAnimated, EffectEngine.IsAnimated(p), effect.Key);

            // Über einige Sekunden: Es leuchtet etwas, und animierte Effekte zeigen mehr als eine Farbe.
            var colors = Enumerable.Range(0, 60).SelectMany(i => lamps.Select(l => EffectEngine.ComputeColor(p, l, i * 0.13))).ToHashSet();
            Assert.IsTrue(colors.Any(c => c != RgbColor.Black), $"{effect.Key} bleibt dunkel");
            Assert.AreEqual(effect.IsAnimated, colors.Count > 1, $"{effect.Key}: {colors.Count} Farben");
        }
    }

    [TestMethod]
    public void Layout_HasUniqueKeysWithinBounds()
    {
        var layout = KeyboardLayout.GermanTkl;
        Assert.AreEqual(layout.Keys.Count, layout.Keys.Select(k => k.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(layout.Keys.Count > 80);
        Assert.IsTrue(layout.ToLampContexts().All(l => l.X is >= 0 and <= 1 && l.Y is >= 0 and <= 1));
    }
}
