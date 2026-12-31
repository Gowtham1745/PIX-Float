using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;

namespace PIX.Float.Desktop;

// Mini player, fullscreen, auto-hiding controls, aspect lock, snapping, tray and quick hide
public partial class MainWindow
{
    private const int SnapDistance = 24;
    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _settle = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private bool _mini;
    private Size _normalSize;
    private TrayIcon? _tray;

    private void SetupWindowFeatures()
    {
        var icon = new WindowIcon(AssetLoader.Open(new Uri("avares://PIX.Float.Desktop/Assets/pix-float-logo.ico")));
        Icon = icon;

        var menu = new NativeMenu();
        void Add(string text, Action action)
        {
            var item = new NativeMenuItem(text);
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Add("Show PIX Float", Restore);
        Add("Play / Pause", TogglePlayPause);
        Add("Mini player", () => { Restore(); ToggleMini(); });
        Add("Click-through on / off", () => { Restore(); SetClickThrough(!_clickThrough); });
        Add("Quit", Close);
        _tray = new TrayIcon { Icon = icon, ToolTipText = "PIX Float", Menu = menu };
        _tray.Clicked += (_, _) => Restore();
        TrayIcon.SetIcons(Application.Current!, new TrayIcons { _tray });
        Closed += (_, _) => { _idle.Stop(); _settle.Stop(); _tray?.Dispose(); _hook?.Dispose(); };
        Opened += (_, _) => StartGlobalKeys();

        _idle.Tick += (_, _) =>
        {
            _idle.Stop();
            if (_player?.IsPlaying != true) return;
            if (WindowState == WindowState.FullScreen && !ControlBar.IsPointerOver) ControlBar.IsVisible = false;
            if (_mini && !MiniBar.IsPointerOver) MiniBar.IsVisible = false;
        };
        AddHandler(PointerMovedEvent, (_, _) => ShowControls(), RoutingStrategies.Tunnel);

        // Wait until a move or resize has finished before adjusting the window
        _settle.Tick += (_, _) => { _settle.Stop(); LockAspect(); SnapToCorner(); };
        PositionChanged += (_, _) => Settle();
        Resized += (_, _) => Settle();

        VideoArea.DoubleTapped += (_, _) => ToggleFullScreen();
    }

    private void Settle()
    {
        _settle.Stop();
        _settle.Start();
    }

    private void ShowControls()
    {
        ControlBar.IsVisible = !_mini;
        MiniBar.IsVisible = _mini;
        _idle.Stop();
        _idle.Start();
    }

    private void ToggleMini()
    {
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        if (_mini) SetClickThrough(false);
        _mini = !_mini;
        if (_mini)
        {
            _normalSize = ClientSize;
            QueueButton.IsChecked = false;
            MinWidth = 240;
            MinHeight = 135;
            Width = 400;
            Height = 225;
            SystemDecorations = SystemDecorations.None;
            Topmost = true;
        }
        else
        {
            SystemDecorations = SystemDecorations.Full;
            Topmost = TopmostBox.IsChecked == true;
            // Linux reports the title bar change late, so restore the size after it
            DispatcherTimer.RunOnce(RestoreNormalSize, TimeSpan.FromMilliseconds(300));
        }
        ShowControls();
        Settle();
    }

    private void RestoreNormalSize()
    {
        if (_mini) return;
        Width = _normalSize.Width;
        Height = _normalSize.Height;
        MinWidth = 640;
        MinHeight = 360;
    }

    private void ToggleFullScreen()
    {
        if (_mini) ToggleMini();
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        ShowControls();
    }

    // The mini player keeps the video's shape, so it has no black bars
    private void LockAspect()
    {
        if (!_mini || VideoImage.Source is not { } source || source.Size.Height <= 0) return;
        var height = Math.Max(MinHeight, ClientSize.Width * source.Size.Height / source.Size.Width);
        if (Math.Abs(height - ClientSize.Height) > 2) Height = height;
    }

    private void SnapToCorner()
    {
        if (!_mini || Screens.ScreenFromWindow(this) is not { } screen) return;
        var area = screen.WorkingArea;
        var width = (int)(ClientSize.Width * screen.Scaling);
        var height = (int)(ClientSize.Height * screen.Scaling);
        var x = Position.X;
        var y = Position.Y;
        if (Math.Abs(x - area.X) < SnapDistance) x = area.X;
        else if (Math.Abs(area.Right - x - width) < SnapDistance) x = area.Right - width;
        if (Math.Abs(y - area.Y) < SnapDistance) y = area.Y;
        else if (Math.Abs(area.Bottom - y - height) < SnapDistance) y = area.Bottom - height;
        if (x != Position.X || y != Position.Y) Position = new PixelPoint(x, y);
    }

    // Linux trays can be missing, so minimise there instead of hiding the window
    private void QuickHide()
    {
        _player?.SetPause(true);
        if (OperatingSystem.IsLinux()) WindowState = WindowState.Minimized;
        else Hide();
    }

    private void Restore()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private bool OnWindowKey(Key key, bool ctrl, bool alt)
    {
        // When the global hook runs it already handles these two
        if (ctrl && alt && key is Key.H or Key.T)
        {
            if (GlobalKeysWork) return true;
            if (key == Key.H) QuickHide();
            else SetClickThrough(!_clickThrough);
        }
        else if (ctrl || alt) return false;
        else if (key == Key.P) ToggleMini();
        else if (key is Key.F or Key.F11) ToggleFullScreen();
        else if (key == Key.Escape && WindowState == WindowState.FullScreen) ToggleFullScreen();
        else if (key == Key.Escape && _mini) ToggleMini();
        else return false;
        return true;
    }

    private void Mini_Click(object? sender, RoutedEventArgs e) => ToggleMini();
    private void FullScreen_Click(object? sender, RoutedEventArgs e) => ToggleFullScreen();
    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
    private void Grip_Pressed(object? sender, PointerPressedEventArgs e) => BeginResizeDrag(WindowEdge.SouthEast, e);
}
