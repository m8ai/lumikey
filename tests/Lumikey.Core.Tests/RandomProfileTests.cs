using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Via;

namespace Lumikey.Core.Tests;

[TestClass]
public sealed class RandomProfileTests
{
    [TestMethod]
    public void Roll_StaysWithinLimitsAndNeverRepeatsEffect()
    {
        var random = new Random(1);
        foreach (var catalog in new[] { ViaEffectCatalog.Keychron, ViaEffectCatalog.KeychronOld, ViaEffectCatalog.Qmk })
        {
            var profile = new RgbProfile { Name = "Zufall", Brightness = 20 };
            var id = profile.Id;
            var seen = new HashSet<string>();
            string? last = null;
            for (var i = 0; i < 2000; i++)
            {
                RandomProfile.Roll(profile, catalog, last, random);

                Assert.IsNotNull(catalog.NumberOf(profile.Effect), $"{catalog.Name} kennt {profile.Effect} nicht");
                Assert.AreNotEqual(last, profile.Effect);
                Assert.IsTrue(profile.Speed is >= RandomProfile.MinSpeed and <= RandomProfile.MaxSpeed);
                Assert.AreEqual(100, profile.Brightness);
                var (r, g, b) = profile.Color;
                Assert.AreEqual(255, Math.Max(r, Math.Max(g, b)), "volle Leuchtkraft");
                Assert.IsLessThan(40, (int)Math.Min(r, Math.Min(g, b)), "kräftig, kein Grau");
                last = profile.Effect;
                seen.Add(last);
            }

            Assert.AreEqual(catalog.Keys.Count, seen.Count, "jeder Effekt kommt vor");
            Assert.AreEqual((id, "Zufall"), (profile.Id, profile.Name));
        }
    }

    [TestMethod]
    public void Roll_WithoutKeyboard_UsesEffectsEveryKeyboardKnows()
    {
        var random = new Random(2);
        var profile = new RgbProfile();
        for (var i = 0; i < 500; i++)
        {
            RandomProfile.Roll(profile, null, null, random);
            Assert.IsNotNull(ViaEffectCatalog.Keychron.NumberOf(profile.Effect));
            Assert.IsNotNull(ViaEffectCatalog.KeychronOld.NumberOf(profile.Effect));
            Assert.IsNotNull(ViaEffectCatalog.Qmk.NumberOf(profile.Effect));
        }
    }
}
