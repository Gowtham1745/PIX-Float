using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Global Ctrl+Alt+H quick hide: pauses, mutes and hides PIX Float from any app.
public partial class MainWindow
{
    private const int QuickHideHotKeyId = 0x5049;
    private const int WmHotKey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkH = 0x48;
    private const int ErrorHotKeyAlreadyRegistered = 1409;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private IntPtr _quickHideHwnd;
    private HwndSource? _quickHideSource;
    private bool _quickHideRegistered;
    private bool _isQuickHidden;
    private bool _quickHideWasMinimized;
    private bool _quickHideWasLocalMuted;
    private bool _quickHideHidYouTube;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _quickHideHwnd = new WindowInteropHelper(this).Handle;
        if (_quickHideHwnd == IntPtr.Zero) return;

        _quickHideSource = HwndSource.FromHwnd(_quickHideHwnd);
        _quickHideSource?.AddHook(QuickHideWndProc);

        if (RegisterHotKey(_quickHideHwnd, QuickHideHotKeyId, ModControl | ModAlt | ModNoRepeat, VkH))
        {
            _quickHideRegistered = true;
        }
        else
        {
            var error = Marshal.GetLastWin32Error();
            var message = error == ErrorHotKeyAlreadyRegistered
                ? "Could not register the quick hide shortcut (Ctrl+Alt+H) because another app is already using it.\n\nPIX Float will continue working normally without this shortcut."
                : $"Could not register the quick hide shortcut (Ctrl+Alt+H) (Windows error {error}).\n\nPIX Float will continue working normally without this shortcut.";

            Dispatcher.BeginInvoke(() =>
                MessageBox.Show(this, message, "PIX Float — Quick Hide", MessageBoxButton.OK, MessageBoxImage.Information));
        }

        InitGlobalKeys(_quickHideHwnd);
        InitClickThrough(_quickHideHwnd);
        InitCornerSnap(_quickHideHwnd);
        InitTrayIcon(_quickHideHwnd);
    }

    protected override void OnClosed(EventArgs e)
    {
        SaveLocalResumePosition();
        SaveAppSettings();
        DisposeTrayIcon();
        DisposeCornerSnap();
        DisposeClickThrough(_quickHideHwnd);
        DisposeGlobalKeys(_quickHideHwnd);
        _quickHideSource?.RemoveHook(QuickHideWndProc);
        _quickHideSource = null;

        if (_quickHideRegistered && _quickHideHwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_quickHideHwnd, QuickHideHotKeyId);
            _quickHideRegistered = false;
        }

        base.OnClosed(e);
    }

    private IntPtr QuickHideWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotKey && wParam.ToInt32() == QuickHideHotKeyId)
        {
            ToggleQuickHide();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void ToggleQuickHide()
    {
        if (_isQuickHidden)
            ExitQuickHide();
        else
            EnterQuickHide();
    }

    private void EnterQuickHide()
    {
        DisableClickThrough();
        _isQuickHidden = true;
        _quickHideWasMinimized = WindowState == WindowState.Minimized;
        _quickHideWasLocalMuted = _isMuted;

        if (VideoPlayer.Source != null)
        {
            VideoPlayer.IsMuted = true;
            VideoPlayer.Pause();
            _isPlaying = false;
            UpdatePlayPauseButton();
        }

        if (_youTube != null && _youTube.IsVisible)
        {
            _quickHideHidYouTube = true;
            _ = _youTube.EnterQuickHideAsync();
        }
        else
        {
            _quickHideHidYouTube = false;
        }

        Hide();
    }

    private void ExitQuickHide()
    {
        _isQuickHidden = false;

        if (VideoPlayer.Source != null)
        {
            VideoPlayer.IsMuted = _quickHideWasLocalMuted;
        }

        if (_quickHideHidYouTube && _youTube != null)
        {
            _quickHideHidYouTube = false;
            _ = _youTube.ExitQuickHideAsync();
        }

        Show();

        if (_quickHideWasMinimized)
        {
            _quickHideWasMinimized = false;
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    // Prevents a local video that finishes loading while hidden from unmuting or playing.
    private void EnforceQuickHideOnLocalMedia()
    {
        if (!_isQuickHidden) return;

        VideoPlayer.IsMuted = true;
        VideoPlayer.Pause();
        _isPlaying = false;
        UpdatePlayPauseButton();
    }
}
