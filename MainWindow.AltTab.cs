using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Mini player stays out of Alt+Tab and the taskbar, so switching apps only cycles through work windows.
public partial class MainWindow
{
    private const int WsExToolWindow = 0x00000080;
    private const int WsExAppWindow = 0x00040000;
    private bool _pinnedBeforeMini;

    internal void SetHiddenFromAltTab(bool hidden)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == System.IntPtr.Zero) return;

        ShowInTaskbar = !hidden;   // set first: WPF rewrites window styles when this changes

        var style = CtGetWindowLong(hwnd, GwlExStyle);
        style = hidden ? (style | WsExToolWindow) & ~WsExAppWindow : style & ~WsExToolWindow;
        CtSetWindowLong(hwnd, GwlExStyle, style);
    }
}
