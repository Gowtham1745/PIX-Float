using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace PIX.Float;

// Mini player with controls off: clicks go to the app behind, except on the corner button.
// A click-through window receives no mouse events, so the pointer position has to be checked on a timer.
public partial class MainWindow
{
    private const double CornerHitSize = 48;   // the button (28) plus its margin (10) on each side
    private DispatcherTimer? _passTimer;
    private Brush? _backgroundBeforeMini;

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (_passTimer != null) return;

        _passTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _passTimer.Tick += (_, _) => UpdatePassThrough();
        _passTimer.Start();
        Closed += (_, _) => _passTimer.Stop();
    }

    private void UpdatePassThrough()
    {
        if (_quickHideHwnd == IntPtr.Zero || !IsVisible || WindowState == WindowState.Minimized) return;

        var passive = _youTube is { IsVisible: true }
            ? _youTube.IsPassiveMini
            : IsFloatingMode && !_controlsOn && VideoPlayer.Source != null;

        if (passive && GetCursorPos(out var cursor))
        {
            var p = PointFromScreen(new Point(cursor.X, cursor.Y));
            var onButton = p.X >= 0 && p.X <= CornerHitSize && p.Y <= ActualHeight && p.Y >= ActualHeight - CornerHitSize;
            passive = !onButton;
        }

        var wanted = passive || _isClickThrough;   // Ctrl+Alt+T still passes everything through
        var style = CtGetWindowLong(_quickHideHwnd, GwlExStyle);
        if (wanted == ((style & WsExTransparent) != 0)) return;

        CtSetWindowLong(_quickHideHwnd, GwlExStyle,
            wanted ? style | WsExLayered | WsExTransparent : style & ~WsExTransparent);
    }
}
