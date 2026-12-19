using Lumikey.Core.Models;

namespace Lumikey.Core.Services;

/// <summary>Profile, die beim ersten Start angelegt werden.</summary>
public static class DefaultProfiles
{
    public static List<RgbProfile> Create() =>
    [
        new()
        {
            Name = "Eisblau",
            Effect = EffectType.Static,
            PrimaryColor = new RgbColor(0, 140, 255),
        },
        new()
        {
            Name = "Regenbogenwelle",
            Effect = EffectType.RainbowWave,
            Speed = 1.0,
        },
        new()
        {
            Name = "Atmen Rot",
            Effect = EffectType.Breathing,
            PrimaryColor = new RgbColor(255, 0, 0),
            SecondaryColor = RgbColor.Black,
            Speed = 1.0,
        },
        new()
        {
            Name = "Sonnenuntergang",
            Effect = EffectType.Gradient,
            PrimaryColor = new RgbColor(255, 60, 0),
            SecondaryColor = new RgbColor(160, 0, 255),
        },
        new()
        {
            Name = "Gaming WASD",
            Effect = EffectType.Static,
            PrimaryColor = new RgbColor(40, 40, 60),
            KeyColors = new(StringComparer.OrdinalIgnoreCase)
            {
                ["W"] = new RgbColor(255, 0, 0),
                ["A"] = new RgbColor(255, 0, 0),
                ["S"] = new RgbColor(255, 0, 0),
                ["D"] = new RgbColor(255, 0, 0),
                ["Space"] = new RgbColor(255, 150, 0),
                ["LeftShift"] = new RgbColor(255, 150, 0),
                ["LeftControl"] = new RgbColor(255, 150, 0),
            },
        },
        new()
        {
            Name = "Drei Zonen",
            Effect = EffectType.Zones,
            ZoneColors = [new RgbColor(0, 200, 120), new RgbColor(255, 255, 255), new RgbColor(255, 40, 80)],
        },
    ];
}
