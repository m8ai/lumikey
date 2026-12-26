using System.Text.Json;
using System.Text.Json.Serialization;
using Lumikey.Core.Via;

namespace Lumikey.Core.Models;

/// <summary>Ein RGB-Profil: ein Firmware-Effekt mit Farbe, Helligkeit und Geschwindigkeit.</summary>
public sealed class RgbProfile
{
    public const double MinSpeed = 0.1;
    public const double MaxSpeed = 5.0;

    private string? _effect;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Neues Profil";

    /// <summary>
    /// Effekt als QMK-Schlüssel (z. B. "breathing"). Die Nummer bestimmt erst die Effektliste der jeweiligen Tastatur.
    /// Der Name in der Datei stammt aus älteren Versionen und bleibt, damit diese die Datei weiter lesen können.
    /// </summary>
    [JsonPropertyName("ViaEffect")]
    [JsonConverter(typeof(ViaEffectJsonConverter))]
    public string Effect
    {
        get => _effect ?? ViaEffects.SolidColor;
        set => _effect = value;
    }

    [JsonPropertyName("PrimaryColor")]
    public RgbColor Color { get; set; } = new(0, 120, 255);

    /// <summary>Geschwindigkeit animierter Effekte (0,1 bis 5; 1 = normal).</summary>
    public double Speed { get; set; } = 1.0;

    /// <summary>Helligkeit in Prozent (0 bis 100).</summary>
    public int Brightness { get; set; } = 100;

    /// <summary>Nur zum Einlesen alter Dateien (bis v1.0.12): Lumikey-Effekt, z. B. "Breathing". Wird beim Laden umgerechnet.</summary>
    [JsonPropertyName("Effect")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? LegacyEffect { get; set; }

    /// <summary>Nur zum Einlesen alter Dateien (bis v1.0.12): Zonenfarben. Die erste wird zur Farbe des Profils.</summary>
    [JsonPropertyName("ZoneColors")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RgbColor>? LegacyZoneColors { get; set; }

    public RgbProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Effect = Effect,
        Color = Color,
        Speed = Speed,
        Brightness = Brightness,
    };

    /// <summary>Rechnet alte Dateien um und bringt (evtl. von Hand bearbeitete) Werte in gültige Bereiche.</summary>
    public void Normalize()
    {
        var legacy = LegacyEffect is { ValueKind: JsonValueKind.String } element ? element.GetString() : null;
        if (LegacyEffect is not null && !ViaEffects.IsKnown(_effect))
        {
            // Bisher stand der Tastatur-Effekt auf „Automatisch“: passend zum Lumikey-Effekt.
            _effect = legacy switch
            {
                "Breathing" => ViaEffects.Breathing,
                "SpectrumCycle" => ViaEffects.CycleAll,
                "RainbowWave" => ViaEffects.CycleLeftRight,
                _ => ViaEffects.SolidColor,
            };
        }

        if (legacy == "Zones" && LegacyZoneColors is { Count: > 0 } zones)
        {
            Color = zones[0];
        }

        LegacyEffect = null;
        LegacyZoneColors = null;

        if (!ViaEffects.IsKnown(_effect))
        {
            _effect = ViaEffects.SolidColor;
        }

        Name = string.IsNullOrWhiteSpace(Name) ? "Unbenanntes Profil" : Name.Trim();
        Speed = double.IsFinite(Speed) ? Math.Clamp(Speed, MinSpeed, MaxSpeed) : 1.0;
        Brightness = Math.Clamp(Brightness, 0, 100);
    }
}

/// <summary>Liest den Effekt als Schlüssel oder – aus Lumikey bis 1.0.2 – als Keychron-Effektnummer.</summary>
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
