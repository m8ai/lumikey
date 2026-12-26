namespace Lumikey.Core.Via;

/// <summary>Was die Tastatur beim Prüfen gemeldet hat.</summary>
/// <param name="UsesChannels">true: Befehle mit Kanal (Protokoll 11+); false: alte Wert-IDs 0x80–0x83.</param>
public sealed record ViaCapabilities(ushort ProtocolVersion, ViaLightingChannel Channel, bool UsesChannels)
{
    public string Description => Channel switch
    {
        ViaLightingChannel.RgbMatrix => $"VIA (Protokoll {ProtocolVersion}) · RGB pro Taste",
        ViaLightingChannel.RgbLight => $"VIA (Protokoll {ProtocolVersion}) · RGB-Beleuchtung",
        ViaLightingChannel.Backlight => $"VIA (Protokoll {ProtocolVersion}) · einfarbige Beleuchtung",
        _ => $"VIA (Protokoll {ProtocolVersion}) · keine Beleuchtung",
    };
}

/// <summary>
/// Steuert die Beleuchtung einer VIA-Tastatur. Sendet nur Werte, die sich gegenüber dem
/// zuletzt gesendeten Zustand geändert haben, damit Schieberegler flüssig bleiben.
/// Änderungen sind flüchtig, bis <see cref="SaveAsync"/> sie im Speicher der Tastatur ablegt.
/// </summary>
public sealed class ViaLightingClient(IViaTransport transport)
{
    private ViaLightingState? _lastSent;

    public ViaCapabilities? Capabilities { get; private set; }

    /// <summary>Fragt Protokollversion und Beleuchtungsart ab. Liefert null, wenn keine Beleuchtung steuerbar ist.</summary>
    public async Task<ViaCapabilities?> ProbeAsync(CancellationToken cancellationToken = default)
    {
        var versionResponse = await transport.ExchangeAsync(ViaProtocol.Packet(ViaProtocol.GetProtocolVersion), cancellationToken);
        var version = ViaProtocol.ParseProtocolVersion(versionResponse);
        if (version == 0)
        {
            return null;
        }

        if (version >= ViaProtocol.FirstChannelProtocol)
        {
            // Bevorzugt RGB pro Taste (Keychron), dann RGB-Leiste, dann einfarbig.
            foreach (var channel in new[] { ViaLightingChannel.RgbMatrix, ViaLightingChannel.RgbLight, ViaLightingChannel.Backlight })
            {
                var response = await transport.ExchangeAsync(
                    ViaProtocol.Packet(ViaProtocol.CustomGetValue, (byte)channel, ViaProtocol.ValueBrightness), cancellationToken);
                if (!ViaProtocol.IsUnhandled(response))
                {
                    return Capabilities = new ViaCapabilities(version, channel, UsesChannels: true);
                }
            }

            // Manche Firmware meldet eine neue Version, kennt aber nur die alten Werte.
        }

        // Altes Protokoll (bis Version 10): ein gemeinsamer Satz Beleuchtungswerte ohne Kanal.
        var legacy = await transport.ExchangeAsync(ViaProtocol.Packet(ViaProtocol.CustomGetValue, ViaProtocol.LegacyBrightness), cancellationToken);
        return ViaProtocol.IsUnhandled(legacy) ? null : Capabilities = new ViaCapabilities(version, ViaLightingChannel.RgbLight, UsesChannels: false);
    }

    /// <summary>Überträgt den Zustand. Mit force wird alles neu gesendet (z. B. nach dem Anstecken).</summary>
    public async Task ApplyAsync(ViaLightingState state, bool force = false, CancellationToken cancellationToken = default)
    {
        var caps = Capabilities ?? throw new InvalidOperationException("Die Tastatur wurde noch nicht geprüft (ProbeAsync).");
        var last = force ? null : _lastSent;
        if (last == state)
        {
            return;
        }

        // Bricht die Übertragung unterwegs ab, ist der Stand der Tastatur unbekannt: Der nächste Versuch sendet dann alles.
        _lastSent = null;

        if (caps.Channel == ViaLightingChannel.Backlight)
        {
            // Nur Helligkeit möglich: aus = Helligkeit 0.
            var level = state.IsOff ? (byte)0 : state.Brightness;
            if (last is null || (last.Value.IsOff ? 0 : last.Value.Brightness) != level)
            {
                await SetAsync(caps, ViaProtocol.ValueBrightness, ViaProtocol.LegacyBrightness, cancellationToken, level);
            }

            _lastSent = state;
            return;
        }

        if (state.IsOff)
        {
            if (last is null || !last.Value.IsOff)
            {
                await SetAsync(caps, ViaProtocol.ValueEffect, ViaProtocol.LegacyEffect, cancellationToken, ViaEffects.Off);
            }

            _lastSent = state;
            return;
        }

        var turningOn = last is null || last.Value.IsOff;
        if (turningOn && !caps.UsesChannels)
        {
            // Alte Firmware (Protokoll 10, z. B. Keychron V3): Solange die Beleuchtung aus ist, verwirft sie
            // Helligkeit und Effekt. Der erste Effekt-Befehl schaltet nur ein (und setzt Effekt 1) –
            // daher zuerst einschalten, dann alle Werte senden; der Effekt folgt unten ein zweites Mal.
            await SetAsync(caps, ViaProtocol.ValueEffect, ViaProtocol.LegacyEffect, cancellationToken, state.Effect);
        }

        if (last is null || last.Value.Hue != state.Hue || last.Value.Saturation != state.Saturation)
        {
            await SetAsync(caps, ViaProtocol.ValueColor, ViaProtocol.LegacyColor, cancellationToken, state.Hue, state.Saturation);
        }

        if (last is null || last.Value.Brightness != state.Brightness)
        {
            await SetAsync(caps, ViaProtocol.ValueBrightness, ViaProtocol.LegacyBrightness, cancellationToken, state.Brightness);
        }

        if (last is null || last.Value.Speed != state.Speed)
        {
            var speed = caps.UsesChannels ? state.Speed : ViaProtocol.ToLegacySpeed(state.Speed);
            await SetAsync(caps, ViaProtocol.ValueEffectSpeed, ViaProtocol.LegacyEffectSpeed, cancellationToken, speed);
        }

        if (turningOn || last!.Value.Effect != state.Effect)
        {
            await SetAsync(caps, ViaProtocol.ValueEffect, ViaProtocol.LegacyEffect, cancellationToken, state.Effect);
        }

        _lastSent = state;
    }

    /// <summary>Speichert die aktuellen Einstellungen dauerhaft in der Tastatur (EEPROM).</summary>
    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        var caps = Capabilities ?? throw new InvalidOperationException("Die Tastatur wurde noch nicht geprüft (ProbeAsync).");
        var packet = caps.UsesChannels
            ? ViaProtocol.Packet(ViaProtocol.CustomSave, (byte)caps.Channel)
            : ViaProtocol.Packet(ViaProtocol.CustomSave);
        var response = await transport.ExchangeAsync(packet, cancellationToken);
        if (ViaProtocol.IsUnhandled(response))
        {
            throw new ViaException("Die Tastatur hat das Speichern abgelehnt.");
        }
    }

    private async Task SetAsync(ViaCapabilities caps, byte valueId, byte legacyValueId, CancellationToken cancellationToken, params byte[] data)
    {
        byte[] header = caps.UsesChannels
            ? [ViaProtocol.CustomSetValue, (byte)caps.Channel, valueId]
            : [ViaProtocol.CustomSetValue, legacyValueId];
        var response = await transport.ExchangeAsync(ViaProtocol.Packet([.. header, .. data]), cancellationToken);
        if (ViaProtocol.IsUnhandled(response))
        {
            throw new ViaException("Die Tastatur hat einen Beleuchtungsbefehl abgelehnt.");
        }
    }
}
