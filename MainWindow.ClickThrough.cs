using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Click-through mode for local video (Ctrl+Alt+T). Always resets on quick hide, media close, YouTube switch, or restart.
public partial class MainWindow
{
    private const int ClickThroughHotKeyId = 0x5201;
    private const uint CtVkT = 0x54;
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int CtGetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int CtSetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private HwndSource? _clickThroughSource;
    private bool _clickThroughRegistered;
    private bool _isClickThrough;

    private void InitClickThrough(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        _clickThroughSource = HwndSource.FromHwnd(hwnd);
        _clickThroughSource?.AddHook(ClickThroughWndProc);

        if (RegisterHotKey(hwnd, ClickThroughHotKeyId, ModControl | ModAlt | ModNoRepeat, CtVkT))
        {
            _clickThroughRegistered = true;
        }
        else
        {
            Dispatcher.BeginInvoke(() =>
                MessageBox.Show(this,
                    "Could not register Ctrl+Alt+T for click-through mode because another app is already using it.",
                    "PIX Float — Click-Through", MessageBoxButton.OK, MessageBoxImage.Information));
        }
    }

    private void DisposeClickThrough(IntPtr hwnd)
    {
        DisableClickThrough();
        _clickThroughSource?.RemoveHook(ClickThroughWndProc);
        _clickThroughSource = null;

        if (_clickThroughRegistered && hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(hwnd, ClickThroughHotKeyId);
            _clickThroughRegistered = false;
        }
    }

    private IntPtr ClickThroughWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotKey && wParam.ToInt32() == ClickThroughHotKeyId)
        {
            ToggleClickThrough();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void ToggleClickThrough()
    {
        if (_isQuickHidden) return;

        if (_isClickThrough)
        {
            DisableClickThrough();
            return;
        }

        // Local video only
        if (VideoPlayer.Source == null || (_youTube != null && _youTube.IsVisible)) return;

        SetClickThrough(true);
    }

    private void DisableClickThrough()
    {
        if (!_isClickThrough) return;
        SetClickThrough(false);
    }

    private void SetClickThrough(bool enable)
    {
        if (_quickHideHwnd == IntPtr.Zero) return;

        var style = CtGetWindowLong(_quickHideHwnd, GwlExStyle);
        if (enable)
            CtSetWindowLong(_quickHideHwnd, GwlExStyle, style | WsExLayered | WsExTransparent);
        else
            CtSetWindowLong(_quickHideHwnd, GwlExStyle, style & ~WsExTransparent);

        _isClickThrough = enable;
    }
}
