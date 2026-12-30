using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Snaps the window to the nearest screen edge or corner after dragging in normal or mini mode.
public partial class MainWindow
{
    private const int WmExitSizeMove = 0x0232;
    private const uint MonitorDefaultToNearest = 2;
    private const double SnapThresholdDip = 36;

    [StructLayout(LayoutKind.Sequential)]
    private struct SnapRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public SnapRect rcMonitor;
        public SnapRect rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    private HwndSource? _snapSource;

    private void InitCornerSnap(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        _snapSource = HwndSource.FromHwnd(hwnd);
        _snapSource?.AddHook(CornerSnapWndProc);
    }

    private void DisposeCornerSnap()
    {
        _snapSource?.RemoveHook(CornerSnapWndProc);
        _snapSource = null;
    }

    private IntPtr CornerSnapWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmExitSizeMove)
        {
            TrySnapToCorner(hwnd);
        }
        return IntPtr.Zero;
    }

    private void TrySnapToCorner(IntPtr hwnd)
    {
        if (_isFullScreen || _isQuickHidden || WindowState != WindowState.Normal) return;

        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return;

        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;

        var src = PresentationSource.FromVisual(this);
        var fromDevice = src?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
        var topLeft = fromDevice.Transform(new Point(info.rcWork.Left, info.rcWork.Top));
        var bottomRight = fromDevice.Transform(new Point(info.rcWork.Right, info.rcWork.Bottom));

        var workLeft = topLeft.X;
        var workTop = topLeft.Y;
        var workRight = bottomRight.X;
        var workBottom = bottomRight.Y;

        var w = ActualWidth > 0 ? ActualWidth : Width;
        var h = ActualHeight > 0 ? ActualHeight : Height;

        var newLeft = Left;
        var newTop = Top;

        if (Math.Abs(Left - workLeft) <= SnapThresholdDip)
            newLeft = workLeft;
        else if (Math.Abs((Left + w) - workRight) <= SnapThresholdDip)
            newLeft = workRight - w;

        if (Math.Abs(Top - workTop) <= SnapThresholdDip)
            newTop = workTop;
        else if (Math.Abs((Top + h) - workBottom) <= SnapThresholdDip)
            newTop = workBottom - h;

        if (Math.Abs(newLeft - Left) > 0.5) Left = newLeft;
        if (Math.Abs(newTop - Top) > 0.5) Top = newTop;
    }
}
