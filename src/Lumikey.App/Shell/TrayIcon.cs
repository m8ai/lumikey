using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Lumikey.App.Shell;

/// <summary>Ein Menüpunkt des Tray-Menüs. <c>null</c> als Text = Trennlinie.</summary>
public sealed record TrayMenuItem(string? Text, Action? Execute = null, bool IsDefault = false, bool IsChecked = false)
{
    public static TrayMenuItem Separator { get; } = new((string?)null);
}

/// <summary>
/// Symbol im Infobereich der Taskleiste (Tray), direkt über die Windows-Shell (Shell_NotifyIcon).
/// Eigene Umsetzung statt Windows Forms, damit die EXE nicht größer wird.
/// Linksklick öffnet, Rechtsklick zeigt das Menü. Nach einem Neustart des Explorers wird das Symbol neu angelegt.
/// </summary>
public sealed unsafe partial class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 17; // WM_APP + 17
    private const int WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205, WM_CONTEXTMENU = 0x007B, WM_NULL = 0x0000;
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_INFO = 0x10, NIF_SHOWTIP = 0x80;
    private const uint NIIF_USER = 0x4, NIIF_LARGE_ICON = 0x20;
    private const uint MF_STRING = 0x0, MF_SEPARATOR = 0x800, MF_CHECKED = 0x8;
    private const uint TPM_RIGHTBUTTON = 0x2, TPM_RETURNCMD = 0x100, TPM_NONOTIFY = 0x80;

    private readonly HwndSource _window;
    private readonly int _taskbarCreated;
    private readonly IntPtr _smallIcon;
    private readonly IntPtr _largeIcon;
    private readonly string _tooltip;
    private bool _disposed;

    /// <summary>Linksklick auf das Symbol.</summary>
    public event EventHandler? Activated;

    /// <summary>Liefert die Menüpunkte jedes Mal neu (damit Häkchen aktuell sind).</summary>
    public Func<IReadOnlyList<TrayMenuItem>>? MenuProvider { get; set; }

    public TrayIcon(byte[] icoFile, string tooltip)
    {
        _tooltip = tooltip;
        // Unsichtbares Fenster der obersten Ebene (kein Message-only-Fenster: das bekäme "TaskbarCreated" nicht).
        _window = new HwndSource(new HwndSourceParameters("LumikeyTray") { Width = 0, Height = 0, WindowStyle = 0 });
        _window.AddHook(WndProc);
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        _smallIcon = CreateIcon(icoFile, GetSystemMetrics(49 /* SM_CXSMICON */));
        _largeIcon = CreateIcon(icoFile, GetSystemMetrics(11 /* SM_CXICON */));
        if (!Add())
        {
            Dispose();
            throw new InvalidOperationException("Das Symbol im Infobereich konnte nicht angelegt werden.");
        }
    }

    /// <summary>Kurze Windows-Benachrichtigung am Symbol.</summary>
    public void ShowNotification(string title, string text)
    {
        var data = NewData(NIF_INFO);
        Copy(title, data.szInfoTitle, 64);
        Copy(text, data.szInfo, 256);
        data.dwInfoFlags = NIIF_USER | NIIF_LARGE_ICON;
        data.hBalloonIcon = _largeIcon;
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    private bool Add()
    {
        var data = NewData(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _smallIcon;
        Copy(_tooltip, data.szTip, 128);
        return Shell_NotifyIconW(NIM_ADD, ref data);
    }

    private unsafe NOTIFYICONDATAW NewData(uint flags) => new()
    {
        cbSize = (uint)sizeof(NOTIFYICONDATAW),
        hWnd = _window.Handle,
        uID = 1,
        uFlags = flags,
    };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == CallbackMessage)
        {
            switch ((int)lParam)
            {
                case WM_LBUTTONUP:
                    Activated?.Invoke(this, EventArgs.Empty);
                    break;
                case WM_RBUTTONUP:
                case WM_CONTEXTMENU:
                    ShowMenu();
                    break;
            }

            handled = true;
        }
        else if (msg == _taskbarCreated && _taskbarCreated != 0)
        {
            _ = Add(); // Explorer wurde neu gestartet: Symbol neu anlegen.
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        var items = MenuProvider?.Invoke();
        if (items is not { Count: > 0 })
        {
            return;
        }

        var menu = CreatePopupMenu();
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Text is null)
                {
                    AppendMenuW(menu, MF_SEPARATOR, 0, null);
                    continue;
                }

                AppendMenuW(menu, MF_STRING | (item.IsChecked ? MF_CHECKED : 0), (nuint)(i + 1), item.Text);
                if (item.IsDefault)
                {
                    SetMenuDefaultItem(menu, (uint)(i + 1), 0);
                }
            }

            GetCursorPos(out var pos);
            // Ohne Vordergrund schließt sich das Menü nicht, wenn man daneben klickt (bekanntes Shell-Verhalten).
            SetForegroundWindow(_window.Handle);
            var command = TrackPopupMenuEx(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY, pos.X, pos.Y, _window.Handle, IntPtr.Zero);
            PostMessageW(_window.Handle, WM_NULL, IntPtr.Zero, IntPtr.Zero);
            if (command > 0 && command <= items.Count)
            {
                items[command - 1].Execute?.Invoke();
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    /// <summary>Wählt aus der ICO-Datei das Bild, das der gewünschten Größe am nächsten kommt (PNG oder BMP).</summary>
    private static unsafe IntPtr CreateIcon(byte[] ico, int size)
    {
        int count = BitConverter.ToUInt16(ico, 4), best = -1, bestDiff = int.MaxValue;
        for (var i = 0; i < count; i++)
        {
            var width = ico[6 + 16 * i] == 0 ? 256 : ico[6 + 16 * i];
            // Gleich große oder nächstgrößere Bilder bevorzugen (Verkleinern sieht besser aus als Vergrößern).
            var diff = width >= size ? width - size : (size - width) * 4;
            if (diff < bestDiff)
            {
                (best, bestDiff) = (i, diff);
            }
        }

        if (best < 0)
        {
            return IntPtr.Zero;
        }

        var length = BitConverter.ToInt32(ico, 6 + 16 * best + 8);
        var offset = BitConverter.ToInt32(ico, 6 + 16 * best + 12);
        fixed (byte* p = &ico[offset])
        {
            return CreateIconFromResourceEx(p, (uint)length, true, 0x00030000, size, size, 0);
        }
    }

    private static unsafe void Copy(string text, char* target, int capacity)
    {
        var span = new Span<char>(target, capacity);
        span.Clear();
        text.AsSpan(0, Math.Min(text.Length, capacity - 1)).CopyTo(span);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var data = NewData(0);
        Shell_NotifyIconW(NIM_DELETE, ref data);
        _window.RemoveHook(WndProc);
        _window.Dispose();
        DestroyIcon(_smallIcon);
        DestroyIcon(_largeIcon);
    }

    // ---------- Win32 ----------

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        public fixed char szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed char szInfo[256];
        public uint uVersion;
        public fixed char szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr CreateIconFromResourceEx(byte* bits, uint size, [MarshalAs(UnmanagedType.Bool)] bool icon, uint version, int cx, int cy, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr icon);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(IntPtr menu, uint flags, nuint id, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

    [LibraryImport("user32.dll")]
    private static partial int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr parameters);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(IntPtr menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out POINT point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
}
