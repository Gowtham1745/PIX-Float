using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PIX.Float;

// Hosts YouTube inside the main window without changing the local player code
public partial class MainWindow
{
    private YouTubeView? _youTube;
    private System.Windows.Media.Brush? _frameBrush;
    private Thickness _rootMargin;

    private void SetCleanView(bool clean)
    {
        // Hide the welcome screen behind YouTube so it cannot show through
        foreach (UIElement child in RootGrid.Children)
        {
            if (child != _youTube && Grid.GetRow(child) == 1)
            {
                child.Opacity = clean ? 0 : 1;
                child.IsHitTestVisible = !clean;   // hidden buttons must not take clicks
            }
        }

        // Without a title bar, the top of the video must receive clicks instead of acting as a caption
        System.Windows.Shell.WindowChrome.GetWindowChrome(this).CaptionHeight = clean ? 0 : 42;

        if (clean)
        {
            _frameBrush = WindowFrame.Background;
            _rootMargin = RootGrid.Margin;
            WindowFrame.Background = System.Windows.Media.Brushes.Transparent;
            RootGrid.Margin = new Thickness(0);
            TopBar.Visibility = Footer.Visibility = Visibility.Collapsed;
        }
        else if (_frameBrush != null)
        {
            WindowFrame.Background = _frameBrush;
            RootGrid.Margin = _rootMargin;
            TopBar.ClearValue(VisibilityProperty);
            Footer.ClearValue(VisibilityProperty);
            _frameBrush = null;
        }
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        var button = new Button { Content = "YouTube", Width = 84, Height = 30, ToolTip = "YouTube (Ctrl+Y)",
                                  Margin = new Thickness(0, 0, 8, 0), Style = (Style)FindResource("ControlButton") };
        button.Click += (_, _) => OpenYouTube();
        (AlwaysOnTopToggle.Parent as Panel)?.Children.Insert(0, button);

        var command = new RoutedCommand();
        CommandBindings.Add(new CommandBinding(command, (_, _) => OpenYouTube()));
        InputBindings.Add(new KeyBinding(command, Key.Y, ModifierKeys.Control));

        Closed += (_, _) => _youTube?.Shutdown();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _youTube?.IsVisible == true && _youTube.HandleEscape()) e.Handled = true; };

        // Opening a local file leaves YouTube
        PlayerPanel.IsVisibleChanged += (_, _) => { if (PlayerPanel.IsVisible && _youTube?.IsVisible == true) _youTube.Leave(); };
        StateChanged += async (_, _) => { if (WindowState == WindowState.Minimized && _youTube != null) await _youTube.Run("player?.pauseVideo()"); };
    }

    private void OpenYouTube()
    {
        CloseSettingsPanel();
        CloseQueuePanel();
        DisableClickThrough();
        if (VideoPlayer.Source != null) Stop_Click(this, new RoutedEventArgs());

        if (_youTube == null)
        {
            _youTube = new YouTubeView { CleanChanged = SetCleanView };
            Grid.SetRow(_youTube, 1);
            Panel.SetZIndex(_youTube, 5);
            RootGrid.Children.Add(_youTube);
        }
        _youTube.Visibility = Visibility.Visible;
        if (_youTube.IsLoaded) _youTube.ApplyFade();
    }
}
