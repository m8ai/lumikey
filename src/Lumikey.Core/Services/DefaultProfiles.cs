using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Services;

/// <summary>
/// Profile, die beim ersten Start angelegt werden. Alle sind so gewählt, dass VIA-Tastaturen sie vollständig
/// darstellen können: eine Farbe pro Profil, keine Zonen, kein Farbverlauf, keine Einzeltastenfarben, und nur
/// Firmware-Effekte, die sowohl Keychron (auch ältere Firmware mit 13 Effekten) als auch der QMK-Standard
/// (z. B. Ducky ProjectD) kennen.
/// </summary>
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
        },
        new()
        {
            Name = "Atmen Rot",
            Effect = EffectType.Breathing,
            PrimaryColor = new RgbColor(255, 0, 0),
            SecondaryColor = RgbColor.Black,
        },
        new()
        {
            Name = "Abendrot",
            Effect = EffectType.Static,
            PrimaryColor = new RgbColor(255, 70, 0),
        },
        new()
        {
            Name = "Gaming Rot",
            Effect = EffectType.Static,
            PrimaryColor = new RgbColor(255, 0, 0),
        },
        new()
        {
            Name = "Farbspirale",
            Effect = EffectType.SpectrumCycle,
            ViaEffect = "cycle_spiral",
        },
        new()
        {
            Name = "Farbzyklus",
            Effect = EffectType.SpectrumCycle,
            Speed = 0.5,
        },
        new()
        {
            Name = "Regenbogen-Leuchtfeuer",
            Effect = EffectType.RainbowWave,
            ViaEffect = "rainbow_beacon",
        },
        new()
        {
            Name = "Smaragd atmen",
            Effect = EffectType.Breathing,
            PrimaryColor = new RgbColor(0, 210, 120),
            SecondaryColor = RgbColor.Black,
            Speed = 0.7,
        },
        new()
        {
            Name = "Weiß",
            Effect = EffectType.Static,
            PrimaryColor = RgbColor.White,
            Brightness = 80,
        },
    ];

    /// <summary>
    /// Ersetzt Profile durch die Standardprofile. Ein neues Profil übernimmt die ID des alten Profils an derselben
    /// Position, damit Zuordnungen zu Tastaturen und das Standardprofil erhalten bleiben.
    /// </summary>
    public static List<RgbProfile> ReplaceKeepingIds(IReadOnlyList<RgbProfile> existing)
    {
        var profiles = Create();
        for (var i = 0; i < profiles.Count && i < existing.Count; i++)
        {
            profiles[i].Id = existing[i].Id;
        }

        return profiles;
    }

    /// <summary>Ist das Profil auf jeder unterstützten VIA-Tastatur vollständig darstellbar?</summary>
    public static bool WorksOnAllViaKeyboards(RgbProfile profile)
    {
        if (ViaStateMapper.Limitation(profile) is not null)
        {
            return false;
        }

        foreach (var catalog in new[] { ViaEffectCatalog.Keychron, ViaEffectCatalog.Qmk })
        {
            var wanted = profile.ViaEffect ?? ViaStateMapper.AutomaticEffect(profile.Effect);
            if (catalog.NumberOf(wanted) is not { } number || (catalog == ViaEffectCatalog.Keychron && number > OldKeychronEffectCount))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Ältere Keychron-Firmware (VIA-Protokoll 10, z. B. V3) kennt nur die Effekte 1–13.</summary>
    public const int OldKeychronEffectCount = 13;
}
