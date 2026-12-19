using Lumikey.App.Hardware;
using Lumikey.App.Infrastructure;
using Lumikey.Core.Models;
using Lumikey.Core.Services;
using Lumikey.Core.Via;

namespace Lumikey.App.ViewModels;

/// <summary>Auswahl im Profil-Feld einer Tastatur. Id = Guid.Empty steht für "Standardprofil".</summary>
public sealed class ProfileChoice(Guid id, string name) : ObservableObject
{
    private string _name = name;

    public Guid Id { get; } = id;

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }
}

public sealed class KeyboardViewModel : ObservableObject
{
    private readonly Action<KeyboardViewModel> _changed;
    private DetectedKeyboard? _device;
    private bool _controlAvailable;
    private ViaCapabilities? _via;

    public KeyboardViewModel(KeyboardEntry entry, Action<KeyboardViewModel> changed)
    {
        Entry = entry;
        _changed = changed;
    }

    public KeyboardEntry Entry { get; }
    public string Key => Entry.Key;

    /// <summary>Gerät, falls gerade angeschlossen.</summary>
    public DetectedKeyboard? Device
    {
        get => _device;
        set
        {
            if (Set(ref _device, value))
            {
                OnPropertyChanged(nameof(IsConnected));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(LampCountText));
                OnPropertyChanged(nameof(HardwareId));
                OnPropertyChanged(nameof(CanControlLighting));
                OnPropertyChanged(nameof(IsLampArray));
                OnPropertyChanged(nameof(IsVia));
                OnPropertyChanged(nameof(ControlText));
            }
        }
    }

    /// <summary>VIA-Fähigkeiten, sobald die Tastatur erfolgreich über VIA geprüft wurde.</summary>
    public ViaCapabilities? Via
    {
        get => _via;
        set
        {
            if (Set(ref _via, value))
            {
                OnPropertyChanged(nameof(IsVia));
                OnPropertyChanged(nameof(CanControlLighting));
                OnPropertyChanged(nameof(SupportsRgb));
                OnPropertyChanged(nameof(ControlText));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public bool IsConnected => Device is not null;

    /// <summary>Hat eine (über Windows oder VIA) steuerbare Beleuchtung – auch wenn gerade nicht verbunden.</summary>
    public bool SupportsRgb => Entry.HasControllableLighting;

    public bool IsLampArray => Device?.SupportsRgb == true;
    public bool IsVia => Via is not null && IsConnected;
    public bool CanControlLighting => IsLampArray || IsVia;

    public string ControlText => (IsLampArray, IsVia) switch
    {
        (true, true) => $"Windows Dynamische Beleuchtung + {Via!.Description}",
        (true, false) => "Windows Dynamische Beleuchtung",
        (false, true) => Via!.Description,
        _ => "–",
    };

    public string DisplayName => Entry.DisplayName;
    public string DeviceName => Entry.DeviceName;

    public string? Nickname
    {
        get => Entry.Nickname;
        set
        {
            var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (Entry.Nickname != trimmed)
            {
                Entry.Nickname = trimmed;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayName));
                _changed(this);
            }
        }
    }

    public bool LightingEnabled
    {
        get => Entry.LightingEnabled;
        set
        {
            if (Entry.LightingEnabled != value)
            {
                Entry.LightingEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
                _changed(this);
            }
        }
    }

    /// <summary>Ob Windows dieser App die Steuerung der LEDs gerade erlaubt.</summary>
    public bool ControlAvailable
    {
        get => _controlAvailable;
        set
        {
            if (Set(ref _controlAvailable, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public Guid? ProfileId
    {
        get => Entry.ProfileId;
        set
        {
            if (Entry.ProfileId != value)
            {
                Entry.ProfileId = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProfileChoiceId));
                _changed(this);
            }
        }
    }

    /// <summary>Für die Profilauswahl: Guid.Empty = Standardprofil.</summary>
    public Guid ProfileChoiceId
    {
        get => Entry.ProfileId ?? Guid.Empty;
        set => ProfileId = value == Guid.Empty ? null : value;
    }

    public string StatusText => (IsConnected, CanControlLighting) switch
    {
        (false, _) => $"Nicht verbunden (zuletzt gesehen {Entry.LastSeen:dd.MM.yyyy HH:mm})",
        (true, false) => "Verbunden · keine steuerbare RGB-Beleuchtung",
        (true, true) when !ControlAvailable => "Verbunden · Windows gibt die Lichtsteuerung gerade nicht frei",
        (true, true) when !LightingEnabled => "Verbunden · Beleuchtung aus",
        _ => "Verbunden · Beleuchtung an",
    };

    public string LampCountText => Device?.SupportsRgb == true ? $"{Device.LampCount} LEDs" : IsVia ? "LEDs: von der Firmware gesteuert" : "–";
    public string HardwareId => Device?.HardwareId ?? "–";

    /// <summary>Mitgelieferte Tastenkürzel-Anleitung für dieses Modell, falls vorhanden.</summary>
    public BuiltInGuide? BuiltInGuide => LightingGuides.Find(Entry.VendorId, Entry.ProductId);

    /// <summary>Angezeigter Anleitungstext: eigener Text, sonst die mitgelieferte Anleitung.</summary>
    public string GuideText => Entry.LightingGuide ?? BuiltInGuide?.Text ?? "";

    public IReadOnlyList<GuideLine> GuideLines => LightingGuides.Parse(GuideText);
    public bool HasGuide => GuideLines.Count > 0;
    public bool HasBuiltInGuide => BuiltInGuide is not null;
    public bool IsGuideCustom => Entry.LightingGuide is not null;

    public string GuideSourceText => (IsGuideCustom, BuiltInGuide) switch
    {
        (true, _) => "Eigene Anleitung",
        (false, { } b) => $"Mitgeliefert für {b.Model} · Quelle: {b.Source}",
        _ => "Für dieses Modell ist keine Anleitung hinterlegt. Trage die Tastenkürzel aus dem Handbuch der Tastatur selbst ein.",
    };

    /// <summary>Kurzer Hinweis in der Tastatur-Übersicht.</summary>
    public string GuideButtonText => HasGuide ? "⌨ Tastenkürzel für die Beleuchtung" : "⌨ Tastenkürzel-Anleitung anlegen";

    /// <summary>Speichert einen eigenen Anleitungstext. Leer oder gleich der mitgelieferten Anleitung = mitgelieferte verwenden.</summary>
    public void SaveGuide(string? text)
    {
        var normalized = (text ?? "").Replace("\r\n", "\n").Trim();
        string? value = normalized.Length == 0 || normalized == BuiltInGuide?.Text.Trim() ? null : normalized;
        if (Entry.LightingGuide != value)
        {
            Entry.LightingGuide = value;
            NotifyGuide();
            _changed(this);
        }
    }

    private void NotifyGuide()
    {
        OnPropertyChanged(nameof(BuiltInGuide));
        OnPropertyChanged(nameof(GuideText));
        OnPropertyChanged(nameof(GuideLines));
        OnPropertyChanged(nameof(HasGuide));
        OnPropertyChanged(nameof(HasBuiltInGuide));
        OnPropertyChanged(nameof(IsGuideCustom));
        OnPropertyChanged(nameof(GuideSourceText));
        OnPropertyChanged(nameof(GuideButtonText));
    }

    public void RefreshEntry()
    {
        NotifyGuide();
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(DeviceName));
        OnPropertyChanged(nameof(SupportsRgb));
        OnPropertyChanged(nameof(StatusText));
    }
}
