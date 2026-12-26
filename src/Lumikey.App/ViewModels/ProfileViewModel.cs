using System.Collections.ObjectModel;
using System.Windows.Input;
using Lumikey.App.Infrastructure;
using Lumikey.Core.Lighting;
using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.App.ViewModels;

public sealed record EffectOption(EffectType Type, string Name, string Description);

/// <summary>Auswahl des VIA-Effekts; Value = null bedeutet automatisch, sonst der QMK-Schlüssel.</summary>
public sealed record ViaEffectOption(string? Value, string Name);

/// <summary>Bearbeitet ein RGB-Profil. Jede Änderung wird sofort ins Modell geschrieben und gemeldet.</summary>
public sealed class ProfileViewModel : ObservableObject
{
    public static IReadOnlyList<EffectOption> EffectOptions { get; } =
    [
        new(EffectType.Static, "Statisch", "Eine feste Farbe für die ganze Tastatur."),
        new(EffectType.Breathing, "Atmen", "Pulsiert weich zwischen Primär- und Sekundärfarbe."),
        new(EffectType.SpectrumCycle, "Farbzyklus", "Die ganze Tastatur wechselt nacheinander durch alle Farben."),
        new(EffectType.RainbowWave, "Regenbogenwelle", "Ein Regenbogen läuft von links nach rechts."),
        new(EffectType.Gradient, "Farbverlauf", "Fester Verlauf von der Primär- (links) zur Sekundärfarbe (rechts)."),
        new(EffectType.Zones, "Zonen", "Die Tastatur wird in Zonen mit eigenen Farben geteilt."),
    ];

    public static IReadOnlyList<ViaEffectOption> ViaEffectOptions { get; } =
    [
        new(null, "Automatisch (passend zum Effekt oben)"),
        .. ViaEffects.All.Select(e => new ViaEffectOption(e.Key, e.Name + AvailabilityNote(e.Key))),
    ];

    /// <summary>Welche Tastaturen den Effekt kennen (Keychron-Firmware, auch Montech MKey PRO, bzw. QMK-Standard wie Ducky ProjectD).</summary>
    private static string AvailabilityNote(string key) =>
        (ViaEffectCatalog.Keychron.NumberOf(key) is not null, ViaEffectCatalog.Qmk.NumberOf(key) is not null) switch
        {
            (true, true) => "",
            (true, false) => " (nur Keychron, Montech)",
            (false, true) => " (nicht Keychron, Montech)",
            _ => " (nur manche QMK-Tastaturen)",
        };

    private readonly Action<ProfileViewModel> _changed;
    private int _revision;
    private bool _isDefault;
    private string? _selectedKeyName;
    private RgbColor _keyColorToAssign = new(255, 0, 0);

    public ProfileViewModel(RgbProfile model, Action<ProfileViewModel> changed)
    {
        Model = model;
        _changed = changed;

        foreach (var color in model.ZoneColors)
        {
            Zones.Add(CreateZone(color));
            Zones[^1].Number = Zones.Count;
        }

        foreach (var (key, color) in model.KeyColors.OrderBy(k => k.Key))
        {
            KeyColors.Add(CreateKeyColor(key, color));
        }

        AddZoneCommand = new RelayCommand(AddZone, () => Zones.Count < RgbProfile.MaxZones);
        RemoveZoneCommand = new RelayCommand(p => RemoveZone(p as ZoneViewModel), _ => Zones.Count > 1);
        AssignKeyColorCommand = new RelayCommand(AssignKeyColor, () => SelectedKeyName is not null);
        RemoveKeyColorCommand = new RelayCommand(p => RemoveKeyColor(p as KeyColorViewModel));
        ClearKeyColorsCommand = new RelayCommand(ClearKeyColors, () => KeyColors.Count > 0);
        SwapColorsCommand = new RelayCommand(() => (PrimaryColor, SecondaryColor) = (SecondaryColor, PrimaryColor));
    }

    public RgbProfile Model { get; }
    public Guid Id => Model.Id;

    public string Name => Model.Name;

    /// <summary>Nach Umbenennen aufrufen.</summary>
    public void NotifyNameChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ListLabel));
    }

    public bool IsDefault
    {
        get => _isDefault;
        set
        {
            if (Set(ref _isDefault, value))
            {
                OnPropertyChanged(nameof(ListLabel));
            }
        }
    }

    public string ListLabel => IsDefault ? $"★ {Name}" : Name;

    public string EffectName => EffectOptions.First(o => o.Type == Model.Effect).Name;

    public EffectOption SelectedEffect
    {
        get => EffectOptions.First(o => o.Type == Model.Effect);
        set
        {
            if (value is null || value.Type == Model.Effect)
            {
                return;
            }

            Model.Effect = value.Type;
            if (value.Type == EffectType.Zones && Zones.Count == 0)
            {
                AddZone();
                AddZone();
            }

            Changed(nameof(SelectedEffect), nameof(EffectName), nameof(ShowPrimary), nameof(ShowSecondary),
                nameof(ShowSpeed), nameof(ShowZones), nameof(PrimaryLabel), nameof(SecondaryLabel), nameof(ViaHint));
        }
    }

    public ViaEffectOption SelectedViaEffect
    {
        get => ViaEffectOptions.FirstOrDefault(o => o.Value == Model.ViaEffect) ?? ViaEffectOptions[0];
        set
        {
            if (value is null || value.Value == Model.ViaEffect)
            {
                return;
            }

            Model.ViaEffect = value.Value;
            Changed(nameof(SelectedViaEffect), nameof(ShowPrimary), nameof(ViaHint));
        }
    }

    public string ViaHint => Model.ViaEffect is null
        ? $"Wird auf VIA-Tastaturen als „{ViaEffects.NameOf(ViaStateMapper.AutomaticEffect(Model.Effect))}“ dargestellt. " +
          "VIA-Tastaturen berechnen Effekte selbst: Einzeltastenfarben, Farbverlauf und Zonen gibt es dort nicht (es wird die erste Farbe verwendet)."
        : "Die Tastatur verwendet diesen Firmware-Effekt mit der Farbe, Helligkeit und Geschwindigkeit dieses Profils. " +
          "Kennt eine Tastatur ihn nicht, wird der automatische Effekt verwendet. Die Vorschau oben zeigt weiterhin den Lumikey-Effekt.";

    /// <summary>Warnung, wenn VIA-Tastaturen das Profil nur einfarbig darstellen können.</summary>
    public string? ViaWarning => ViaStateMapper.Limitation(Model) is { } lost
        ? $"Auf VIA-Tastaturen (z. B. Ducky ProjectD, Keychron) nicht darstellbar: {lost}. " +
          "VIA kann nur eine Farbe pro Effekt übertragen; Farben für einzelne Tasten oder Bereiche gibt es dort nur mit Windows-Dynamic-Lighting-Tastaturen."
        : null;

    public bool HasViaWarning => ViaWarning is not null;

    public bool ShowPrimary => Model.Effect is EffectType.Static or EffectType.Breathing or EffectType.Gradient || Model.ViaEffect is not null;
    public bool ShowSecondary => Model.Effect is EffectType.Breathing or EffectType.Gradient;
    public bool ShowSpeed => EffectEngine.IsAnimated(Model);
    public bool ShowZones => Model.Effect == EffectType.Zones;

    public string PrimaryLabel => Model.Effect == EffectType.Gradient ? "Farbe links" : "Farbe";
    public string SecondaryLabel => Model.Effect == EffectType.Gradient ? "Farbe rechts" : "Zweite Farbe (Tiefpunkt)";

    public RgbColor PrimaryColor
    {
        get => Model.PrimaryColor;
        set
        {
            if (Model.PrimaryColor != value)
            {
                Model.PrimaryColor = value;
                Changed();
            }
        }
    }

    public RgbColor SecondaryColor
    {
        get => Model.SecondaryColor;
        set
        {
            if (Model.SecondaryColor != value)
            {
                Model.SecondaryColor = value;
                Changed();
            }
        }
    }

    public double Speed
    {
        get => Model.Speed;
        set
        {
            value = Math.Round(Math.Clamp(value, RgbProfile.MinSpeed, RgbProfile.MaxSpeed), 1);
            if (Math.Abs(Model.Speed - value) > double.Epsilon)
            {
                Model.Speed = value;
                Changed();
            }
        }
    }

    public int Brightness
    {
        get => Model.Brightness;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (Model.Brightness != value)
            {
                Model.Brightness = value;
                Changed();
            }
        }
    }

    // ---------- Zonen ----------

    public ObservableCollection<ZoneViewModel> Zones { get; } = [];
    public ICommand AddZoneCommand { get; }
    public ICommand RemoveZoneCommand { get; }
    public ICommand SwapColorsCommand { get; }

    private static readonly RgbColor[] ZonePalette =
    [
        new(0, 200, 120), new(255, 255, 255), new(255, 40, 80), new(0, 140, 255),
        new(255, 200, 0), new(170, 0, 255), new(0, 255, 255), new(255, 100, 0),
    ];

    private ZoneViewModel CreateZone(RgbColor color) => new(color, _ => SyncZones());

    private void AddZone()
    {
        if (Zones.Count >= RgbProfile.MaxZones)
        {
            return;
        }

        Zones.Add(CreateZone(ZonePalette[Zones.Count % ZonePalette.Length]));
        SyncZones();
    }

    private void RemoveZone(ZoneViewModel? zone)
    {
        if (zone is not null && Zones.Count > 1 && Zones.Remove(zone))
        {
            SyncZones();
        }
    }

    private void SyncZones()
    {
        for (var i = 0; i < Zones.Count; i++)
        {
            Zones[i].Number = i + 1;
        }

        Model.ZoneColors = Zones.Select(z => z.Color).ToList();
        Changed(nameof(Zones));
    }

    // ---------- Einzeltasten ----------

    public ObservableCollection<KeyColorViewModel> KeyColors { get; } = [];
    public ICommand AssignKeyColorCommand { get; }
    public ICommand RemoveKeyColorCommand { get; }
    public ICommand ClearKeyColorsCommand { get; }

    /// <summary>In der Vorschau angeklickte Taste.</summary>
    public string? SelectedKeyName
    {
        get => _selectedKeyName;
        set
        {
            if (Set(ref _selectedKeyName, value))
            {
                OnPropertyChanged(nameof(SelectedKeyLabel));
                if (value is not null && Model.KeyColors.TryGetValue(value, out var existing))
                {
                    KeyColorToAssign = existing;
                }
            }
        }
    }

    public string SelectedKeyLabel => SelectedKeyName is null
        ? "Klicke in der Vorschau auf eine Taste."
        : $"Ausgewählte Taste: {KeyboardLayout.GermanTkl.LabelFor(SelectedKeyName)}";

    public RgbColor KeyColorToAssign
    {
        get => _keyColorToAssign;
        set => Set(ref _keyColorToAssign, value);
    }

    private KeyColorViewModel CreateKeyColor(string key, RgbColor color) =>
        new(key, KeyboardLayout.GermanTkl.LabelFor(key), color, kc =>
        {
            Model.KeyColors[kc.KeyName] = kc.Color;
            Changed(nameof(KeyColors));
        });

    private void AssignKeyColor()
    {
        if (SelectedKeyName is not { } key)
        {
            return;
        }

        Model.KeyColors[key] = KeyColorToAssign;
        var existing = KeyColors.FirstOrDefault(k => string.Equals(k.KeyName, key, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.SetColorSilently(KeyColorToAssign);
        }
        else
        {
            KeyColors.Add(CreateKeyColor(key, KeyColorToAssign));
        }

        Changed(nameof(KeyColors));
    }

    private void RemoveKeyColor(KeyColorViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        Model.KeyColors.Remove(item.KeyName);
        KeyColors.Remove(item);
        Changed(nameof(KeyColors));
    }

    private void ClearKeyColors()
    {
        Model.KeyColors.Clear();
        KeyColors.Clear();
        Changed(nameof(KeyColors));
    }

    /// <summary>Zählt jede Änderung am Modell, damit die Vorschau nur dann neu zeichnet.</summary>
    public int Revision => _revision;

    private void Changed([System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        OnPropertyChanged(name);
        Bump();
    }

    private void Changed(params string[] names)
    {
        foreach (var name in names)
        {
            OnPropertyChanged(name);
        }

        Bump();
    }

    private void Bump()
    {
        _revision++;
        OnPropertyChanged(nameof(Revision));
        OnPropertyChanged(nameof(ViaWarning));
        OnPropertyChanged(nameof(HasViaWarning));
        _changed(this);
    }
}

public sealed class ZoneViewModel(RgbColor color, Action<ZoneViewModel> changed) : ObservableObject
{
    private RgbColor _color = color;
    private int _number;

    public int Number
    {
        get => _number;
        set
        {
            if (Set(ref _number, value))
            {
                OnPropertyChanged(nameof(Title));
            }
        }
    }

    public string Title => $"Zone {Number}";

    public RgbColor Color
    {
        get => _color;
        set
        {
            if (Set(ref _color, value))
            {
                changed(this);
            }
        }
    }
}

public sealed class KeyColorViewModel(string keyName, string label, RgbColor color, Action<KeyColorViewModel> changed) : ObservableObject
{
    private RgbColor _color = color;

    public string KeyName { get; } = keyName;
    public string Label { get; } = label;

    public RgbColor Color
    {
        get => _color;
        set
        {
            if (Set(ref _color, value))
            {
                changed(this);
            }
        }
    }

    internal void SetColorSilently(RgbColor value) => Set(ref _color, value, nameof(Color));
}
