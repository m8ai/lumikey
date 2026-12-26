using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Services;

/// <summary>
/// Profile, die beim ersten Start angelegt werden. Alle Effekte kennt jede unterstützte Firmware:
/// Keychron (auch ältere mit 13 Effekten), Montech und der QMK-Standard (z. B. Ducky ProjectD).
/// </summary>
public static class DefaultProfiles
{
    public static List<RgbProfile> Create() =>
    [
        new() { Name = "Eisblau", Color = new(0, 140, 255) },
        new() { Name = "Regenbogenwelle", Effect = ViaEffects.CycleLeftRight },
        new() { Name = "Atmen Rot", Effect = ViaEffects.Breathing, Color = new(255, 0, 0) },
        new() { Name = "Abendrot", Color = new(255, 70, 0) },
        new() { Name = "Gaming Rot", Color = new(255, 0, 0) },
        new() { Name = "Farbspirale", Effect = "cycle_spiral" },
        new() { Name = "Farbzyklus", Effect = ViaEffects.CycleAll, Speed = 0.5 },
        new() { Name = "Regenbogen-Leuchtfeuer", Effect = "rainbow_beacon" },
        new() { Name = "Smaragd atmen", Effect = ViaEffects.Breathing, Color = new(0, 210, 120), Speed = 0.7 },
        new() { Name = "Weiß", Color = RgbColor.White, Brightness = 80 },
    ];
}
