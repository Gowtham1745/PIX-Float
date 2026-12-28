using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PIX.Float;

/// <summary>
/// Small Windows API helpers for the frosted-glass background and custom title bar.
/// </summary>
internal static class WindowGlass
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmSystemBackdropType = 38;
    private const int BackdropAcrylic = 3;
    private const int GwlStyle = -16;
    private const int WsSysMenu = 0x80000;
    private const uint SwpRefreshFrame = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>Turns on acrylic blur. Returns false if this Windows version cannot do it.</summary>
    public static bool TryEnableAcrylic(Window window)
    {
        // The system backdrop needs Windows 11 22H2 or newer
        if (Environment.OSVersion.Version.Build < 22621) return false;

        var hwnd = new WindowInteropHelper(window).Handle;
        var dark = 1;
        DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref dark, sizeof(int));

        var backdrop = BackdropAcrylic;
        if (DwmSetWindowAttribute(hwnd, DwmSystemBackdropType, ref backdrop, sizeof(int)) != 0) return false;

        if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } target)
        {
            target.BackgroundColor = Colors.Transparent;
        }

        window.Background = Brushes.Transparent;
        return true;
    }

    /// <summary>Removes the Windows caption buttons so only the app's own buttons show.</summary>
    public static void RemoveSystemButtons(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        SetWindowLong(hwnd, GwlStyle, GetWindowLong(hwnd, GwlStyle) & ~WsSysMenu);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpRefreshFrame);
    }
}
