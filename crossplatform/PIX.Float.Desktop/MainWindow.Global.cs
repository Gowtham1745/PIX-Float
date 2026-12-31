using System.Runtime.InteropServices;
using Avalonia;
using SharpHook;
using SharpHook.Data;

namespace PIX.Float.Desktop;

// Global shortcuts and click-through
public partial class MainWindow
{
    private SimpleGlobalHook? _hook;
    private bool _clickThrough;
    private nint _oldStyle;

    private enum InputMode { All, ButtonOnly, None }
    private const double CornerSize = 48;
    private readonly Avalonia.Threading.DispatcherTimer _passTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private InputMode _input = InputMode.All;
    private PixelRect _shaped;

    private bool GlobalKeysWork => _hook?.IsRunning == true;

    // Needs Accessibility permission on macOS. Native Wayland windows do not send keys here.
    private async void StartGlobalKeys()
    {
        try
        {
            _hook = new SimpleGlobalHook();
            _hook.KeyPressed += (_, e) =>
            {
                var mask = e.RawEvent.Mask;
                if ((mask & EventMask.Ctrl) == EventMask.None || (mask & EventMask.Alt) == EventMask.None) return;
                var key = e.Data.KeyCode;
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (key == KeyCode.VcH) ToggleHidden();
                    else if (key == KeyCode.VcT) SetClickThrough(!_clickThrough);
                });
            };
            await _hook.RunAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Global shortcuts unavailable: " + ex.Message);
        }
    }

    private void ToggleHidden()
    {
        if (!IsVisible || WindowState == Avalonia.Controls.WindowState.Minimized) Restore();
        else QuickHide();
    }

    // Manual click-through (Ctrl+Alt+T): every click goes to the app behind
    private void SetClickThrough(bool on)
    {
        if (on == _clickThrough) return;
        if (on && !_mini) ToggleMini();
        _clickThrough = on;
        ApplyInput();
    }

    // A mini player with controls off passes every click through except those on the corner button
    private void ApplyInput()
    {
        if (TryGetPlatformHandle() is not { } handle) return;
        var passive = _mini && !_controlsOn && _path != null;
        var wanted = _clickThrough ? InputMode.None : passive ? InputMode.ButtonOnly : InputMode.All;
        try
        {
            if (OperatingSystem.IsLinux()) ShapeInput(handle.Handle, wanted);
            else
            {
                // These systems can only switch the whole window, so follow the pointer
                var ignore = wanted == InputMode.None || (wanted == InputMode.ButtonOnly && !PointerOnButton(handle.Handle));
                var mode = ignore ? InputMode.None : InputMode.All;
                if (mode == _input) return;
                if (OperatingSystem.IsMacOS())
                    objc_msgSend(handle.Handle, sel_registerName("setIgnoresMouseEvents:"), (byte)(ignore ? 1 : 0));
                else if (ignore)
                {
                    _oldStyle = GetWindowLongPtrW(handle.Handle, -20);
                    SetWindowLongPtrW(handle.Handle, -20, _oldStyle | 0x80000 | 0x20);
                    SetLayeredWindowAttributes(handle.Handle, 0, 255, 2);
                }
                else SetWindowLongPtrW(handle.Handle, -20, _oldStyle);
                _input = mode;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            StatusText.Text = "Click-through is not available on this system.";
        }
    }

    private void ShapeInput(nint window, InputMode mode)
    {
        var size = (int)Math.Ceiling(CornerSize * RenderScaling);
        var corner = new PixelRect(0, (int)(ClientSize.Height * RenderScaling) - size, size, size);
        if (mode == _input && (mode != InputMode.ButtonOnly || corner == _shaped)) return;

        var display = XOpenDisplay(0);
        if (display == 0) return;
        // Kind 2 is the input shape. An empty shape lets every click through; no mask restores it.
        if (mode == InputMode.All) XShapeCombineMask(display, window, 2, 0, 0, 0, 0);
        else
        {
            var rect = new XRectangle { X = 0, Y = (short)corner.Y, Width = (ushort)size, Height = (ushort)size };
            XShapeCombineRectangles(display, window, 2, 0, 0, ref rect, mode == InputMode.ButtonOnly ? 1 : 0, 0, 0);
        }
        XFlush(display);
        XCloseDisplay(display);
        _input = mode;
        _shaped = corner;
    }

    private bool PointerOnButton(nint window)
    {
        double x, fromBottom;
        if (OperatingSystem.IsMacOS())
        {
            // Window coordinates on macOS start at the bottom left
            var point = objc_msgSend_point(window, sel_registerName("mouseLocationOutsideOfEventStream"));
            x = point.X;
            fromBottom = point.Y;
        }
        else
        {
            if (!GetCursorPos(out var cursor)) return false;
            var origin = this.PointToScreen(new Point(0, ClientSize.Height));
            x = (cursor.X - origin.X) / RenderScaling;
            fromBottom = (origin.Y - cursor.Y) / RenderScaling;
        }
        return x >= 0 && x <= CornerSize && fromBottom >= 0 && fromBottom <= CornerSize;
    }

    // Removes the Dock icon and the Cmd+Tab entry while the mini player is showing
    private static void SetMacAccessory(bool accessory)
    {
        if (!OperatingSystem.IsMacOS()) return;
        var app = objc_msgSend_get(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
        objc_msgSend_long(app, sel_registerName("setActivationPolicy:"), accessory ? 1 : 0);
    }

    [StructLayout(LayoutKind.Sequential)] private struct XRectangle { public short X, Y; public ushort Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct MacPoint { public double X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct WinPoint { public int X, Y; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out WinPoint point);
    [DllImport("/usr/lib/libobjc.A.dylib")] private static extern nint objc_getClass(string name);
    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static extern nint objc_msgSend_get(nint target, nint selector);
    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static extern void objc_msgSend_long(nint target, nint selector, nint value);
    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")] private static extern MacPoint objc_msgSend_point(nint target, nint selector);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("/usr/lib/libobjc.A.dylib")] private static extern nint sel_registerName(string name);
    [DllImport("/usr/lib/libobjc.A.dylib")] private static extern void objc_msgSend(nint target, nint selector, byte value);
    [DllImport("libX11.so.6")] private static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] private static extern int XFlush(nint display);
    [DllImport("libX11.so.6")] private static extern int XCloseDisplay(nint display);
    [DllImport("libXext.so.6")] private static extern void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, ref XRectangle rectangles, int count, int operation, int ordering);
    [DllImport("libXext.so.6")] private static extern void XShapeCombineMask(nint display, nint window, int kind, int x, int y, nint mask, int operation);
}
