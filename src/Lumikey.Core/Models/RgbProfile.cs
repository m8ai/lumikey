using System.Text.Json;
using System.Text.Json.Serialization;
using Lumikey.Core.Via;

namespace Lumikey.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<EffectType>))]
public enum EffectType
{
    /// <summary>Eine feste Farbe für alle Tasten.</summary>
    Static,
    /// <summary>Pulsiert zwischen Primär- und Sekundärfarbe.</summary>
    Breathing,
    /// <summary>Alle Tasten durchlaufen gemeinsam das Farbspektrum.</summary>
    SpectrumCycle,
    /// <summary>Regenbogen läuft von links nach rechts über die Tastatur.</summary>
    RainbowWave,
    /// <summary>Fester Verlauf von Primär- (links) zu Sekundärfarbe (rechts).</summary>
    Gradient,
    /// <summary>Tastatur in gleich breite Zonen mit eigenen Farben aufgeteilt.</summary>
    Zones,
}

/// <summary>Ein RGB-Profil: Effekt, Farben und Einzeltastenfarben.</summary>
public sealed class RgbProfile
{
    public const double MinSpeed = 0.1;
    public const double MaxSpeed = 5.0;
    public const int MaxZones = 8;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Neues Profil";
    public EffectType Effect { get; set; } = EffectType.Static;
    public RgbColor PrimaryColor { get; set; } = new(0, 120, 255);
    public RgbColor SecondaryColor { get; set; } = RgbColor.Black;

    /// <summary>Geschwindigkeit animierter Effekte (0,1 bis 5; 1 = normal).</summary>
    public double Speed { get; set; } = 1.0;

    /// <summary>Helligkeit in Prozent (0 bis 100).</summary>
    public int Brightness { get; set; } = 100;

    /// <summary>Farben für den Effekt "Zonen", von links nach rechts.</summary>
    public List<RgbColor> ZoneColors { get; set; } = [];

    /// <summary>
    /// Feste Farben für einzelne Tasten (überschreiben den Effekt).
    /// Schlüssel ist der Tastenname, z. B. "W", "Escape" oder "Oem186".
    /// </summary>
    public Dictionary<string, RgbColor> KeyColors { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Effekt für VIA-Tastaturen (z. B. Keychron, Ducky), die Effekte selbst berechnen.
    /// null = automatisch aus <see cref="Effect"/> ableiten; sonst der QMK-Schlüssel des Effekts
    /// (z. B. "breathing"). Die Nummer bestimmt erst die Effektliste der jeweiligen Tastatur.
    /// Ältere Dateien mit Keychron-Nummern werden beim Laden umgerechnet.
    /// </summary>
    [JsonConverter(typeof(ViaEffectJsonConverter))]
    public string? ViaEffect { get; set; }

    public RgbProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Effect = Effect,
        PrimaryColor = PrimaryColor,
        SecondaryColor = SecondaryColor,
        Speed = Speed,
        Brightness = Brightness,
        ZoneColors = [.. ZoneColors],
        KeyColors = new Dictionary<string, RgbColor>(KeyColors, StringComparer.OrdinalIgnoreCase),
        ViaEffect = ViaEffect,
    };

    /// <summary>Bringt Werte aus (evtl. von Hand bearbeiteten) Dateien in gültige Bereiche.</summary>
    public void Normalize()
    {
        Name = string.IsNullOrWhiteSpace(Name) ? "Unbenanntes Profil" : Name.Trim();
        Speed = double.IsFinite(Speed) ? Math.Clamp(Speed, MinSpeed, MaxSpeed) : 1.0;
        Brightness = Math.Clamp(Brightness, 0, 100);
        ZoneColors ??= [];
        if (ZoneColors.Count > MaxZones)
        {
            ZoneColors.RemoveRange(MaxZones, ZoneColors.Count - MaxZones);
        }

        var keyColors = new Dictionary<string, RgbColor>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, color) in KeyColors ?? [])
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                keyColors[key.Trim()] = color;
            }
        }

        KeyColors = keyColors;
        if (!ViaEffects.IsKnown(ViaEffect))
        {
            ViaEffect = null;
        }

        if (!Enum.IsDefined(Effect))
        {
            Effect = EffectType.Static;
        }
    }
}

/// <summary>Liest den VIA-Effekt als Schlüssel oder – aus Lumikey bis 1.0.2 – als Keychron-Effektnummer.</summary>
internal sealed class ViaEffectJsonConverter : JsonConverter<string?>
{
    public override bool HandleNull => true;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.Null => null,
        JsonTokenType.String => reader.GetString(),
        JsonTokenType.Number when reader.TryGetInt32(out var number) => ViaEffectCatalog.Keychron.KeyOf(number),
        _ => SkipAndReturnNull(ref reader),
    };

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }

    private static string? SkipAndReturnNull(ref Utf8JsonReader reader)
    {
        reader.Skip();
        return null;
    }
}
