using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Lumikey.App.ViewModels;

namespace Lumikey.App;

public partial class MainWindow : Window
{
    private const uint MonitorDefaultToNearest = 2;
    private const int WmNcActivate = 0x0086;
    private const uint DwmSystemBackdropType = 38;
    private const uint DwmCaptionColor = 35;
    private const int AcrylicBackdrop = 3;

    /// <summary>Deckkraft der Fensterfarbe über dem Acryl-Hintergrund: 1 = nichts scheint durch.</summary>
    private const double BackgroundOpacity = 0.88;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            FitToWorkArea();
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(KeepBackdropActive);
        };
        Loaded += (_, _) => ApplyBackdrop();
        Activated += (_, _) => ApplyBackdrop();
    }

    /// <summary>
    /// Lässt den Hintergrund leicht durchscheinen (Acryl von Windows 11). Texte und Knöpfe bleiben deckend.
    /// Sind die Transparenzeffekte in Windows ausgeschaltet, zeigt Windows eine einfarbige Fläche.
    /// </summary>
    private void ApplyBackdrop()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var type = AcrylicBackdrop;
        if (DwmSetWindowAttribute(handle, DwmSystemBackdropType, ref type, sizeof(int)) != 0)
        {
            return;
        }

        // Hell oder dunkel, je nach Windows-Design
        var color = TryFindResource("ApplicationBackgroundColor") is Color themed ? themed : Color.FromRgb(0x20, 0x20, 0x20);
        Background = new SolidColorBrush(color) { Opacity = BackgroundOpacity };

        // Die Titelleiste zeichnet Windows selbst, sie bekommt dieselbe Farbe (0x00BBGGRR).
        var caption = color.R | (color.G << 8) | (color.B << 16);
        _ = DwmSetWindowAttribute(handle, DwmCaptionColor, ref caption, sizeof(int));
    }

    /// <summary>Ohne das würde Windows den Hintergrund einfarbig zeichnen, sobald ein anderes Fenster aktiv ist.</summary>
    private static nint KeepBackdropActive(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WmNcActivate || wParam != 0)
        {
            return 0;
        }

        handled = true;
        _ = DefWindowProcW(window, message, 1, lParam);
        return 1;
    }

    /// <summary>Doppelklick auf ein Profil wirkt wie „Auf ausgewählte Tastatur anwenden“.</summary>
    private void ProfileItem_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left
            && DataContext is MainViewModel { ApplyToKeyboardCommand: var apply }
            && apply.CanExecute(null))
        {
            apply.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Verkleinert das Fenster auf Bildschirmen, auf die die Wunschgröße nicht passt.</summary>
    private void FitToWorkArea()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var monitor = MonitorFromWindow(new WindowInteropHelper(this).Handle, MonitorDefaultToNearest);
        if (!GetMonitorInfoW(monitor, ref info))
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var left = info.Work.Left / dpi.DpiScaleX;
        var top = info.Work.Top / dpi.DpiScaleY;
        var width = info.Work.Right / dpi.DpiScaleX - left;
        var height = info.Work.Bottom / dpi.DpiScaleY - top;
        if (Width <= width && Height <= height)
        {
            return;
        }

        MinWidth = Math.Min(MinWidth, width);
        MinHeight = Math.Min(MinHeight, height);
        Width = Math.Min(Width, width);
        Height = Math.Min(Height, height);
        Left = left + (width - Width) / 2;
        Top = top + (height - Height) / 2;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, uint attribute, ref int value, int size);

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint window, int message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }
}
