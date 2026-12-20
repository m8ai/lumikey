using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Lumikey.App.Shell;
using Lumikey.App.ViewModels;
using Lumikey.Core.Storage;

namespace Lumikey.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private TrayIcon? _tray;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSignal;
    private RegisteredWaitHandle? _showWait;
    private bool _exiting;
    private DispatcherTimer? _trimTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Das Fenster kann ausgeblendet sein, während Lumikey weiterläuft: Beenden nur ausdrücklich.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnUnhandledException;

        // Nur eine Instanz pro Datenordner: Ein zweiter Start holt das vorhandene Fenster nach vorn.
        var instanceName = InstanceName(LumikeyStore.DefaultDataDirectory);
        _instanceMutex = new Mutex(true, $@"Local\{instanceName}", out var isFirst);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{instanceName}-zeigen");
        if (!isFirst)
        {
            _showSignal.Set();
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown(0);
            return;
        }

        var store = new LumikeyStore(LumikeyStore.DefaultDataDirectory);
        try
        {
            store.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                $"Die Daten in\n{store.DataDirectory}\nkonnten nicht gelesen werden:\n\n{ex.Message}",
                "Lumikey", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _viewModel = new MainViewModel(store);
        var window = new MainWindow { DataContext = _viewModel };
        MainWindow = window;
        window.Closing += OnWindowClosing;
        CreateTrayIcon();

        _showWait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
            (_, _) => Dispatcher.BeginInvoke(ShowMainWindow), null, Timeout.Infinite, executeOnlyOnce: false);

        ExtractionCleanup.RemoveOutdatedInBackground();

        var startHidden = _viewModel.StartInTray || e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        if (!startHidden)
        {
            window.Show();
        }
        else
        {
            ScheduleTrim();
        }
    }

    /// <summary>Kurz nach dem Ausblenden Speicher freigeben (erst wenn Start und Beleuchtung durch sind).</summary>
    private void ScheduleTrim()
    {
        _trimTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(3), DispatcherPriority.Background, (_, _) =>
        {
            _trimTimer!.Stop();
            if (MainWindow is { IsVisible: false })
            {
                MemoryTrimmer.Trim();
            }
        }, Dispatcher);
        _trimTimer.Stop();
        _trimTimer.Start();
    }

    private void CreateTrayIcon()
    {
        try
        {
            using var stream = GetResourceStream(new Uri("pack://application:,,,/lumikey.ico")).Stream;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            _tray = new TrayIcon(buffer.ToArray(), "Lumikey – Tastaturbeleuchtung");
        }
        catch (Exception)
        {
            // Ohne Symbol im Infobereich darf das Fenster nicht verschwinden: dann wie früher beenden.
            _tray = null;
            return;
        }

        _tray.Activated += (_, _) => ShowMainWindow();
        _tray.MenuProvider = () =>
        [
            new TrayMenuItem("Lumikey öffnen", ShowMainWindow, IsDefault: true),
            TrayMenuItem.Separator,
            new TrayMenuItem("💡 Alle Beleuchtungen an", () => _viewModel?.AllOnCommand.Execute(null)),
            new TrayMenuItem("🌑 Alle Beleuchtungen aus", () => _viewModel?.AllOffCommand.Execute(null)),
            TrayMenuItem.Separator,
            new TrayMenuItem("Beenden", ExitApplication),
        ];
    }

    private void ShowMainWindow()
    {
        if (_exiting || MainWindow is not { } window)
        {
            return;
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
        // Kurz nach vorn holen, falls Windows den Fokuswechsel aus dem Hintergrund verweigert.
        window.Topmost = true;
        window.Topmost = false;
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_exiting && _tray is not null && _viewModel is { CloseToTray: true } vm)
        {
            e.Cancel = true;
            ((Window)sender!).Hide();
            vm.SaveNow();
            if (vm.ConsumeTrayHint())
            {
                _tray.ShowNotification("Lumikey läuft weiter",
                    "Lumikey ist jetzt im Infobereich der Taskleiste. Klick auf das Symbol öffnet das Fenster, Rechtsklick › Beenden schließt Lumikey.");
                vm.SaveNow();
            }

            ScheduleTrim();
            return;
        }

        ExitApplication();
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        Shutdown(0);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Abmelden/Herunterfahren nicht durch das Ausblenden blockieren.
        _exiting = true;
        base.OnSessionEnding(e);
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWait?.Unregister(null);
        _tray?.Dispose();
        _viewModel?.Dispose();
        _showSignal?.Dispose();
        if (_instanceMutex is not null)
        {
            _instanceMutex.ReleaseMutex();
            _instanceMutex.Dispose();
        }

        base.OnExit(e);
    }

    /// <summary>Eindeutiger Name je Datenordner: Kopien in verschiedenen Ordnern laufen unabhängig.</summary>
    private static string InstanceName(string dataDirectory)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataDirectory).ToUpperInvariant()));
        return "Lumikey-" + Convert.ToHexString(hash, 0, 8);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Ein unerwarteter Fehler ist aufgetreten:\n\n{e.Exception.Message}",
            "Lumikey", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
