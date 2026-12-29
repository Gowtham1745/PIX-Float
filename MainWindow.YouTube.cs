using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PIX.Float;

// Hosts YouTube inside the main window without changing the local player code
public partial class MainWindow
{
    private YouTubeView? _youTube;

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

        // Opening a local file leaves YouTube
        PlayerPanel.IsVisibleChanged += (_, _) => { if (PlayerPanel.IsVisible && _youTube?.IsVisible == true) _youTube.Leave(); };
        StateChanged += async (_, _) => { if (WindowState == WindowState.Minimized && _youTube != null) await _youTube.Run("player?.pauseVideo()"); };
    }

    private void OpenYouTube()
    {
        if (VideoPlayer.Source != null) Stop_Click(this, new RoutedEventArgs());

        if (_youTube == null)
        {
            _youTube = new YouTubeView();
            Grid.SetRow(_youTube, 1);
            Panel.SetZIndex(_youTube, 5);
            RootGrid.Children.Add(_youTube);
        }
        _youTube.Visibility = Visibility.Visible;
        if (_youTube.IsLoaded) _youTube.ApplyFade();
    }
}
