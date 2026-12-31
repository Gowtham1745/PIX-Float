using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LibVLCSharp.Shared;

namespace PIX.Float.Desktop;

// M1 test window: proves that playback and overlays work on each operating system.
public partial class MainWindow : Window
{
    private LibVLC? _libVlc;
    private MediaPlayer? _player;

    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            StartEngine();
            // Run after the video view has its native window
            Avalonia.Threading.Dispatcher.UIThread.Post(PlayFromCommandLine, Avalonia.Threading.DispatcherPriority.Background);
        };
        Closed += (_, _) => StopEngine();
    }

    private void StartEngine()
    {
        try
        {
            Core.Initialize();
            _libVlc = new LibVLC();
            _player = new MediaPlayer(_libVlc);
            _player.EncounteredError += (_, _) =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => StatusText.Text = "Cannot play this file.");
            Video.MediaPlayer = _player;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Video engine failed: " + ex.Message;
        }
    }

    private void StopEngine()
    {
        Video.MediaPlayer = null;
        _player?.Dispose();
        _libVlc?.Dispose();
        _player = null;
        _libVlc = null;
    }

    private async void Open_Click(object? sender, RoutedEventArgs e)
    {
        if (_libVlc == null || _player == null) return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Select media" });
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path != null) Play(path);
    }

    // Used by the automated test: PIX.Float.Desktop <file>
    private void PlayFromCommandLine()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Length < 2 || !File.Exists(args[1])) return;
        FadeSlider.Value = 70;   // makes the fade visible in the screenshot
        Play(Path.GetFullPath(args[1]));
    }

    private void Play(string path)
    {
        if (_libVlc == null || _player == null) return;

        using var media = new Media(_libVlc, new Uri(path));
        StatusText.Text = "";
        _player.Play(media);
    }

    private void PlayPause_Click(object? sender, RoutedEventArgs e) => _player?.Pause();

    private void Topmost_Changed(object? sender, RoutedEventArgs e) => Topmost = TopmostBox.IsChecked == true;

    private void Fade_Changed(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (FadeOverlay != null) FadeOverlay.Opacity = (100 - e.NewValue) / 100;
    }
}
