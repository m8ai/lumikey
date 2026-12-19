using Lumikey.Core.Lighting;
using Lumikey.Core.Models;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class EffectEngineTests
{
    private static readonly LampContext Left = new(0, 0.5);
    private static readonly LampContext Right = new(1, 0.5);

    [TestMethod]
    public void Static_UsesPrimaryColorEverywhere()
    {
        var p = new RgbProfile { Effect = EffectType.Static, PrimaryColor = new(10, 20, 30) };
        Assert.AreEqual(new RgbColor(10, 20, 30), EffectEngine.ComputeColor(p, Left, 0));
        Assert.AreEqual(new RgbColor(10, 20, 30), EffectEngine.ComputeColor(p, Right, 123.4));
    }

    [TestMethod]
    public void Brightness_ScalesResult()
    {
        var p = new RgbProfile { PrimaryColor = new(200, 100, 50), Brightness = 50 };
        Assert.AreEqual(new RgbColor(100, 50, 25), EffectEngine.ComputeColor(p, Left, 0));
    }

    [TestMethod]
    public void KeyColor_OverridesEffect_CaseInsensitive()
    {
        var p = new RgbProfile { PrimaryColor = new(0, 0, 255) };
        p.KeyColors["W"] = new RgbColor(255, 0, 0);

        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, new LampContext(0.3, 0.4, "w"), 0));
        Assert.AreEqual(new RgbColor(0, 0, 255), EffectEngine.ComputeColor(p, new LampContext(0.3, 0.4, "Q"), 0));
        Assert.AreEqual(new RgbColor(0, 0, 255), EffectEngine.ComputeColor(p, new LampContext(0.3, 0.4), 0));
    }

    [TestMethod]
    public void KeyColor_IsAlsoDimmedByBrightness()
    {
        var p = new RgbProfile { Brightness = 50 };
        p.KeyColors["A"] = new RgbColor(200, 0, 0);
        Assert.AreEqual(new RgbColor(100, 0, 0), EffectEngine.ComputeColor(p, new LampContext(0, 0, "A"), 0));
    }

    [TestMethod]
    public void Gradient_GoesFromPrimaryToSecondary()
    {
        var p = new RgbProfile { Effect = EffectType.Gradient, PrimaryColor = new(255, 0, 0), SecondaryColor = new(0, 0, 255) };
        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, Left, 0));
        Assert.AreEqual(new RgbColor(0, 0, 255), EffectEngine.ComputeColor(p, Right, 0));
        Assert.AreEqual(new RgbColor(128, 0, 128), EffectEngine.ComputeColor(p, new LampContext(0.5, 0), 0));
    }

    [TestMethod]
    public void Breathing_StartsAtSecondaryAndPeaksAtPrimary()
    {
        var p = new RgbProfile
        {
            Effect = EffectType.Breathing,
            PrimaryColor = new(255, 0, 0),
            SecondaryColor = RgbColor.Black,
            Speed = 1,
        };

        var halfPeriod = 0.5 / EffectEngine.BreathingHz;
        Assert.AreEqual(RgbColor.Black, EffectEngine.ComputeColor(p, Left, 0));
        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, Left, halfPeriod));
        Assert.AreEqual(RgbColor.Black, EffectEngine.ComputeColor(p, Left, 2 * halfPeriod));
    }

    [TestMethod]
    public void Breathing_FasterSpeedHalvesPeriod()
    {
        var p = new RgbProfile { Effect = EffectType.Breathing, PrimaryColor = new(255, 0, 0), Speed = 2 };
        var halfPeriodAtSpeed2 = 0.25 / EffectEngine.BreathingHz;
        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, Left, halfPeriodAtSpeed2));
    }

    [TestMethod]
    public void SpectrumCycle_SameColorForAllKeys_ChangesOverTime()
    {
        var p = new RgbProfile { Effect = EffectType.SpectrumCycle };
        Assert.AreEqual(EffectEngine.ComputeColor(p, Left, 1), EffectEngine.ComputeColor(p, Right, 1));
        Assert.AreNotEqual(EffectEngine.ComputeColor(p, Left, 0), EffectEngine.ComputeColor(p, Left, 1));
        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, Left, 0));
    }

    [TestMethod]
    public void RainbowWave_DiffersAcrossKeyboard()
    {
        var p = new RgbProfile { Effect = EffectType.RainbowWave };
        var middle = new LampContext(0.5, 0.5);
        Assert.AreNotEqual(EffectEngine.ComputeColor(p, Left, 0), EffectEngine.ComputeColor(p, middle, 0));
        Assert.AreEqual(new RgbColor(0, 255, 255), EffectEngine.ComputeColor(p, middle, 0), "Mitte = Farbton 180°");
    }

    [TestMethod]
    public void Zones_SplitKeyboardEvenly()
    {
        var p = new RgbProfile
        {
            Effect = EffectType.Zones,
            ZoneColors = [new(255, 0, 0), new(0, 255, 0), new(0, 0, 255)],
        };

        Assert.AreEqual(new RgbColor(255, 0, 0), EffectEngine.ComputeColor(p, new LampContext(0.1, 0), 0));
        Assert.AreEqual(new RgbColor(0, 255, 0), EffectEngine.ComputeColor(p, new LampContext(0.5, 0), 0));
        Assert.AreEqual(new RgbColor(0, 0, 255), EffectEngine.ComputeColor(p, new LampContext(0.9, 0), 0));
        Assert.AreEqual(new RgbColor(0, 0, 255), EffectEngine.ComputeColor(p, Right, 0), "x = 1 gehört zur letzten Zone");
    }

    [TestMethod]
    public void Zones_WithoutColors_FallsBackToPrimary()
    {
        var p = new RgbProfile { Effect = EffectType.Zones, PrimaryColor = new(1, 2, 3) };
        Assert.AreEqual(new RgbColor(1, 2, 3), EffectEngine.ComputeColor(p, Left, 0));
    }

    [TestMethod]
    public void IsAnimated_OnlyForMovingEffects()
    {
        Assert.IsFalse(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.Static }));
        Assert.IsFalse(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.Gradient }));
        Assert.IsFalse(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.Zones }));
        Assert.IsTrue(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.Breathing }));
        Assert.IsTrue(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.SpectrumCycle }));
        Assert.IsTrue(EffectEngine.IsAnimated(new RgbProfile { Effect = EffectType.RainbowWave }));
    }

    [TestMethod]
    public void ComputeFrame_FillsBufferAndRejectsSmallBuffer()
    {
        var p = new RgbProfile { PrimaryColor = new(9, 9, 9) };
        var lamps = new[] { Left, Right };
        var buffer = new RgbColor[2];
        EffectEngine.ComputeFrame(p, lamps, 0, buffer);
        CollectionAssert.AreEqual(new[] { new RgbColor(9, 9, 9), new RgbColor(9, 9, 9) }, buffer);

        Assert.ThrowsExactly<ArgumentException>(() => EffectEngine.ComputeFrame(p, lamps, 0, new RgbColor[1]));
    }

    [TestMethod]
    public void Layout_HasUniqueKeysWithinBounds()
    {
        var layout = KeyboardLayout.GermanTkl;
        Assert.AreEqual(layout.Keys.Count, layout.Keys.Select(k => k.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(layout.Keys.Count > 80);
        foreach (var lamp in layout.ToLampContexts())
        {
            Assert.IsTrue(lamp.X is >= 0 and <= 1 && lamp.Y is >= 0 and <= 1, $"{lamp.KeyName} liegt außerhalb");
        }

        Assert.AreEqual("Leertaste", layout.LabelFor("space"));
        Assert.AreEqual("Ü", layout.LabelFor("Oem186"));
        Assert.AreEqual("Unbekannt", layout.LabelFor("Unbekannt"));
    }
}
