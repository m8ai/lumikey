using Lumikey.App.Infrastructure;
using Lumikey.Core.Models;
using Lumikey.Core.Via;

namespace Lumikey.App.ViewModels;

/// <summary>Eintrag der Effektauswahl.</summary>
public sealed record EffectOption(string Key, string Name);

/// <summary>Bearbeitet ein RGB-Profil. Jede Änderung wird sofort ins Modell geschrieben und gemeldet.</summary>
public sealed class ProfileViewModel(RgbProfile model, Action<ProfileViewModel> changed) : ObservableObject
{
    private static readonly Dictionary<ViaEffectCatalog, IReadOnlyList<EffectOption>> OptionsByCatalog = [];
    private static readonly IReadOnlyList<EffectOption> AllOptions = ViaEffects.All.Select(e => new EffectOption(e.Key, e.Name)).ToList();

    private int _revision;
    private bool _isDefault;
    private ViaEffectCatalog? _catalog;
    private IReadOnlyList<EffectOption> _effectOptions = AllOptions;
    private string? _effectWarning;

    public RgbProfile Model { get; } = model;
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

    // ---------- Effekt ----------

    /// <summary>Effektliste der ausgewählten Tastatur; null = keine Tastatur, dann stehen alle Effekte zur Wahl.</summary>
    public ViaEffectCatalog? Catalog
    {
        get => _catalog;
        set
        {
            if (_catalog != value)
            {
                _catalog = value;
                UpdateEffectOptions();
            }
        }
    }

    /// <summary>Effekte zur Auswahl. Kennt die Tastatur den Effekt des Profils nicht, steht er zusätzlich oben.</summary>
    public IReadOnlyList<EffectOption> EffectOptions
    {
        get => _effectOptions;
        private set => Set(ref _effectOptions, value);
    }

    private void UpdateEffectOptions()
    {
        IReadOnlyList<EffectOption> options = AllOptions;
        if (_catalog is { } catalog)
        {
            if (!OptionsByCatalog.TryGetValue(catalog, out var known))
            {
                known = catalog.Keys.Select(k => new EffectOption(k, ViaEffects.NameOf(k))).ToList();
                OptionsByCatalog[catalog] = known;
            }

            options = catalog.NumberOf(Model.Effect) is not null
                ? known
                : [new EffectOption(Model.Effect, $"{EffectName} (kennt diese Tastatur nicht)"), .. known];
        }

        EffectOptions = options;
        OnPropertyChanged(nameof(SelectedEffect));
    }

    public string EffectName => ViaEffects.NameOf(Model.Effect);

    public EffectOption? SelectedEffect
    {
        get => EffectOptions.FirstOrDefault(o => o.Key == Model.Effect);
        set
        {
            // Beim Wechsel der Auswahlliste meldet WPF kurz "nichts ausgewählt" – das ist keine Änderung.
            if (value is null || value.Key == Model.Effect)
            {
                return;
            }

            Model.Effect = value.Key;
            NotifyEffect();
            Changed();
        }
    }

    private void NotifyEffect()
    {
        UpdateEffectOptions();
        OnPropertyChanged(nameof(EffectName));
        OnPropertyChanged(nameof(EffectHint));
        OnPropertyChanged(nameof(ShowColor));
        OnPropertyChanged(nameof(ShowSpeed));
    }

    /// <summary>Nach einer Änderung mehrerer Werte direkt am Modell aufrufen: meldet alles zusammen als eine Änderung.</summary>
    public void NotifyModelChanged()
    {
        NotifyEffect();
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(Speed));
        Changed(nameof(Brightness));
    }

    public string EffectHint => ViaEffects.Get(Model.Effect) switch
    {
        { OnKeyPress: true } => "Leuchtet beim Tippen. Die Vorschau spielt Tastendrücke nach.",
        { UsesColor: false } => "Die Tastatur bestimmt die Farben selbst.",
        _ => "Verwendet die Farbe dieses Profils.",
    };

    /// <summary>Hinweis, wenn eine Tastatur mit diesem Profil den Effekt nicht kennt.</summary>
    public string? EffectWarning
    {
        get => _effectWarning;
        set => Set(ref _effectWarning, value);
    }

    public bool ShowColor => ViaEffects.Get(Model.Effect).UsesColor;
    public bool ShowSpeed => ViaEffects.Get(Model.Effect).IsAnimated;

    // ---------- Farbe, Helligkeit, Geschwindigkeit ----------

    public RgbColor Color
    {
        get => Model.Color;
        set
        {
            if (Model.Color != value)
            {
                Model.Color = value;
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

    /// <summary>Zählt jede Änderung am Modell, damit die Vorschau nur dann neu zeichnet.</summary>
    public int Revision => _revision;

    private void Changed([System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        OnPropertyChanged(name);
        _revision++;
        OnPropertyChanged(nameof(Revision));
        changed(this);
    }
}
