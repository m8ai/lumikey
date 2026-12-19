using System.Windows;
using System.Windows.Threading;
using Lumikey.App.ViewModels;
using Lumikey.Core.Storage;

namespace Lumikey.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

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
        MainWindow = new MainWindow { DataContext = _viewModel };
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Ein unerwarteter Fehler ist aufgetreten:\n\n{e.Exception.Message}",
            "Lumikey", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
