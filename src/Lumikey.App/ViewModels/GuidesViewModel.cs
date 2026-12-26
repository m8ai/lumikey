using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using Lumikey.App.Infrastructure;
using Lumikey.Core.Services;

namespace Lumikey.App.ViewModels;

/// <summary>Eintrag in der Anleitungs-Liste.</summary>
public sealed class GuideItemViewModel(GuideInfo info) : ObservableObject
{
    private GuideInfo _info = info;
    private string _usedBy = "";
    private bool _isInUse;
    private bool _isConnected;

    public GuideInfo Info
    {
        get => _info;
        set
        {
            if (Set(ref _info, value))
            {
                OnPropertyChanged(nameof(Manufacturer));
                OnPropertyChanged(nameof(Model));
                OnPropertyChanged(nameof(ListName));
                OnPropertyChanged(nameof(Subtitle));
            }
        }
    }

    public string Id => Info.Id;
    public string Manufacturer => Info.Manufacturer;
    public string Model => Info.Model;
    public string Subtitle => Info.IsCustom ? "Eigene Anleitung" : Info.IsModified ? $"{Info.PartNumbers} · geändert" : Info.PartNumbers;

    /// <summary>Namen der Tastaturen, die diese Anleitung verwenden.</summary>
    public string UsedBy
    {
        get => _usedBy;
        set => Set(ref _usedBy, value);
    }

    /// <summary>Mindestens eine Tastatur verwendet diese Anleitung.</summary>
    public bool IsInUse
    {
        get => _isInUse;
        set => Set(ref _isInUse, value);
    }

    /// <summary>Eine Tastatur dieses Modells ist gerade angeschlossen.</summary>
    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (Set(ref _isConnected, value))
            {
                OnPropertyChanged(nameof(ListName));
            }
        }
    }

    /// <summary>Position in der Liste.</summary>
    public int Order { get; set; }

    /// <summary>Angeschlossene stehen in einer eigenen Gruppe ganz oben, alle anderen beim Hersteller.</summary>
    public string Group => IsConnected ? "Angeschlossen" : Manufacturer;

    public string ListName => IsConnected ? Info.DisplayName : Model;

    public bool Matches(string search) =>
        string.IsNullOrWhiteSpace(search)
        || $"{Manufacturer} {Model} {Info.PartNumbers} {UsedBy}".Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase);
}

/// <summary>Reiter „Tastenkürzel“: Bibliothek aller Anleitungen mit Anzeige als Karten und Bearbeiten.</summary>
public sealed class GuidesViewModel : ObservableObject
{
    private readonly GuideLibrary _library;
    private readonly Func<IReadOnlyList<KeyboardViewModel>> _keyboards;
    private readonly Action _changed;
    private GuideItemViewModel? _selected;
    private string _searchText = "";
    private bool _isEditing;
    private string _editManufacturer = "";
    private string _editModel = "";
    private string _editText = "";

    public GuidesViewModel(GuideLibrary library, Func<IReadOnlyList<KeyboardViewModel>> keyboards, Action changed)
    {
        _library = library;
        _keyboards = keyboards;
        _changed = changed;

        View = CollectionViewSource.GetDefaultView(Items);
        View.GroupDescriptions.Add(new PropertyGroupDescription(nameof(GuideItemViewModel.Group)));
        View.SortDescriptions.Add(new SortDescription(nameof(GuideItemViewModel.Order), ListSortDirection.Ascending));
        View.Filter = o => o is GuideItemViewModel item && item.Matches(SearchText);

        NewCommand = new RelayCommand(NewGuide);
        EditCommand = new RelayCommand(StartEdit, () => Selected is not null && !IsEditing);
        SaveCommand = new RelayCommand(SaveEdit, () => IsEditing);
        CancelCommand = new RelayCommand(() => IsEditing = false, () => IsEditing);
        ResetCommand = new RelayCommand(ResetOrDelete, () => Selected is { } s && (s.Info.IsCustom || s.Info.IsModified) && !IsEditing);

        Reload();
        Selected = Items.FirstOrDefault(i => i.IsInUse) ?? Items.FirstOrDefault();
    }

    public ObservableCollection<GuideItemViewModel> Items { get; } = [];
    public ICollectionView View { get; }

    /// <summary>USB-Kennungen aller angeschlossenen Tastaturen, auch der nicht steuerbaren. Wirkt beim nächsten <see cref="Reload"/>.</summary>
    public IReadOnlySet<(int Vid, int Pid)> ConnectedUsbIds { get; set; } = new HashSet<(int, int)>();

    public ICommand NewCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ResetCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value))
            {
                View.Refresh();
            }
        }
    }

    public GuideItemViewModel? Selected
    {
        get => _selected;
        set
        {
            if (Set(ref _selected, value))
            {
                IsEditing = false;
                NotifyDetail();
            }
        }
    }

    public bool HasSelection => Selected is not null;
    public string Title => Selected?.Info.DisplayName ?? "";
    public string PartNumbers => Selected?.Info.PartNumbers ?? "";
    public string Source => Selected is null ? "" : $"Quelle: {Selected.Info.Source}";
    public IReadOnlyList<GuideSection> Sections => LightingGuides.ParseSections(Selected?.Info.Text);
    public bool HasSections => Sections.Count > 0;

    public string UsedByText => Selected switch
    {
        { UsedBy.Length: > 0 } s => $"Verwendet von: {s.UsedBy}",
        { IsConnected: true } => "Gerade angeschlossen. Lumikey steuert diese Tastatur nicht, die Tastenkürzel gelten direkt an der Tastatur.",
        _ => "Keiner deiner Tastaturen zugeordnet. Zuordnen kannst du sie im Reiter „Beleuchtung“ bei der Tastatur.",
    };

    public string ResetLabel => Selected?.Info.IsCustom == true ? "Anleitung löschen" : "Änderungen verwerfen";

    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (Set(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(IsViewing));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsViewing => !IsEditing;
    public bool CanEditName => Selected?.Info.IsCustom == true;

    public string EditManufacturer
    {
        get => _editManufacturer;
        set => Set(ref _editManufacturer, value);
    }

    public string EditModel
    {
        get => _editModel;
        set => Set(ref _editModel, value);
    }

    public string EditText
    {
        get => _editText;
        set => Set(ref _editText, value);
    }

    /// <summary>Wählt eine Anleitung aus (z. B. vom Knopf bei einer Tastatur).</summary>
    public void Select(string? id)
    {
        SearchText = "";
        Selected = Items.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Selected;
    }

    /// <summary>Liest Anleitungen und Zuordnungen neu ein und behält die Auswahl.</summary>
    public void Reload()
    {
        var selectedId = Selected?.Id;
        var guides = _library.All();
        var usage = _keyboards()
            .Select(k => (Keyboard: k, Guide: _library.ForKeyboard(k.Entry)))
            .Where(x => x.Guide is not null)
            .GroupBy(x => x.Guide!.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Keyboard.DisplayName)), StringComparer.OrdinalIgnoreCase);

        var connected = ConnectedGuideIds();

        foreach (var stale in Items.Where(i => guides.All(g => !string.Equals(g.Id, i.Id, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            Items.Remove(stale);
        }

        foreach (var (index, guide) in guides.Index())
        {
            var isConnected = connected.Contains(guide.Id);
            var order = isConnected ? index : guides.Count + index;
            var item = Items.FirstOrDefault(i => string.Equals(i.Id, guide.Id, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                item = new GuideItemViewModel(guide) { IsConnected = isConnected, Order = order };
                Items.Add(item);
            }
            else
            {
                item.Info = guide;
            }

            item.UsedBy = usage.GetValueOrDefault(guide.Id, "");
            item.IsInUse = item.UsedBy.Length > 0;
            item.IsConnected = isConnected;
            item.Order = order;
        }

        View.Refresh();
        if (selectedId is not null)
        {
            _selected = Items.FirstOrDefault(i => string.Equals(i.Id, selectedId, StringComparison.OrdinalIgnoreCase));
            OnPropertyChanged(nameof(Selected));
        }

        NotifyDetail();
    }

    private HashSet<string> ConnectedGuideIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var controlled = _keyboards().Where(k => k.IsConnected).ToList();
        foreach (var keyboard in controlled)
        {
            if (_library.ForKeyboard(keyboard.Entry) is { } guide)
            {
                ids.Add(guide.Id);
            }
        }

        // Nicht steuerbare Tastaturen erkennt Lumikey an der USB-Kennung.
        foreach (var (vid, pid) in ConnectedUsbIds)
        {
            if (!controlled.Any(k => k.Entry.VendorId == vid && k.Entry.ProductId == pid) && LightingGuides.Find(vid, pid) is { } guide)
            {
                ids.Add(guide.Id);
            }
        }

        return ids;
    }

    private void NewGuide()
    {
        var id = _library.CreateCustom(text: "# Ein/Aus\nFn + ? | Beleuchtung ein- oder ausschalten");
        _changed();
        Reload();
        Select(id);
        StartEdit();
    }

    private void StartEdit()
    {
        if (Selected is not { } item)
        {
            return;
        }

        EditManufacturer = item.Manufacturer;
        EditModel = item.Model;
        EditText = item.Info.Text;
        IsEditing = true;
    }

    private void SaveEdit()
    {
        if (Selected is not { } item)
        {
            return;
        }

        _library.Save(item.Id, EditManufacturer, EditModel, EditText);
        IsEditing = false;
        _changed();
        Reload();
    }

    private void ResetOrDelete()
    {
        if (Selected is not { } item)
        {
            return;
        }

        var question = item.Info.IsCustom
            ? $"Die Anleitung „{item.Info.DisplayName}“ wird gelöscht. Fortfahren?"
            : $"Deine Änderungen an „{item.Info.DisplayName}“ werden verworfen und die mitgelieferte Anleitung wiederhergestellt. Fortfahren?";
        if (MessageBox.Show(question, "Tastenkürzel", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _library.ResetOrDelete(item.Id);
        _changed();
        Reload();
        Selected ??= Items.FirstOrDefault();
    }

    private void NotifyDetail()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(PartNumbers));
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(Sections));
        OnPropertyChanged(nameof(HasSections));
        OnPropertyChanged(nameof(UsedByText));
        OnPropertyChanged(nameof(ResetLabel));
        OnPropertyChanged(nameof(CanEditName));
    }
}
