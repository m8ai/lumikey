namespace Lumikey.Core.Via;

/// <summary>
/// Konstanten und Paketaufbau des VIA-Protokolls (QMK-Firmware, z. B. Keychron).
/// Pakete sind immer 32 Byte lang und gehen über die "Raw HID"-Schnittstelle der Tastatur
/// (Usage Page 0xFF60, Usage 0x61).
/// </summary>
public static class ViaProtocol
{
    public const ushort RawHidUsagePage = 0xFF60;
    public const ushort RawHidUsage = 0x61;
    public const int PacketSize = 32;

    // Befehle
    public const byte GetProtocolVersion = 0x01;
    public const byte CustomSetValue = 0x07;   // ab Protokoll 11; vorher "lighting_set_value"
    public const byte CustomGetValue = 0x08;   // ab Protokoll 11; vorher "lighting_get_value"
    public const byte CustomSave = 0x09;       // ab Protokoll 11; vorher "lighting_save"
    public const byte Unhandled = 0xFF;

    /// <summary>
    /// Ab dieser Protokollversion werden Kanäle (channel) verwendet (QMK 0.19, VIA 3).
    /// Firmware mit Protokoll 10 (z. B. ältere Keychron V-Serie) kennt nur die alten Werte 0x80–0x83
    /// und ignoriert Kanal-Befehle stillschweigend, ohne sie als unbekannt zu melden.
    /// </summary>
    public const ushort FirstChannelProtocol = 11;

    // Werte innerhalb eines Beleuchtungskanals (ab Protokoll 11)
    public const byte ValueBrightness = 1;
    public const byte ValueEffect = 2;
    public const byte ValueEffectSpeed = 3;
    public const byte ValueColor = 4;

    // Werte im alten Protokoll (bis Protokoll 10, ohne Kanal)
    public const byte LegacyBrightness = 0x80;
    public const byte LegacyEffect = 0x81;
    public const byte LegacyEffectSpeed = 0x82;
    public const byte LegacyColor = 0x83;

    /// <summary>Höchste Geschwindigkeitsstufe im alten Protokoll (0–3; größere Werte setzt die Firmware auf 2).</summary>
    public const byte LegacyMaxSpeed = 3;

    /// <summary>
    /// QMK-Geschwindigkeit 0–255 → Stufe 0–3 des alten Protokolls.
    /// Grenzen entsprechen den Lumikey-Geschwindigkeiten 0,75 / 1,5 / 3, damit "normal" (1) Stufe 1 ist.
    /// </summary>
    public static byte ToLegacySpeed(byte speed) => speed switch
    {
        < 92 => 0,
        < 144 => 1,
        < 192 => 2,
        _ => LegacyMaxSpeed,
    };

    public static byte[] Packet(params byte[] bytes)
    {
        if (bytes.Length > PacketSize)
        {
            throw new ArgumentException("Ein VIA-Paket ist höchstens 32 Byte lang.", nameof(bytes));
        }

        var packet = new byte[PacketSize];
        bytes.CopyTo(packet, 0);
        return packet;
    }

    /// <summary>
    /// Gehört die Antwort zu diesem Befehl? Windows liefert Antworten an jedes Programm, das die Schnittstelle
    /// geöffnet hat (z. B. VIA im Browser). Fremde Antworten dürfen nicht als eigene gewertet werden.
    /// QMK schickt das Paket zurück; bei unbekannten Befehlen ist nur Byte 0 durch 0xFF ersetzt.
    /// </summary>
    public static bool IsResponseTo(byte[] packet, byte[] response)
    {
        if (packet.Length == 0 || response.Length == 0 || (response[0] != packet[0] && response[0] != Unhandled))
        {
            return false;
        }

        var length = Math.Min(packet.Length, response.Length);
        switch (packet[0])
        {
            case CustomSetValue:
                // Setzen: das ganze Paket kommt unverändert zurück.
                for (var i = 1; i < length; i++)
                {
                    if (response[i] != packet[i])
                    {
                        return false;
                    }
                }

                return true;
            case CustomGetValue:
                // Lesen: Kanal und Wert-ID kommen zurück (altes Protokoll: nur die Wert-ID, danach der Wert).
                return length > 1 && response[1] == packet[1] && (packet[1] >= LegacyBrightness || length < 3 || response[2] == packet[2]);
            case CustomSave:
                return length < 2 || response[1] == packet[1];
            default:
                return true;
        }
    }

    public static bool IsUnhandled(byte[] response) => response.Length == 0 || response[0] == Unhandled;

    public static ushort ParseProtocolVersion(byte[] response) =>
        response.Length >= 3 && response[0] == GetProtocolVersion
            ? (ushort)(response[1] << 8 | response[2])
            : (ushort)0;
}

/// <summary>Beleuchtungsart, die eine VIA-Firmware anbietet.</summary>
public enum ViaLightingChannel : byte
{
    None = 0,
    /// <summary>Einfarbige Hintergrundbeleuchtung (nur Helligkeit).</summary>
    Backlight = 1,
    /// <summary>RGB-Leiste/Unterbodenbeleuchtung (rgblight).</summary>
    RgbLight = 2,
    /// <summary>RGB pro Taste, Effekte laufen in der Tastatur (rgb_matrix) – typisch für Keychron.</summary>
    RgbMatrix = 3,
}

/// <summary>Kommunikationsweg zur Tastatur: sendet ein 32-Byte-Paket und liefert die 32-Byte-Antwort.</summary>
public interface IViaTransport : IAsyncDisposable
{
    Task<byte[]> ExchangeAsync(byte[] packet, CancellationToken cancellationToken = default);
}

public sealed class ViaException(string message) : Exception(message);
