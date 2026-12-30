using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Pure Win32 system tray icon (Open, Play/Pause, Exit) using Shell_NotifyIconW.
public partial class MainWindow
{
    private const uint NimAdd = 0x00000000;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;

    private const uint TrayCallbackMsg = 0x8101; // WM_APP + 0x101
    private const uint TrayIconId = 0x5401;

    private const int TrayWmLButtonUp = 0x0202;
    private const int TrayWmLButtonDblClk = 0x0203;
    private const int TrayWmRButtonUp = 0x0205;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private const uint TrayCmdOpen = 1;
    private const uint TrayCmdPlayPause = 2;
    private const uint TrayCmdExit = 3;

    private static readonly IntPtr IdiApplication = new(32512);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrayPoint { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string lpszFile, int nIconIndex, IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out TrayPoint lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    private HwndSource? _traySource;
    private NotifyIconData _trayData;
    private bool _trayAdded;
    private bool _trayOwnsIcon;
    private uint _taskbarCreatedMsg;

    private void InitTrayIcon(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        _taskbarCreatedMsg = RegisterWindowMessageW("TaskbarCreated");
        _traySource = HwndSource.FromHwnd(hwnd);
        _traySource?.AddHook(TrayWndProc);

        var icon = LoadTrayIcon();
        _trayData = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = hwnd,
            uID = TrayIconId,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = TrayCallbackMsg,
            hIcon = icon,
            szTip = "PIX Float"
        };

        _trayAdded = Shell_NotifyIconW(NimAdd, ref _trayData);
    }

    private IntPtr LoadTrayIcon()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                var small = new IntPtr[1];
                if (ExtractIconExW(exePath, 0, null, small, 1) > 0 && small[0] != IntPtr.Zero)
                {
                    _trayOwnsIcon = true;
                    return small[0];
                }
            }
        }
        catch
        {
            // Fall back to standard application icon
        }

        _trayOwnsIcon = false;
        return LoadIconW(IntPtr.Zero, IdiApplication);
    }

    private void DisposeTrayIcon()
    {
        _traySource?.RemoveHook(TrayWndProc);
        _traySource = null;

        if (_trayAdded)
        {
            Shell_NotifyIconW(NimDelete, ref _trayData);
            _trayAdded = false;
        }

        if (_trayOwnsIcon && _trayData.hIcon != IntPtr.Zero)
        {
            DestroyIcon(_trayData.hIcon);
            _trayData.hIcon = IntPtr.Zero;
            _trayOwnsIcon = false;
        }
    }

    private IntPtr TrayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_taskbarCreatedMsg != 0 && (uint)msg == _taskbarCreatedMsg)
        {
            if (_trayData.hIcon != IntPtr.Zero)
                _trayAdded = Shell_NotifyIconW(NimAdd, ref _trayData);
            return IntPtr.Zero;
        }

        if ((uint)msg != TrayCallbackMsg) return IntPtr.Zero;

        var mouseMsg = lParam.ToInt32() & 0xFFFF;
        if (mouseMsg is TrayWmLButtonUp or TrayWmLButtonDblClk)
        {
            TrayOpen();
            handled = true;
        }
        else if (mouseMsg == TrayWmRButtonUp)
        {
            ShowTrayMenu(hwnd);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void ShowTrayMenu(IntPtr hwnd)
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        try
        {
            AppendMenuW(menu, MfString, TrayCmdOpen, "Open");
            AppendMenuW(menu, MfString, TrayCmdPlayPause, "Play / Pause");
            AppendMenuW(menu, MfSeparator, 0, null);
            AppendMenuW(menu, MfString, TrayCmdExit, "Exit");

            GetCursorPos(out var pt);
            SetForegroundWindow(hwnd);
            var cmd = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, hwnd, IntPtr.Zero);
            PostMessageW(hwnd, 0, IntPtr.Zero, IntPtr.Zero);

            switch (cmd)
            {
                case TrayCmdOpen:
                    TrayOpen();
                    break;
                case TrayCmdPlayPause:
                    TrayPlayPause();
                    break;
                case TrayCmdExit:
                    Close();
                    break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private void TrayOpen()
    {
        if (_isQuickHidden)
        {
            ExitQuickHide();
            return;
        }

        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void TrayPlayPause()
    {
        if (_isQuickHidden) return;

        if (_youTube != null && _youTube.IsVisible)
            _ = _youTube.TogglePlayPauseAsync();
        else if (VideoPlayer.Source != null)
            PlayPause_Click(this, new RoutedEventArgs());
    }
}
