using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.Core.Tests;

/// <summary>Simulierte VIA-Tastatur: beantwortet Befehle wie eine QMK-Firmware.</summary>
internal sealed class FakeViaKeyboard(ushort protocol = 12, params ViaLightingChannel[] channels) : IViaTransport
{
    public List<byte[]> Sent { get; } = [];
    public bool Disposed { get; private set; }

    public Task<byte[]> ExchangeAsync(byte[] packet, CancellationToken cancellationToken = default)
    {
        Assert.AreEqual(ViaProtocol.PacketSize, packet.Length, "VIA-Pakete sind immer 32 Byte lang");
        Sent.Add(packet);

        var response = (byte[])packet.Clone();
        switch (packet[0])
        {
            case ViaProtocol.GetProtocolVersion:
                response[1] = (byte)(protocol >> 8);
                response[2] = (byte)protocol;
                break;
            case ViaProtocol.CustomGetValue or ViaProtocol.CustomSetValue or ViaProtocol.CustomSave when protocol >= ViaProtocol.FirstChannelProtocol:
                if (!channels.Contains((ViaLightingChannel)packet[1]))
                {
                    response[0] = ViaProtocol.Unhandled;
                }

                break;
            case ViaProtocol.CustomGetValue or ViaProtocol.CustomSetValue or ViaProtocol.CustomSave:
                // Alte Firmware: ohne Beleuchtung unbekannt; unbekannte Werte (z. B. Kanal-Befehle)
                // werden wie bei echter QMK-Firmware stillschweigend ignoriert und nur zurückgeschickt.
                if (channels.Length == 0)
                {
                    response[0] = ViaProtocol.Unhandled;
                }
                else if (packet[0] == ViaProtocol.CustomGetValue && packet[1] == ViaProtocol.LegacyBrightness)
                {
                    response[2] = 0xFF;
                }

                break;
            default:
                response[0] = ViaProtocol.Unhandled;
                break;
        }

        return Task.FromResult(response);
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}

[TestClass]
public sealed class ViaTests
{
    [TestMethod]
    public void Packet_IsPaddedTo32Bytes()
    {
        var packet = ViaProtocol.Packet(0x07, 0x03, 0x01, 0x80);
        Assert.AreEqual(32, packet.Length);
        CollectionAssert.AreEqual(new byte[] { 0x07, 0x03, 0x01, 0x80, 0 }, packet[..5]);
        Assert.ThrowsExactly<ArgumentException>(() => ViaProtocol.Packet(new byte[33]));
    }

    [TestMethod]
    public void ParseProtocolVersion_ReadsBigEndian()
    {
        Assert.AreEqual((ushort)12, ViaProtocol.ParseProtocolVersion([0x01, 0x00, 0x0C]));
        Assert.AreEqual((ushort)0x0102, ViaProtocol.ParseProtocolVersion([0x01, 0x01, 0x02]));
        Assert.AreEqual((ushort)0, ViaProtocol.ParseProtocolVersion([0xFF, 0x00, 0x0C]), "unbekannter Befehl");
    }

    [TestMethod]
    public void IsResponseTo_IgnoresAnswersToOtherCommands()
    {
        var set = ViaProtocol.Packet(0x07, 0x03, 0x02, 0x01);
        Assert.IsTrue(ViaProtocol.IsResponseTo(set, ViaProtocol.Packet(0x07, 0x03, 0x02, 0x01)));
        Assert.IsTrue(ViaProtocol.IsResponseTo(set, ViaProtocol.Packet(0xFF, 0x03, 0x02, 0x01)), "abgelehnt");
        Assert.IsFalse(ViaProtocol.IsResponseTo(set, ViaProtocol.Packet(0xFF, 0x01, 0x01)), "fremder, abgelehnter Lesebefehl");
        Assert.IsFalse(ViaProtocol.IsResponseTo(set, ViaProtocol.Packet(0x07, 0x03, 0x01, 0x80)), "anderer Setzbefehl");

        var get = ViaProtocol.Packet(0x08, 0x03, 0x01);
        Assert.IsTrue(ViaProtocol.IsResponseTo(get, ViaProtocol.Packet(0x08, 0x03, 0x01, 0xC7)));
        Assert.IsFalse(ViaProtocol.IsResponseTo(get, ViaProtocol.Packet(0x08, 0x03, 0x02, 0x01)));

        var legacyGet = ViaProtocol.Packet(0x08, ViaProtocol.LegacyBrightness);
        Assert.IsTrue(ViaProtocol.IsResponseTo(legacyGet, ViaProtocol.Packet(0x08, ViaProtocol.LegacyBrightness, 0xFE)));

        Assert.IsTrue(ViaProtocol.IsResponseTo(ViaProtocol.Packet(0x01), ViaProtocol.Packet(0x01, 0x00, 0x0C)));
        Assert.IsFalse(ViaProtocol.IsResponseTo(ViaProtocol.Packet(0x01), ViaProtocol.Packet(0x02, 0x01)));
    }

    [TestMethod]
    public async Task Probe_PrefersRgbMatrix()
    {
        var keyboard = new FakeViaKeyboard(12, ViaLightingChannel.RgbLight, ViaLightingChannel.RgbMatrix);
        var caps = await new ViaLightingClient(keyboard).ProbeAsync();

        Assert.IsNotNull(caps);
        Assert.AreEqual((ushort)12, caps.ProtocolVersion);
        Assert.AreEqual(ViaLightingChannel.RgbMatrix, caps.Channel);
        Assert.IsTrue(caps.SupportsColor);
        StringAssert.Contains(caps.Description, "Protokoll 12");
    }

    [TestMethod]
    public async Task Probe_FallsBackToBacklight_AndNullWithoutLighting()
    {
        var backlight = await new ViaLightingClient(new FakeViaKeyboard(12, ViaLightingChannel.Backlight)).ProbeAsync();
        Assert.AreEqual(ViaLightingChannel.Backlight, backlight?.Channel);
        Assert.IsFalse(backlight!.SupportsColor);

        Assert.IsNull(await new ViaLightingClient(new FakeViaKeyboard(12)).ProbeAsync());
        Assert.IsNull(await new ViaLightingClient(new FakeViaKeyboard(0, ViaLightingChannel.RgbMatrix)).ProbeAsync(), "keine VIA-Firmware");
    }

    [TestMethod]
    public async Task Apply_SendsAllValuesOnce_ThenOnlyChanges()
    {
        var keyboard = new FakeViaKeyboard(12, ViaLightingChannel.RgbMatrix);
        var client = new ViaLightingClient(keyboard);
        await client.ProbeAsync();
        keyboard.Sent.Clear();

        var state = new ViaLightingState(Effect: 1, Speed: 128, Brightness: 200, Hue: 170, Saturation: 255);
        await client.ApplyAsync(state);

        var sets = keyboard.Sent.Where(p => p[0] == ViaProtocol.CustomSetValue).ToList();
        Assert.AreEqual(4, sets.Count);
        Assert.IsTrue(sets.All(p => p[1] == (byte)ViaLightingChannel.RgbMatrix), "Kanal RGB-Matrix");
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.ValueColor, 170, 255 }, sets[0][2..5]);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.ValueBrightness, 200 }, sets[1][2..4]);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.ValueEffectSpeed, 128 }, sets[2][2..4]);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.ValueEffect, 1 }, sets[3][2..4]);

        // Unverändert → nichts senden
        keyboard.Sent.Clear();
        await client.ApplyAsync(state);
        Assert.AreEqual(0, keyboard.Sent.Count);

        // Nur Helligkeit geändert → genau ein Befehl
        await client.ApplyAsync(state with { Brightness = 50 });
        Assert.AreEqual(1, keyboard.Sent.Count);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.ValueBrightness, 50 }, keyboard.Sent[0][2..4]);

        // force sendet alles erneut
        keyboard.Sent.Clear();
        await client.ApplyAsync(state with { Brightness = 50 }, force: true);
        Assert.AreEqual(4, keyboard.Sent.Count);
    }

    [TestMethod]
    public async Task Apply_Off_SetsEffectZero()
    {
        var keyboard = new FakeViaKeyboard(12, ViaLightingChannel.RgbMatrix);
        var client = new ViaLightingClient(keyboard);
        await client.ProbeAsync();
        await client.ApplyAsync(new ViaLightingState(1, 128, 255, 0, 255));
        keyboard.Sent.Clear();

        await client.ApplyAsync(ViaStateMapper.FromProfile(new RgbProfile(), enabled: false, ViaEffectCatalog.Keychron));

        Assert.AreEqual(1, keyboard.Sent.Count);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, 3, ViaProtocol.ValueEffect, 0 }, keyboard.Sent[0][..4]);
    }

    [TestMethod]
    public async Task Apply_Backlight_OnlySendsBrightness()
    {
        var keyboard = new FakeViaKeyboard(12, ViaLightingChannel.Backlight);
        var client = new ViaLightingClient(keyboard);
        await client.ProbeAsync();
        keyboard.Sent.Clear();

        await client.ApplyAsync(new ViaLightingState(1, 128, 180, 10, 20));
        await client.ApplyAsync(new ViaLightingState(0, 0, 0, 0, 0));

        Assert.AreEqual(2, keyboard.Sent.Count);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, 1, ViaProtocol.ValueBrightness, 180 }, keyboard.Sent[0][..4]);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, 1, ViaProtocol.ValueBrightness, 0 }, keyboard.Sent[1][..4]);
    }

    [TestMethod]
    public async Task LegacyProtocol_UsesOldValueIds()
    {
        var keyboard = new FakeViaKeyboard(9, ViaLightingChannel.RgbLight);
        var client = new ViaLightingClient(keyboard);
        var caps = await client.ProbeAsync();
        Assert.IsFalse(caps!.UsesChannels);
        keyboard.Sent.Clear();

        await client.ApplyAsync(new ViaLightingState(1, 128, 200, 5, 6));

        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, ViaProtocol.LegacyEffect, 1 }, keyboard.Sent[0][..3], "erst einschalten");
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, ViaProtocol.LegacyColor, 5, 6 }, keyboard.Sent[1][..4]);
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, ViaProtocol.LegacyEffect, 1 }, keyboard.Sent[4][..3]);

        keyboard.Sent.Clear();
        await client.SaveAsync();
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSave, 0 }, keyboard.Sent[0][..2]);
    }

    [TestMethod]
    public async Task Protocol10_UsesLegacyValueIds_LikeKeychronV3()
    {
        // Echte Keychron V3 meldet Protokoll 10 und ignoriert Kanal-Befehle, ohne 0xFF zu senden.
        var keyboard = new FakeViaKeyboard(10, ViaLightingChannel.RgbMatrix);
        var client = new ViaLightingClient(keyboard);
        var caps = await client.ProbeAsync();

        Assert.IsNotNull(caps);
        Assert.IsFalse(caps.UsesChannels);
        keyboard.Sent.Clear();

        await client.ApplyAsync(new ViaLightingState(1, 128, 200, 5, 6));
        Assert.IsTrue(keyboard.Sent.All(p => p[1] is >= ViaProtocol.LegacyBrightness and <= ViaProtocol.LegacyColor), "nur alte Wert-IDs");
        var speed = keyboard.Sent.Single(p => p[1] == ViaProtocol.LegacyEffectSpeed);
        Assert.AreEqual((byte)1, speed[2], "Geschwindigkeit normal → Stufe 1 (alte Firmware kennt nur 0–3)");

        keyboard.Sent.Clear();
        await client.ApplyAsync(new ViaLightingState(0, 0, 0, 0, 0));
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSetValue, ViaProtocol.LegacyEffect, 0 }, keyboard.Sent[0][..3]);
        Assert.AreEqual(1, keyboard.Sent.Count, "aus = nur Effekt 0");

        // Wieder an: erst einschalten (Effekt), dann Farbe/Helligkeit/Tempo, dann Effekt erneut setzen
        keyboard.Sent.Clear();
        await client.ApplyAsync(new ViaLightingState(4, 128, 200, 5, 6));
        CollectionAssert.AreEqual(
            new byte[] { ViaProtocol.LegacyEffect, ViaProtocol.LegacyColor, ViaProtocol.LegacyBrightness, ViaProtocol.LegacyEffectSpeed, ViaProtocol.LegacyEffect },
            keyboard.Sent.Select(p => p[1]).ToArray());
        Assert.AreEqual((byte)4, keyboard.Sent[^1][2]);
    }

    [TestMethod]
    public async Task Save_UsesChannel_AndApplyBeforeProbeThrows()
    {
        var keyboard = new FakeViaKeyboard(12, ViaLightingChannel.RgbMatrix);
        var client = new ViaLightingClient(keyboard);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.ApplyAsync(default));

        await client.ProbeAsync();
        keyboard.Sent.Clear();
        await client.SaveAsync();
        CollectionAssert.AreEqual(new byte[] { ViaProtocol.CustomSave, 3 }, keyboard.Sent[0][..2]);
    }

    [TestMethod]
    public void Mapper_StaticColorBecomesHueSaturationAndBrightness()
    {
        var profile = new RgbProfile { Effect = EffectType.Static, PrimaryColor = new RgbColor(0, 0, 128), Brightness = 100 };
        var state = ViaStateMapper.FromProfile(profile, enabled: true, ViaEffectCatalog.Keychron);

        Assert.AreEqual((byte)1, state.Effect);
        Assert.AreEqual((byte)170, state.Hue, "Blau = 240° → 170 von 255");
        Assert.AreEqual((byte)255, state.Saturation);
        Assert.AreEqual((byte)128, state.Brightness, "dunkles Blau = halbe Helligkeit");
    }

    [TestMethod]
    public void Mapper_BrightnessAndEffects()
    {
        var red = new RgbProfile { PrimaryColor = new RgbColor(255, 0, 0), Brightness = 50 };
        Assert.AreEqual((byte)128, ViaStateMapper.FromProfile(red, true, ViaEffectCatalog.Keychron).Brightness);
        Assert.AreEqual((byte)0, ViaStateMapper.FromProfile(red, true, ViaEffectCatalog.Keychron).Hue);

        Assert.AreEqual((byte)2, ViaStateMapper.FromProfile(new RgbProfile { Effect = EffectType.Breathing }, true, ViaEffectCatalog.Keychron).Effect);
        Assert.AreEqual((byte)4, ViaStateMapper.FromProfile(new RgbProfile { Effect = EffectType.SpectrumCycle }, true, ViaEffectCatalog.Keychron).Effect);
        Assert.AreEqual((byte)5, ViaStateMapper.FromProfile(new RgbProfile { Effect = EffectType.RainbowWave }, true, ViaEffectCatalog.Keychron).Effect);
        Assert.AreEqual((byte)1, ViaStateMapper.FromProfile(new RgbProfile { Effect = EffectType.Gradient }, true, ViaEffectCatalog.Keychron).Effect);

        // Farbzyklus: Helligkeit unabhängig vom Hellwert der Farbe
        var cycle = new RgbProfile { Effect = EffectType.SpectrumCycle, PrimaryColor = RgbColor.Black, Brightness = 100 };
        Assert.AreEqual((byte)255, ViaStateMapper.FromProfile(cycle, true, ViaEffectCatalog.Keychron).Brightness);
    }

    [TestMethod]
    public void Mapper_ExplicitViaEffectAndZones()
    {
        var profile = new RgbProfile { Effect = EffectType.Static, ViaEffect = "splash" };
        Assert.AreEqual((byte)21, ViaStateMapper.FromProfile(profile, true, ViaEffectCatalog.Keychron).Effect);

        var zones = new RgbProfile { Effect = EffectType.Zones, ZoneColors = [new RgbColor(0, 255, 0), new RgbColor(255, 0, 0)] };
        Assert.AreEqual((byte)85, ViaStateMapper.FromProfile(zones, true, ViaEffectCatalog.Keychron).Hue, "erste Zone (Grün, 120°)");

        Assert.IsTrue(ViaStateMapper.FromProfile(profile, enabled: false, ViaEffectCatalog.Keychron).IsOff);
    }

    [TestMethod]
    [DataRow(0.1, (byte)0)]
    [DataRow(1.0, (byte)1)]
    [DataRow(2.0, (byte)2)]
    [DataRow(5.0, (byte)3)]
    public void LegacySpeed_UsesFourSteps(double speed, byte expected)
    {
        Assert.AreEqual(expected, ViaProtocol.ToLegacySpeed(ViaStateMapper.MapSpeed(speed)));
    }

    [TestMethod]
    [DataRow(0.1, (byte)0)]
    [DataRow(1.0, (byte)128)]
    [DataRow(5.0, (byte)255)]
    [DataRow(3.0, (byte)192)]
    public void Mapper_Speed(double speed, byte expected)
    {
        Assert.AreEqual(expected, ViaStateMapper.MapSpeed(speed));
    }

    [TestMethod]
    public void ViaEffect_IsPersistedAndValidated()
    {
        var profile = new RgbProfile { ViaEffect = "cycle_spiral" };
        Assert.AreEqual("cycle_spiral", profile.Clone().ViaEffect);

        profile.ViaEffect = "gibt_es_nicht";
        profile.Normalize();
        Assert.IsNull(profile.ViaEffect);
    }

    [TestMethod]
    public void QmkCatalog_MatchesDuckyProjectD()
    {
        // Ducky ProjectD 75 meldet 30 Effekte (QMK ohne Tastendruck-Effekte).
        var qmk = ViaEffectCatalog.Qmk;
        Assert.AreEqual(30, qmk.Keys.Count);
        Assert.AreEqual(1, qmk.NumberOf(ViaEffects.SolidColor));
        Assert.AreEqual(5, qmk.NumberOf(ViaEffects.Breathing));
        Assert.AreEqual(12, qmk.NumberOf(ViaEffects.CycleAll));
        Assert.AreEqual(13, qmk.NumberOf(ViaEffects.CycleLeftRight));
        Assert.AreEqual("pixel_fractal", qmk.KeyOf(30));
        Assert.IsNull(qmk.NumberOf("splash"));

        Assert.AreSame(ViaEffectCatalog.Keychron, ViaEffectCatalog.ForVendor(0x3434));
        Assert.AreSame(ViaEffectCatalog.Qmk, ViaEffectCatalog.ForVendor(0x3233));
        // Montech MKey PRO 75 (MK75DB, 362D:1701): 22 Effekte wie Keychron
        Assert.AreSame(ViaEffectCatalog.Keychron, ViaEffectCatalog.ForVendor(0x362D));
        Assert.HasCount(22, ViaEffectCatalog.Keychron.Keys);
        Assert.AreEqual((ushort)0x3233, ViaEffectCatalog.VendorIdFromDevicePath(@"\\?\HID#VID_3233&PID_0011&MI_01#8&30c5da4"));
        Assert.IsNull(ViaEffectCatalog.VendorIdFromDevicePath("kein Pfad"));
    }

    [TestMethod]
    public void Mapper_UsesCatalogOfKeyboard()
    {
        var breathing = new RgbProfile { Effect = EffectType.Breathing };
        Assert.AreEqual((byte)2, ViaStateMapper.FromProfile(breathing, true, ViaEffectCatalog.Keychron).Effect);
        Assert.AreEqual((byte)5, ViaStateMapper.FromProfile(breathing, true, ViaEffectCatalog.Qmk).Effect);

        var wave = new RgbProfile { Effect = EffectType.RainbowWave };
        Assert.AreEqual((byte)13, ViaStateMapper.FromProfile(wave, true, ViaEffectCatalog.Qmk).Effect);

        // Gewählter Effekt, den die Tastatur nicht kennt → automatischer Effekt
        var splash = new RgbProfile { Effect = EffectType.Breathing, ViaEffect = "splash" };
        Assert.AreEqual((byte)21, ViaStateMapper.FromProfile(splash, true, ViaEffectCatalog.Keychron).Effect);
        Assert.AreEqual((byte)5, ViaStateMapper.FromProfile(splash, true, ViaEffectCatalog.Qmk).Effect);
    }

    [TestMethod]
    public void OldProfileFiles_ConvertKeychronNumbers()
    {
        var json = """{ "Name": "Alt", "ViaEffect": 21 }""";
        var profile = System.Text.Json.JsonSerializer.Deserialize<RgbProfile>(json)!;
        Assert.AreEqual("splash", profile.ViaEffect);

        var roundTrip = System.Text.Json.JsonSerializer.Deserialize<RgbProfile>(System.Text.Json.JsonSerializer.Serialize(profile))!;
        Assert.AreEqual("splash", roundTrip.ViaEffect);

        Assert.IsNull(System.Text.Json.JsonSerializer.Deserialize<RgbProfile>("""{ "ViaEffect": 0 }""")!.ViaEffect, "0 = aus → automatisch");
        Assert.IsNull(System.Text.Json.JsonSerializer.Deserialize<RgbProfile>("""{ "ViaEffect": null }""")!.ViaEffect);
    }

    [TestMethod]
    public void Limitation_NamesWhatViaCannotShow()
    {
        Assert.IsNull(ViaStateMapper.Limitation(new RgbProfile { Effect = EffectType.Breathing }));

        var zones = new RgbProfile { Effect = EffectType.Zones, ZoneColors = [new RgbColor(0, 200, 120), RgbColor.White] };
        StringAssert.Contains(ViaStateMapper.Limitation(zones), "Zonen");

        var wasd = new RgbProfile { KeyColors = { ["W"] = new RgbColor(255, 0, 0) } };
        StringAssert.Contains(ViaStateMapper.Limitation(wasd), "Einzeltastenfarben");

        // Expliziter VIA-Effekt: Zonen spielen dann keine Rolle
        Assert.IsNull(ViaStateMapper.Limitation(new RgbProfile { Effect = EffectType.Zones, ZoneColors = zones.ZoneColors, ViaEffect = "cycle_all" }));
    }

    [TestMethod]
    public void DefaultProfiles_WorkOnAllViaKeyboards()
    {
        var profiles = Lumikey.Core.Services.DefaultProfiles.Create();
        Assert.AreEqual(profiles.Count, profiles.Select(p => p.Name).Distinct().Count(), "Namen eindeutig");
        foreach (var profile in profiles)
        {
            Assert.IsTrue(Lumikey.Core.Services.DefaultProfiles.WorksOnAllViaKeyboards(profile), profile.Name);
        }

        Assert.IsFalse(Lumikey.Core.Services.DefaultProfiles.WorksOnAllViaKeyboards(
            new RgbProfile { Effect = EffectType.Zones, ZoneColors = [RgbColor.White, RgbColor.Black] }));
        Assert.IsFalse(Lumikey.Core.Services.DefaultProfiles.WorksOnAllViaKeyboards(new RgbProfile { ViaEffect = "splash" }), "nur Keychron");
        Assert.IsFalse(Lumikey.Core.Services.DefaultProfiles.WorksOnAllViaKeyboards(new RgbProfile { ViaEffect = "jellybean_raindrops" }), "nicht auf alter Keychron-Firmware");
    }

    [TestMethod]
    public void DefaultProfiles_ReplaceKeepsIdsByPosition()
    {
        var old = Enumerable.Range(0, 6).Select(_ => new RgbProfile()).ToList();
        var replaced = Lumikey.Core.Services.DefaultProfiles.ReplaceKeepingIds(old);
        CollectionAssert.AreEqual(old.Select(p => p.Id).ToList(), replaced.Take(6).Select(p => p.Id).ToList());
        Assert.AreEqual(10, replaced.Count);
        Assert.AreEqual(10, replaced.Select(p => p.Id).Distinct().Count());
    }
}
