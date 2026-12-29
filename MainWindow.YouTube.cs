using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PIX.Float;

// Adds the YouTube entry point without changing the local player code
public partial class MainWindow
{
    private YouTubeWindow? _youTube;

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
    }

    private void OpenYouTube()
    {
        if (_isPlaying) PlayPause_Click(this, new RoutedEventArgs()); // pause local media

        if (_youTube == null)
        {
            _youTube = new YouTubeWindow { Owner = null };
            _youTube.Closed += (_, _) => _youTube = null;
            Closed += (_, _) => _youTube?.Close();
            _youTube.Show();
        }
        _youTube.WindowState = WindowState.Normal;
        _youTube.Activate();
    }
}
