using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Services;

/// <summary>Würfelt Effekt, Farbe und Geschwindigkeit eines Profils. Die Helligkeit ist immer 100 %.</summary>
public static class RandomProfile
{
    /// <summary>Name des Profils, das bei jedem Würfeln überschrieben wird. Umbenannt bleibt es erhalten.</summary>
    public const string Name = "Zufall";

    public const double MinSpeed = 0.6;
    public const double MaxSpeed = 1.6;

    /// <param name="profile">Wird überschrieben (außer Id und Name).</param>
    /// <param name="catalog">Effekte der Tastatur; null = nur Effekte, die alle unterstützten Tastaturen kennen.</param>
    /// <param name="lastEffect">Zuletzt gewürfelter Effekt; kommt nicht gleich noch einmal.</param>
    /// <param name="random">Zufallsquelle.</param>
    public static void Roll(RgbProfile profile, ViaEffectCatalog? catalog, string? lastEffect, Random random)
    {
        var effects = (catalog ?? ViaEffectCatalog.KeychronOld).Keys.Where(k => k != lastEffect).ToList();
        profile.Effect = effects[random.Next(effects.Count)];
        profile.Color = RgbColor.FromHsv(random.NextDouble() * 360, 0.85 + random.NextDouble() * 0.15);
        profile.Speed = Math.Round(MinSpeed + random.NextDouble() * (MaxSpeed - MinSpeed), 1);
        profile.Brightness = 100;
    }
}
