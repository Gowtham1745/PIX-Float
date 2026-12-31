using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LibVLCSharp.Shared;

namespace PIX.Float.Desktop;

// Local media player: playback, resume, subtitles and settings
public partial class MainWindow : Window
{
    private static readonly double[] Speeds = [0.5, 0.75, 1, 1.25, 1.5, 1.75, 2];

    private readonly Settings _settings = Settings.Load();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private LibVLC? _libVlc;
    private MediaPlayer? _player;
    private VideoSurface? _surface;
    private string? _path;
    private List<SubtitleCue> _subtitles = new();
    private bool _subtitlesVisible = true;
    private bool _updatingTimeline, _seeking, _needsSetup;
    private DateTime _lastSave = DateTime.UtcNow;

    public MainWindow()
    {
        InitializeComponent();

        Width = Math.Max(MinWidth, _settings.Width);
        Height = Math.Max(MinHeight, _settings.Height);
        VolumeSlider.Value = _settings.Volume;
        FadeSlider.Value = _settings.Fade;
        TopmostBox.IsChecked = _settings.AlwaysOnTop;
        foreach (var speed in Speeds) SpeedBox.Items.Add($"{speed.ToString(System.Globalization.CultureInfo.InvariantCulture)}x");
        SpeedBox.SelectedIndex = 2;
        QueueList.ItemsSource = _queue;

        Timeline.AddHandler(PointerPressedEvent, (_, _) => _seeking = true, RoutingStrategies.Tunnel, true);
        Timeline.AddHandler(PointerReleasedEvent, (_, _) => _seeking = false, RoutingStrategies.Tunnel, true);
        Timeline.AddHandler(PointerCaptureLostEvent, (_, _) => _seeking = false, RoutingStrategies.Direct | RoutingStrategies.Bubble, true);

        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, OnDrop);
        VideoArea.PointerPressed += (_, e) =>
        {
            // Buttons and the resize grip handle their own clicks
            if (e.Source != VideoArea && e.Source != VideoImage && e.Source != FadeOverlay) return;
            if (!e.GetCurrentPoint(VideoArea).Properties.IsLeftButtonPressed) return;
            // A click does nothing. The mini player can be dragged while the controls are on.
            if (_mini && _controlsOn) BeginMoveDrag(e);
        };

        SetupWindowFeatures();

        _timer.Tick += (_, _) => Tick();
        Opened += (_, _) =>
        {
            StartEngine();
            OpenFromCommandLine();
        };
        Closing += (_, _) => SaveState();
        Closed += (_, _) => StopEngine();
    }

    private void StartEngine()
    {
        try
        {
            Core.Initialize();
            // Subtitles are drawn by PIX Float, so VLC must not load the .srt itself
            _libVlc = new LibVLC("--no-sub-autodetect-file");
            _player = new MediaPlayer(_libVlc);
            // VLC raises events on its own thread
            _player.EncounteredError += (_, _) => Dispatcher.UIThread.Post(() => { StatusText.Text = "Cannot play this file."; SetControls(true); });
            _player.EndReached += (_, _) => Dispatcher.UIThread.Post(OnEnded);
            _surface = new VideoSurface(VideoImage);
            _surface.Attach(_player);
            _timer.Start();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Video engine failed: " + ex.Message;
        }
    }

    private void StopEngine()
    {
        _timer.Stop();
        _player?.Stop();
        _player?.Dispose();
        _surface?.Dispose();
        _libVlc?.Dispose();
        _player = null;
        _libVlc = null;
    }

    private void SaveState()
    {
        SaveResume();
        _settings.Volume = VolumeSlider.Value;
        _settings.Fade = FadeSlider.Value;
        _settings.AlwaysOnTop = TopmostBox.IsChecked == true;
        if (_mini)
        {
            _settings.Width = _normalSize.Width;
            _settings.Height = _normalSize.Height;
        }
        else if (WindowState == WindowState.Normal)
        {
            _settings.Width = ClientSize.Width;
            _settings.Height = ClientSize.Height;
        }
        _settings.Save();
    }

    private void SaveResume()
    {
        if (_player == null || _path == null || _needsSetup || _player.Length <= 0) return;
        if (_player.State is not (VLCState.Playing or VLCState.Paused)) return;
        ResumeStore.Save(ResumeStore.LocalKey(_path), _player.Time / 1000.0, _player.Length / 1000.0);
    }

    private void Load(string path)
    {
        if (_libVlc == null || _player == null) return;
        if (!File.Exists(path)) { StatusText.Text = "File not found: " + path; return; }

        SaveResume();
        _path = path;
        _needsSetup = true;
        StatusText.Text = Path.GetFileName(path);
        LoadSubtitles(Path.ChangeExtension(path, ".srt"));
        ApplyControls();

        using var media = new Media(_libVlc, new Uri(path));
        _player.Play(media);
    }

    private void Tick()
    {
        if (_player == null) return;
        PlayButton.Content = _player.IsPlaying ? "Pause" : "Play";
        var length = _player.Length;
        if (_path == null || length <= 0 || _player.State is not (VLCState.Playing or VLCState.Paused)) return;

        // Volume, speed and resume only take effect once playback has started
        if (_needsSetup)
        {
            _needsSetup = false;
            ApplyAudio();
            _player.SetRate((float)Speeds[Math.Max(0, SpeedBox.SelectedIndex)]);
            var resume = ResumeStore.Get(ResumeStore.LocalKey(_path));
            if (resume >= 5 && resume < length / 1000.0 - 10) { _player.Time = (long)(resume * 1000); return; }
        }

        var position = _player.Time / 1000.0;
        _updatingTimeline = true;
        Timeline.Maximum = length / 1000.0;
        if (!_seeking) Timeline.Value = position;
        _updatingTimeline = false;
        CurrentText.Text = Format(position);
        TotalText.Text = Format(length / 1000.0);
        ShowSubtitle(position);

        if (DateTime.UtcNow - _lastSave > TimeSpan.FromSeconds(5))
        {
            _lastSave = DateTime.UtcNow;
            SaveResume();
        }
    }

    private static string Format(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}" : $"{t.Minutes:D2}:{t.Seconds:D2}";
    }

    private void OnEnded()
    {
        if (_player == null || _player.State != VLCState.Ended || _path == null) return;
        ResumeStore.Clear(ResumeStore.LocalKey(_path));
        PlayNext();
    }

    private void TogglePlayPause()
    {
        if (_player == null || _path == null) return;
        if (_player.State is VLCState.Ended or VLCState.Stopped or VLCState.Error) Load(_path);
        else _player.SetPause(_player.IsPlaying);
    }

    private void Stop()
    {
        if (_player == null) return;
        SaveResume();
        _player.Stop();
        _surface?.Clear();
        _updatingTimeline = true;
        Timeline.Value = 0;
        _updatingTimeline = false;
        CurrentText.Text = "00:00";
        SubtitleBorder.IsVisible = false;
    }

    private void Seek(double seconds)
    {
        if (_player == null || _player.Length <= 0) return;
        _player.Time = (long)(Math.Clamp(seconds, 0, _player.Length / 1000.0) * 1000);
    }

    private void Skip(double seconds)
    {
        if (_player != null) Seek(_player.Time / 1000.0 + seconds);
    }

    private void ApplyAudio()
    {
        if (_player == null) return;
        _player.Volume = (int)VolumeSlider.Value;
        _player.Mute = MuteButton.IsChecked == true;
    }

    private void LoadSubtitles(string path)
    {
        _subtitles = new();
        SubtitleBorder.IsVisible = false;
        try
        {
            if (File.Exists(path)) _subtitles = Subtitles.Load(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Cannot read the subtitle file.";
        }
        _subtitlesVisible = true;
    }

    private void ShowSubtitle(double position)
    {
        var cue = _subtitlesVisible ? _subtitles.FirstOrDefault(c => position >= c.Start && position <= c.End) : null;
        if (cue != null) SubtitleText.Text = cue.Text;
        SubtitleBorder.IsVisible = cue != null;
    }

    private async Task<List<string>> PickFiles(string title, bool multiple)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, AllowMultiple = multiple });
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }

    private async void Open_Click(object? sender, RoutedEventArgs e) => OpenFiles(await PickFiles("Open media", true));

    private async void Subtitle_Click(object? sender, RoutedEventArgs e)
    {
        if (_subtitles.Count > 0) { _subtitlesVisible = !_subtitlesVisible; return; }
        var files = await PickFiles("Select subtitle file (.srt)", false);
        if (files.Count > 0) LoadSubtitles(files[0]);
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().Where(File.Exists).ToList();
        if (files != null) OpenFiles(files);
        e.Handled = true;
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (e.Source is ListBox or ListBoxItem or ComboBox or ComboBoxItem) return;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);

        if (OnWindowKey(e.Key, ctrl, e.KeyModifiers.HasFlag(KeyModifiers.Alt))) { e.Handled = true; return; }

        if (ctrl && e.Key == Key.O) Open_Click(this, new RoutedEventArgs());
        else if (e.Key == Key.Space) TogglePlayPause();
        else if (e.Key == Key.Left) Skip(-10);
        else if (e.Key == Key.Right) Skip(10);
        else if (e.Key == Key.Up && ctrl) FadeSlider.Value += 5;
        else if (e.Key == Key.Down && ctrl) FadeSlider.Value -= 5;
        else if (e.Key == Key.Up) VolumeSlider.Value += 5;
        else if (e.Key == Key.Down) VolumeSlider.Value -= 5;
        else if (e.Key == Key.M) MuteButton.IsChecked = MuteButton.IsChecked != true;
        else return;

        e.Handled = true;
    }

    private void PlayPause_Click(object? sender, RoutedEventArgs e) => TogglePlayPause();
    private void Stop_Click(object? sender, RoutedEventArgs e) => Stop();
    private void Back_Click(object? sender, RoutedEventArgs e) => Skip(-10);
    private void Forward_Click(object? sender, RoutedEventArgs e) => Skip(10);
    private void Mute_Changed(object? sender, RoutedEventArgs e) => ApplyAudio();
    private void Volume_Changed(object? sender, RangeBaseValueChangedEventArgs e) => ApplyAudio();
    private void Topmost_Changed(object? sender, RoutedEventArgs e) => Topmost = TopmostBox.IsChecked == true;
    private void Speed_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (SpeedBox.SelectedIndex >= 0) _player?.SetRate((float)Speeds[SpeedBox.SelectedIndex]);
    }

    private void Fade_Changed(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (FadeOverlay != null) ApplyFade();
    }

    private void Timeline_Changed(object? sender, RangeBaseValueChangedEventArgs e)
    {
        // Seek only for user changes, not when the timer moves the slider
        if (!_updatingTimeline) Seek(e.NewValue);
    }
}
