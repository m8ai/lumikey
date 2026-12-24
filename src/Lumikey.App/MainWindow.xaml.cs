using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Lumikey.App;

public partial class MainWindow : Window
{
    private const uint MonitorDefaultToNearest = 2;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => FitToWorkArea();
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

        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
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
