using System.Runtime.InteropServices;
using SharpHook;
using SharpHook.Data;

namespace PIX.Float.Desktop;

// Global shortcuts and click-through
public partial class MainWindow
{
    private SimpleGlobalHook? _hook;
    private bool _clickThrough;
    private nint _oldStyle;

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

    // Mouse clicks pass through the mini player to whatever is behind it
    private void SetClickThrough(bool on)
    {
        if (on == _clickThrough) return;
        if (on && !_mini) ToggleMini();
        if (TryGetPlatformHandle() is not { } handle) return;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (on)
                {
                    _oldStyle = GetWindowLongPtrW(handle.Handle, -20);
                    SetWindowLongPtrW(handle.Handle, -20, _oldStyle | 0x80000 | 0x20);
                    SetLayeredWindowAttributes(handle.Handle, 0, 255, 2);
                }
                else SetWindowLongPtrW(handle.Handle, -20, _oldStyle);
            }
            else if (OperatingSystem.IsMacOS())
                objc_msgSend(handle.Handle, sel_registerName("setIgnoresMouseEvents:"), (byte)(on ? 1 : 0));
            else
            {
                var display = XOpenDisplay(0);
                if (display == 0) return;
                // An empty input shape lets every click through; no mask restores it
                if (on) XShapeCombineRectangles(display, handle.Handle, 2, 0, 0, 0, 0, 0, 0);
                else XShapeCombineMask(display, handle.Handle, 2, 0, 0, 0, 0);
                XFlush(display);
                XCloseDisplay(display);
            }
            _clickThrough = on;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            StatusText.Text = "Click-through is not available on this system.";
        }
    }

    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("/usr/lib/libobjc.A.dylib")] private static extern nint sel_registerName(string name);
    [DllImport("/usr/lib/libobjc.A.dylib")] private static extern void objc_msgSend(nint target, nint selector, byte value);
    [DllImport("libX11.so.6")] private static extern nint XOpenDisplay(nint name);
    [DllImport("libX11.so.6")] private static extern int XFlush(nint display);
    [DllImport("libX11.so.6")] private static extern int XCloseDisplay(nint display);
    [DllImport("libXext.so.6")] private static extern void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, nint rectangles, int count, int operation, int ordering);
    [DllImport("libXext.so.6")] private static extern void XShapeCombineMask(nint display, nint window, int kind, int x, int y, nint mask, int operation);
}
