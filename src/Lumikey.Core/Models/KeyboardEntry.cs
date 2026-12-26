using System.Text.Json.Serialization;

namespace Lumikey.Core.Models;

/// <summary>Eine bekannte Tastatur mit den Einstellungen des Benutzers.</summary>
public sealed class KeyboardEntry
{
    /// <summary>Stabiler Schlüssel (Windows-Container-ID oder Geräte-ID).</summary>
    public string Key { get; set; } = "";

    /// <summary>Gerätename, wie Windows ihn meldet.</summary>
    public string DeviceName { get; set; } = "";

    /// <summary>Eigener Anzeigename aus älteren Versionen (seit v1.1.3 nicht mehr in der Oberfläche änderbar).</summary>
    public string? Nickname { get; set; }

    /// <summary>Beleuchtung über das VIA-Protokoll steuerbar. Einträge ohne VIA (aus älteren Versionen) entfallen beim Laden.</summary>
    public bool SupportsVia { get; set; }

    /// <summary>Zuletzt gemeldete VIA-Protokollversion; bestimmt mit der Herstellerkennung die Effektliste.</summary>
    public int? ViaProtocolVersion { get; set; }

    /// <summary>USB-Herstellerkennung (VID), falls bekannt.</summary>
    public int? VendorId { get; set; }

    /// <summary>USB-Produktkennung (PID), falls bekannt.</summary>
    public int? ProductId { get; set; }

    /// <summary>
    /// Fest zugeordnete Tastenkürzel-Anleitung (Id). null = automatisch nach USB-Kennung.
    /// </summary>
    public string? GuideId { get; set; }

    /// <summary>Nur zum Einlesen alter Dateien (v1.0.5): eigener Anleitungstext. Wird beim Laden umgezogen.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LightingGuide { get; set; }

    /// <summary>Zugewiesenes Profil; null = Standardprofil.</summary>
    public Guid? ProfileId { get; set; }

    /// <summary>Beleuchtung ein- oder ausgeschaltet.</summary>
    public bool LightingEnabled { get; set; } = true;

    public DateTimeOffset LastSeen { get; set; } = DateTimeOffset.Now;

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(Nickname) ? DeviceName : Nickname!;
}

/// <summary>Allgemeine Einstellungen.</summary>
public sealed class AppSettings
{
    public Guid? DefaultProfileId { get; set; }

    /// <summary>Schließen (X) blendet das Fenster nur aus; Lumikey läuft im Infobereich der Taskleiste weiter.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>Beim Start direkt im Infobereich bleiben, ohne Fenster.</summary>
    public bool StartInTray { get; set; }

    /// <summary>Der Hinweis „Lumikey läuft im Infobereich weiter“ wurde schon einmal gezeigt.</summary>
    public bool TrayHintShown { get; set; }
}
