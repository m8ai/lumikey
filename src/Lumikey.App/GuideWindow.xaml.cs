using System.Windows;
using Lumikey.App.ViewModels;

namespace Lumikey.App;

/// <summary>Zeigt und bearbeitet die Tastenkürzel-Anleitung einer Tastatur.</summary>
public partial class GuideWindow : Window
{
    private readonly KeyboardViewModel _keyboard;

    public GuideWindow(KeyboardViewModel keyboard)
    {
        InitializeComponent();
        _keyboard = keyboard;
        DataContext = keyboard;
        if (!keyboard.HasGuide)
        {
            SetEditing(true);
        }
    }

    private void SetEditing(bool editing)
    {
        if (editing)
        {
            Editor.Text = _keyboard.GuideText;
        }

        ViewPanel.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        ViewButtons.Visibility = ViewPanel.Visibility;
        EditPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        EditButtons.Visibility = EditPanel.Visibility;
        if (editing)
        {
            Editor.Focus();
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e) => SetEditing(true);

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _keyboard.SaveGuide(Editor.Text);
        SetEditing(false);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => SetEditing(false);

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            "Deine eigene Anleitung wird verworfen und die mitgelieferte (bzw. eine leere) Anleitung angezeigt. Fortfahren?",
            "Anleitung zurücksetzen", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            _keyboard.SaveGuide(null);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
