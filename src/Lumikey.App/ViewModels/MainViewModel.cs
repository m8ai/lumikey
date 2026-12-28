using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Lumikey.App.Hardware;
using Lumikey.App.Infrastructure;
using Lumikey.Core.Services;
using Lumikey.Core.Storage;
using Lumikey.Core.Via;

namespace Lumikey.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly LumikeyStore _store;
    private readonly ProfileService _profiles;
    private readonly KeyboardRegistry _registry;
    private readonly GuideLibrary _guideLibrary;
    private readonly KeyboardDiscovery _discovery = new();
    private readonly ViaService _via = new();
    private readonly HashSet<string> _viaAttaching = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gerade angeschlossene Geräte mit VIA-Schnittstelle (auch solche, die noch geprüft werden).</summary>
    private Dictionary<string, DetectedKeyboard> _connected = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _saveTimer;
    private readonly Dispatcher _dispatcher;

    private KeyboardViewModel? _selectedKeyboard;
    private ProfileViewModel? _selectedProfile;
    private string _statusMessage = "";
    private bool _isRenaming;
    private string _renameText = "";
    private string? _renameError;
    private bool _searchCompleted;
    private int _selectedTabIndex;
    private string? _lastRandomEffect;

    public MainViewModel(LumikeyStore store)
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _store = store;
        _profiles = new ProfileService(store);
        _registry = new KeyboardRegistry(store);
        _guideLibrary = new GuideLibrary(store);
        _via.Error += msg => _dispatcher.BeginInvoke(() => StatusMessage = msg);

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => SaveNow();

        ProfileChoices.Add(new ProfileChoice(Guid.Empty, DefaultChoiceName()));
        foreach (var profile in store.Profiles)
        {
            var vm = new ProfileViewModel(profile, OnProfileChanged);
            Profiles.Add(vm);
            ProfileChoices.Add(new ProfileChoice(profile.Id, profile.Name));
        }

        foreach (var entry in store.Keyboards)
        {
            Keyboards.Add(CreateKeyboard(entry));
        }

        Guides = new GuidesViewModel(_guideLibrary, () => Keyboards, OnGuidesChanged);
        SyncGuideChoices();

        MarkDefault();
        SelectedProfile = Profiles.FirstOrDefault();
        SelectedKeyboard = Keyboards.FirstOrDefault();

        NewProfileCommand = new RelayCommand(NewProfile);
        RandomProfileCommand = new RelayCommand(RollRandomProfile);
        DuplicateProfileCommand = new RelayCommand(DuplicateProfile, () => SelectedProfile is not null);
        DeleteProfileCommand = new RelayCommand(DeleteProfile, () => SelectedProfile is not null && Profiles.Count > 1);
        SetDefaultProfileCommand = new RelayCommand(SetDefaultProfile, () => SelectedProfile is { IsDefault: false });
        StartRenameCommand = new RelayCommand(StartRename, () => SelectedProfile is not null);
        ConfirmRenameCommand = new RelayCommand(ConfirmRename);
        CancelRenameCommand = new RelayCommand(() => IsRenaming = false);
        ApplyToKeyboardCommand = new RelayCommand(ApplyToKeyboard, () => SelectedProfile is not null && SelectedKeyboard is not null);
        RefreshCommand = new RelayCommand(Refresh);
        ForgetKeyboardCommand = new RelayCommand(ForgetKeyboard, () => SelectedKeyboard is { IsConnected: false });
        AllOnCommand = new RelayCommand(() => SetAll(true));
        AllOffCommand = new RelayCommand(() => SetAll(false));
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        OpenGuideCommand = new RelayCommand(OpenGuide, () => SelectedKeyboard is not null);
        SaveToKeyboardCommand = new RelayCommand(async () => await SaveToKeyboardAsync(), () => SelectedKeyboard is { IsVia: true });

        StatusMessage = store.LoadWarnings.Count > 0
            ? string.Join(" ", store.LoadWarnings)
            : "Suche nach Tastaturen …";

        _discovery.KeyboardsChanged += (list, usbIds) => _dispatcher.BeginInvoke(() => OnKeyboardsDetected(list, usbIds));
        _discovery.Start();
    }

    // ---------- Sammlungen ----------

    public ObservableCollection<KeyboardViewModel> Keyboards { get; } = [];
    public ObservableCollection<ProfileViewModel> Profiles { get; } = [];
    public ObservableCollection<ProfileChoice> ProfileChoices { get; } = [];

    public string DataDirectory => _store.DataDirectory;

    /// <summary>Version für die Kopfzeile. Die Nummer stammt aus dem Git-Tag; ohne sie ist es ein eigener Build.</summary>
    public string VersionText { get; } = typeof(MainViewModel).Assembly.GetName().Version is { Major: > 0 } version
        ? $"  v{version.ToString(3)}"
        : "  Entwicklungsversion";

    /// <summary>Schließen (X) blendet das Fenster nur aus; Lumikey läuft im Infobereich weiter.</summary>
    public bool CloseToTray
    {
        get => _store.Settings.CloseToTray;
        set
        {
            if (_store.Settings.CloseToTray != value)
            {
                _store.Settings.CloseToTray = value;
                OnPropertyChanged();
                ScheduleSave();
            }
        }
    }

    /// <summary>Beim Start kein Fenster öffnen, nur das Symbol im Infobereich.</summary>
    public bool StartInTray
    {
        get => _store.Settings.StartInTray;
        set
        {
            if (_store.Settings.StartInTray != value)
            {
                _store.Settings.StartInTray = value;
                OnPropertyChanged();
                ScheduleSave();
            }
        }
    }

    /// <summary>Wurde der Hinweis „läuft im Infobereich weiter“ schon gezeigt? Setzt ihn beim ersten Abfragen.</summary>
    public bool ConsumeTrayHint()
    {
        if (_store.Settings.TrayHintShown)
        {
            return false;
        }

        _store.Settings.TrayHintShown = true;
        ScheduleSave();
        return true;
    }

    public KeyboardViewModel? SelectedKeyboard
    {
        get => _selectedKeyboard;
        set
        {
            if (Set(ref _selectedKeyboard, value))
            {
                OnPropertyChanged(nameof(HasSelectedKeyboard));
                UpdateEffectInfo();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool HasSelectedKeyboard => SelectedKeyboard is not null;

    public ProfileViewModel? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (Set(ref _selectedProfile, value))
            {
                IsRenaming = false;
                OnPropertyChanged(nameof(HasSelectedProfile));
            }
        }
    }

    public bool HasSelectedProfile => SelectedProfile is not null;

    public bool NoKeyboardConnected => _searchCompleted && _viaAttaching.Count == 0 && !Keyboards.Any(k => k.IsVia);

    public string StatusMessage
    {
        get => _statusMessage;
        set => Set(ref _statusMessage, value);
    }

    // ---------- Befehle ----------

    public ICommand NewProfileCommand { get; }
    public ICommand RandomProfileCommand { get; }
    public ICommand DuplicateProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand SetDefaultProfileCommand { get; }
    public ICommand StartRenameCommand { get; }
    public ICommand ConfirmRenameCommand { get; }
    public ICommand CancelRenameCommand { get; }
    public ICommand ApplyToKeyboardCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ForgetKeyboardCommand { get; }
    public ICommand AllOnCommand { get; }
    public ICommand AllOffCommand { get; }
    public ICommand OpenDataFolderCommand { get; }
    public ICommand SaveToKeyboardCommand { get; }
    public ICommand OpenGuideCommand { get; }

    /// <summary>Öffnet die Tastenkürzel-Anleitung der ausgewählten Tastatur.</summary>
    private void OpenGuide()
    {
        if (SelectedKeyboard is { } keyboard)
        {
            Guides.Select(keyboard.Guide?.Id);
            SelectedTabIndex = 1;
        }
    }

    // ---------- Umbenennen ----------

    public bool IsRenaming
    {
        get => _isRenaming;
        set
        {
            if (Set(ref _isRenaming, value) && !value)
            {
                RenameError = null;
            }
        }
    }

    public string RenameText
    {
        get => _renameText;
        set
        {
            if (Set(ref _renameText, value))
            {
                RenameError = _profiles.ValidateName(value, SelectedProfile?.Model);
            }
        }
    }

    public string? RenameError
    {
        get => _renameError;
        private set => Set(ref _renameError, value);
    }

    private void StartRename()
    {
        if (SelectedProfile is null)
        {
            return;
        }

        RenameText = SelectedProfile.Name;
        RenameError = null;
        IsRenaming = true;
    }

    private void ConfirmRename()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        var error = _profiles.ValidateName(RenameText, profile.Model);
        if (error is not null)
        {
            RenameError = error;
            return;
        }

        _profiles.Rename(profile.Model, RenameText);
        profile.NotifyNameChanged();
        UpdateChoiceNames();
        IsRenaming = false;
        StatusMessage = $"Profil umbenannt in „{profile.Name}“.";
        ScheduleSave();
    }

    // ---------- Profile ----------

    private void NewProfile()
    {
        var model = _profiles.Create();
        var vm = new ProfileViewModel(model, OnProfileChanged);
        Profiles.Add(vm);
        UpdateEffectInfo();
        ProfileChoices.Add(new ProfileChoice(model.Id, model.Name));
        SelectedProfile = vm;
        StartRename();
        ScheduleSave();
    }

    /// <summary>
    /// Würfelt das Profil „Zufall“ neu (legt es beim ersten Mal an) und wendet es auf die ausgewählte Tastatur an.
    /// Umbenannt bleibt ein Ergebnis erhalten, danach entsteht ein neues „Zufall“.
    /// </summary>
    private void RollRandomProfile()
    {
        var vm = Profiles.FirstOrDefault(p => string.Equals(p.Name, RandomProfile.Name, StringComparison.CurrentCultureIgnoreCase));
        var model = vm?.Model ?? _profiles.Create(RandomProfile.Name);
        RandomProfile.Roll(model, SelectedKeyboard?.Catalog, vm?.Model.Effect ?? _lastRandomEffect, Random.Shared);
        _lastRandomEffect = model.Effect;

        if (vm is null)
        {
            vm = new ProfileViewModel(model, OnProfileChanged);
            Profiles.Add(vm);
            UpdateEffectInfo();
            ProfileChoices.Add(new ProfileChoice(model.Id, model.Name));
        }
        else
        {
            vm.NotifyModelChanged();
        }

        IsRenaming = false;
        SelectedProfile = vm;
        if (SelectedKeyboard is { IsConnected: true } keyboard)
        {
            keyboard.ProfileId = vm.Id;
            StatusMessage = $"Gewürfelt: „{vm.EffectName}“ auf „{keyboard.DisplayName}“. Zum Behalten umbenennen.";
        }
        else
        {
            StatusMessage = $"Gewürfelt: „{vm.EffectName}“. Zum Behalten umbenennen.";
        }

        ScheduleSave();
    }

    private void DuplicateProfile()
    {
        if (SelectedProfile is not { } source)
        {
            return;
        }

        var copy = _profiles.Duplicate(source.Model);
        var vm = new ProfileViewModel(copy, OnProfileChanged);
        var index = Profiles.IndexOf(source) + 1;
        Profiles.Insert(index, vm);
        UpdateEffectInfo();
        ProfileChoices.Insert(index + 1, new ProfileChoice(copy.Id, copy.Name));
        SelectedProfile = vm;
        StatusMessage = $"„{copy.Name}“ angelegt.";
        ScheduleSave();
    }

    private void DeleteProfile()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"Profil „{profile.Name}“ wirklich löschen?\n\nTastaturen, die es verwenden, nutzen danach das Standardprofil.",
            "Profil löschen", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        if (Profiles.Count <= 1)
        {
            StatusMessage = "Das letzte Profil kann nicht gelöscht werden.";
            return;
        }

        // Erst die Tastaturen umstellen (aktualisiert die Auswahlfelder), dann löschen.
        foreach (var keyboard in Keyboards.Where(k => k.ProfileId == profile.Id))
        {
            keyboard.ProfileId = null;
        }

        _profiles.Delete(profile.Model);

        var index = Profiles.IndexOf(profile);
        Profiles.Remove(profile);
        var choice = ProfileChoices.FirstOrDefault(c => c.Id == profile.Id);
        if (choice is not null)
        {
            ProfileChoices.Remove(choice);
        }

        MarkDefault();
        SelectedProfile = Profiles.Count == 0 ? null : Profiles[Math.Min(index, Profiles.Count - 1)];
        StatusMessage = $"Profil „{profile.Name}“ gelöscht.";
        ApplyAll();
        ScheduleSave();
    }

    private void SetDefaultProfile()
    {
        if (SelectedProfile is not { } profile)
        {
            return;
        }

        _profiles.SetDefault(profile.Model);
        MarkDefault();
        StatusMessage = $"„{profile.Name}“ ist jetzt das Standardprofil.";
        ApplyAll();
        ScheduleSave();
    }

    private void ApplyToKeyboard()
    {
        if (SelectedProfile is { } profile && SelectedKeyboard is { } keyboard)
        {
            keyboard.ProfileId = profile.Id;
            StatusMessage = keyboard.Catalog.NumberOf(profile.Model.Effect) is null
                ? $"„{profile.Name}“ wird jetzt auf „{keyboard.DisplayName}“ verwendet – mit dem Effekt „{ViaEffects.NameOf(keyboard.Catalog.Resolve(profile.Model.Effect))}“."
                : $"„{profile.Name}“ wird jetzt auf „{keyboard.DisplayName}“ verwendet.";
        }
    }

    private void MarkDefault()
    {
        var defaultId = _profiles.DefaultProfile.Id;
        foreach (var profile in Profiles)
        {
            profile.IsDefault = profile.Id == defaultId;
        }

        UpdateEffectInfo();
        UpdateChoiceNames();
    }

    private string DefaultChoiceName() => $"Standardprofil ({_profiles.DefaultProfile.Name})";

    private void UpdateChoiceNames()
    {
        foreach (var choice in ProfileChoices)
        {
            choice.Name = choice.Id == Guid.Empty
                ? DefaultChoiceName()
                : _profiles.Find(choice.Id)?.Name ?? choice.Name;
        }
    }

    private void OnProfileChanged(ProfileViewModel profile)
    {
        foreach (var keyboard in Keyboards)
        {
            if (_profiles.ResolveFor(keyboard.Entry).Id == profile.Id)
            {
                ApplyLighting(keyboard);
            }
        }

        UpdateEffectInfo();
        ScheduleSave();
    }

    /// <summary>
    /// Effektauswahl auf die ausgewählte Tastatur abstimmen und bei jedem Profil vermerken,
    /// welche Tastaturen seinen Effekt nicht kennen.
    /// </summary>
    private void UpdateEffectInfo()
    {
        foreach (var profile in Profiles)
        {
            profile.Catalog = SelectedKeyboard?.Catalog;

            var effect = profile.Model.Effect;
            var affected = Keyboards
                .Where(k => k.Catalog.NumberOf(effect) is null
                    && (k == SelectedKeyboard || _profiles.ResolveFor(k.Entry).Id == profile.Id))
                .Select(k => $"„{k.DisplayName}“ kennt diesen Effekt nicht und zeigt stattdessen „{ViaEffects.NameOf(k.Catalog.Resolve(effect))}“.")
                .ToList();
            profile.EffectWarning = affected.Count == 0 ? null : string.Join(Environment.NewLine, affected);
        }
    }

    // ---------- Tastaturen ----------

    private KeyboardViewModel CreateKeyboard(Lumikey.Core.Models.KeyboardEntry entry) =>
        new(entry, OnKeyboardChanged) { Guides = _guideLibrary };

    /// <summary>Reiter „RGB Shortcuts“.</summary>
    public GuidesViewModel Guides { get; }

    /// <summary>Auswahl der Anleitung bei einer Tastatur. Id "" = automatisch.</summary>
    public ObservableCollection<GuideChoice> GuideChoices { get; } = [];

    /// <summary>0 = Beleuchtung, 1 = RGB Shortcuts.</summary>
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => Set(ref _selectedTabIndex, value);
    }

    private void OnGuidesChanged()
    {
        ScheduleSave();
        SyncGuideChoices();
        foreach (var keyboard in Keyboards)
        {
            keyboard.NotifyGuide();
        }
    }

    /// <summary>Gleicht die Auswahlliste ab, ohne sie neu aufzubauen (sonst verlieren gebundene Auswahlfelder ihren Wert).</summary>
    private void SyncGuideChoices()
    {
        var wanted = new List<(string Id, string Name)> { ("", "Automatisch (nach USB-Kennung)") };
        wanted.AddRange(_guideLibrary.All().Select(g => (g.Id, g.DisplayName)));

        foreach (var stale in GuideChoices.Where(c => wanted.All(w => w.Id != c.Id)).ToList())
        {
            GuideChoices.Remove(stale);
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var existing = GuideChoices.FirstOrDefault(c => c.Id == wanted[i].Id);
            if (existing is null)
            {
                GuideChoices.Insert(Math.Min(i, GuideChoices.Count), new GuideChoice(wanted[i].Id, wanted[i].Name));
            }
            else
            {
                existing.Name = wanted[i].Name;
                var index = GuideChoices.IndexOf(existing);
                if (index != i && i < GuideChoices.Count)
                {
                    GuideChoices.Move(index, i);
                }
            }
        }
    }

    private void OnKeyboardChanged(KeyboardViewModel keyboard)
    {
        Guides?.Reload();
        ApplyLighting(keyboard);
        UpdateEffectInfo();
        ScheduleSave();
    }

    private void OnKeyboardsDetected(IReadOnlyList<DetectedKeyboard> detected, IReadOnlySet<(int Vid, int Pid)> usbIds)
    {
        Guides.ConnectedUsbIds = usbIds;
        _connected = detected.ToDictionary(d => d.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var vm in Keyboards)
        {
            if (_connected.TryGetValue(vm.Key, out var device))
            {
                ShowConnected(vm, device);
            }
            else
            {
                vm.Device = null;
                vm.Via = null;
                _via.Detach(vm.Key);
            }
        }

        // Neue Tastaturen kommen erst in die Liste, wenn sie auf VIA antworten.
        foreach (var device in detected)
        {
            AttachVia(device);
        }

        Guides.Reload();
        SortKeyboards();

        // Beim ersten Suchergebnis eine verbundene Tastatur vorauswählen (die Liste ist entsprechend sortiert).
        if (SelectedKeyboard is null || (!_searchCompleted && !SelectedKeyboard.IsConnected))
        {
            SelectedKeyboard = Keyboards.FirstOrDefault();
        }

        _searchCompleted = true;
        UpdateDetectionStatus();
        ScheduleSave();
    }

    private KeyboardViewModel? FindKeyboard(string key) =>
        Keyboards.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.OrdinalIgnoreCase));

    private void ShowConnected(KeyboardViewModel vm, DetectedKeyboard device)
    {
        _registry.Register(device.Key, device.Name, device.VendorId, device.ProductId);
        vm.Device = device;
        vm.RefreshEntry();
    }

    /// <summary>Verbundene Tastaturen zuerst, sonst nach Name.</summary>
    private void SortKeyboards()
    {
        var ordered = Keyboards
            .OrderByDescending(k => k.IsConnected)
            .ThenBy(k => k.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var current = Keyboards.IndexOf(ordered[i]);
            if (current != i)
            {
                Keyboards.Move(current, i);
            }
        }
    }

    private void UpdateDetectionStatus()
    {
        OnPropertyChanged(nameof(NoKeyboardConnected));
        if (_viaAttaching.Count > 0)
        {
            return;
        }

        StatusMessage = Keyboards.Count(k => k.IsVia) switch
        {
            0 => "Keine steuerbare Tastatur angeschlossen.",
            1 => $"„{Keyboards.First(k => k.IsVia).DisplayName}“ ist verbunden.",
            var count => $"{count} Tastaturen sind verbunden.",
        };
    }

    /// <summary>Öffnet die VIA-Schnittstelle einer Tastatur im Hintergrund und überträgt danach das Profil.</summary>
    private async void AttachVia(DetectedKeyboard device)
    {
        if (_via.IsAttached(device.Key) || !_viaAttaching.Add(device.Key))
        {
            return;
        }

        ViaCapabilities? caps;
        try
        {
            caps = await _via.AttachAsync(device.Key, device.ViaDevicePath);
        }
        finally
        {
            _viaAttaching.Remove(device.Key);
        }

        if (!_connected.ContainsKey(device.Key))
        {
            // Während der Prüfung abgesteckt.
            _via.Detach(device.Key);
            UpdateDetectionStatus();
            return;
        }

        if (caps is null)
        {
            OnPropertyChanged(nameof(NoKeyboardConnected));
            StatusMessage = $"„{device.Name}“ antwortet nicht oder hat keine über VIA steuerbare Beleuchtung. Kabel neu anstecken und „Aktualisieren“ klicken.";
            return;
        }

        var vm = FindKeyboard(device.Key);
        if (vm is null)
        {
            vm = CreateKeyboard(_registry.Register(device.Key, device.Name, device.VendorId, device.ProductId));
            Keyboards.Add(vm);
        }

        vm.Entry.ViaProtocolVersion = caps.ProtocolVersion;
        ShowConnected(vm, device);
        vm.Via = caps;
        _via.Apply(vm.Key, _profiles.ResolveFor(vm.Entry), vm.LightingEnabled, force: true);

        SortKeyboards();
        SelectedKeyboard ??= vm;
        Guides.Reload();
        UpdateEffectInfo();
        UpdateDetectionStatus();
        ScheduleSave();
        CommandManager.InvalidateRequerySuggested();
    }

    private void ApplyLighting(KeyboardViewModel keyboard)
    {
        if (keyboard.IsVia)
        {
            _via.Apply(keyboard.Key, _profiles.ResolveFor(keyboard.Entry), keyboard.LightingEnabled);
        }
    }

    private async Task SaveToKeyboardAsync()
    {
        if (SelectedKeyboard is not { IsVia: true } keyboard)
        {
            return;
        }

        try
        {
            await _via.SaveAsync(keyboard.Key);
            StatusMessage = $"Beleuchtung dauerhaft in „{keyboard.DisplayName}“ gespeichert – sie bleibt auch ohne Lumikey erhalten.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Speichern in der Tastatur fehlgeschlagen: {ex.Message}";
        }
    }

    private void ApplyAll()
    {
        foreach (var keyboard in Keyboards)
        {
            ApplyLighting(keyboard);
        }
    }

    private void SetAll(bool on)
    {
        foreach (var keyboard in Keyboards)
        {
            keyboard.LightingEnabled = on;
        }

        StatusMessage = on ? "Beleuchtung aller Tastaturen eingeschaltet." : "Beleuchtung aller Tastaturen ausgeschaltet.";
    }

    private void Refresh()
    {
        StatusMessage = "Suche nach Tastaturen …";
        _discovery.Refresh();
    }

    private void ForgetKeyboard()
    {
        if (SelectedKeyboard is not { IsConnected: false } keyboard)
        {
            return;
        }

        _registry.Forget(keyboard.Key);
        Keyboards.Remove(keyboard);
        SelectedKeyboard = Keyboards.FirstOrDefault();
        StatusMessage = $"„{keyboard.DisplayName}“ aus der Liste entfernt.";
        ScheduleSave();
    }

    private void OpenDataFolder() => OpenShell(_store.DataDirectory);

    private void OpenShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Konnte nicht geöffnet werden: {ex.Message}";
        }
    }

    // ---------- Speichern ----------

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            _store.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Speichern fehlgeschlagen ({ex.Message}). Liegt die App in einem schreibgeschützten Ordner?";
        }
    }

    public void Dispose()
    {
        SaveNow();
        _discovery.Dispose();
        // Im Hintergrund schließen, damit kein await auf den (hier blockierten) UI-Thread zurück will.
        Task.Run(() => _via.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
    }
}
