
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace PIX.Float;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private string? selectedMediaPath;
    private bool isAlwaysOnTop;
    private bool isFloatingMode;
    private bool _isUserSeeking;
    private bool _isTimelineUpdating;   // true while code (not the user) moves the timeline
    private double _desktopWidth = 1100;
    private double _desktopHeight = 700;
    private ResizeMode _savedResizeMode;
    private Brush? _savedFrameBackground;
    private bool _isFullScreen;
    private WindowStyle _savedWindowStyle;
    private WindowState _savedWindowState;
    private bool _savedTopmost;
    private double _volumeBeforeMute = 100;
    private bool _isMuted;

    // Playback state tracking
    private bool _isPlaying;

    // Video dimensions and aspect ratio tracking
    private double _videoWidth;
    private double _videoHeight;
    private bool _isAspectRatioLocked;
    private bool _isResizing; // prevents re-entrancy in SizeChanged

    // Auto-hide timer for playback controls
    private readonly DispatcherTimer _autoHideTimer;
    // Timer to update timeline position as video plays
    private readonly DispatcherTimer _positionUpdateTimer;

    // Suppresses VolumeSlider_ValueChanged during programmatic slider changes (mute/unmute)
    private bool _isProgrammaticVolumeChange;

    // Suppresses FadeSlider_ValueChanged during programmatic slider changes (load / mode switch)
    private bool _isProgrammaticFadeChange;

    // Fade (stealth) percentage, default 100 (fully opaque)
    private int _fadePercent = 100;

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        // Auto-hide timer: hides controls after 3 seconds of no mouse movement
        _autoHideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _autoHideTimer.Tick += AutoHideTimer_Tick;

        // Position update timer: updates timeline as video plays (every 200ms)
        _positionUpdateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _positionUpdateTimer.Tick += PositionUpdateTimer_Tick;

        TimelineSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => _isUserSeeking = true));
        TimelineSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => _isUserSeeking = false));

        SourceInitialized += (_, _) =>
        {
            if (!AllowsTransparency)
            {
                if (WindowGlass.TryEnableAcrylic(this))
                {
                    WindowFrame.Background = (Brush)FindResource("Brush.GlassTint");
                }
            }
            WindowGlass.RemoveSystemButtons(this);
        };

        ShowEmptyState();

        // Initialize fade overlay to default (fully opaque video)
        ApplyFade();
    }

    // ---- Custom title bar ----

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateWindowFrame();
    }

    private void UpdateWindowFrame()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";

        // A maximized custom window hangs slightly off screen, so pad it back in
        WindowFrame.Padding = new Thickness(maximized && !_isFullScreen ? 7 : 0);
    }

    public bool IsAlwaysOnTop
    {
        get => isAlwaysOnTop;
        set
        {
            if (isAlwaysOnTop != value)
            {
                isAlwaysOnTop = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsFloatingMode
    {
        get => isFloatingMode;
        set
        {
            if (isFloatingMode != value)
            {
                isFloatingMode = value;
                OnPropertyChanged();
                UpdateModeButtonContent();
            }
        }
    }

    private void UpdateModeButtonContent()
    {
        ModeToggle.Content = IsFloatingMode ? "Desktop" : "Switch to Floating Mode";
        AlwaysOnTopToggle.Content = IsFloatingMode ? "📌" : "Always on top";
    }

    private void ModeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
        }

        if (!IsFloatingMode)
        {
            _desktopWidth = ActualWidth;
            _desktopHeight = ActualHeight;
        }

        IsFloatingMode = !IsFloatingMode;
        ModeToggle.IsChecked = IsFloatingMode;

        if (IsFloatingMode)
        {
            ApplyFloatingSize();
        }
        else
        {
            Width = _desktopWidth;
            Height = _desktopHeight;
        }

        // Reapply fade opacity for the new layout
        if (VideoPlayer.Source != null)
        {
            ApplyFade();
        }
    }

    private void ApplyFloatingSize()
    {
        var size = CalculateFloatingSize();
        Width = size.Width;
        Height = size.Height;
    }

    /// <summary>
    /// Space taken by the title bar, top bar and margins around the video.
    /// </summary>
    private Size GetChromeSize()
    {
        UpdateLayout();
        return new Size(
            Math.Max(0, ActualWidth - VideoContainer.ActualWidth),
            Math.Max(0, ActualHeight - VideoContainer.ActualHeight));
    }

    /// <summary>
    /// Calculates the floating window size so the video area matches the video's shape.
    /// </summary>
    private Size CalculateFloatingSize()
    {
        if (_videoWidth <= 0 || _videoHeight <= 0 || PlayerPanel.Visibility != Visibility.Visible)
        {
            return new Size(400, 320);
        }

        var aspectRatio = _videoWidth / _videoHeight;
        var chrome = GetChromeSize();

        // Fit inside a 480 x 420 box, then grow if the window would be too narrow
        var contentWidth = Math.Min(480, 420 * aspectRatio);
        contentWidth = Math.Max(contentWidth, MinWidth - chrome.Width);
        var contentHeight = contentWidth / aspectRatio;

        var maxHeight = SystemParameters.WorkArea.Height * 0.85 - chrome.Height;
        if (contentHeight > maxHeight)
        {
            contentHeight = maxHeight;
            contentWidth = contentHeight * aspectRatio;
        }

        return new Size(
            Math.Max(MinWidth, contentWidth + chrome.Width),
            Math.Max(MinHeight, contentHeight + chrome.Height));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // ---- State management ----

    private void ShowEmptyState()
    {
        EmptyStatePanel.Visibility = Visibility.Visible;
        PlayerPanel.Visibility = Visibility.Collapsed;
        VideoPlayer.Visibility = Visibility.Collapsed;
        ControlBar.Visibility = Visibility.Collapsed;
        CenterPlayOverlay.Visibility = Visibility.Collapsed;
        _autoHideTimer.Stop();
        _positionUpdateTimer.Stop();
        _isPlaying = false;
    }

    private void ShowPlayerState()
    {
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        PlayerPanel.Visibility = Visibility.Visible;
        VideoPlayer.Visibility = Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        CenterPlayOverlay.Visibility = Visibility.Collapsed;
        ShowControls();
        _positionUpdateTimer.Start();
        UpdatePlayPauseButton();
    }

    // ---- Playback ----

    private void OpenVideo_Click(object sender, RoutedEventArgs e)
    {
        OpenMedia("Video files|*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv|All files|*.*");
    }

    private void OpenAudio_Click(object sender, RoutedEventArgs e)
    {
        OpenMedia("Audio files|*.mp3;*.wav;*.wma;*.m4a;*.aac;*.flac;*.ogg|All files|*.*");
    }

    private void SelectVideo_Click(object sender, RoutedEventArgs e)
    {
        OpenMedia("Video files|*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv|All files|*.*");
    }

    private void OpenMedia(string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select media for PIX Float",
            Filter = filter,
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            selectedMediaPath = dialog.FileName;

            try
            {
                ResetTimeline();
                _videoWidth = 0;
                _videoHeight = 0;
                ApplyVolume();
                VideoPlayer.Source = new Uri(selectedMediaPath);
                SelectedFileText.Text = Path.GetFileName(selectedMediaPath);
                VideoPlayer.Play();
                _isPlaying = true;
                ShowPlayerState();
            }
            catch (Exception ex)
            {
                ShowErrorState($"Unable to load media: {ex.Message}");
            }
        }
    }

    private void ShowErrorState(string message)
    {
        CloseMedia();
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void CloseMedia()
    {
        ExitFullScreen();
        VideoPlayer.Close();
        VideoPlayer.Source = null;
        ResetTimeline();
        ShowEmptyState();
    }

    private void ResetTimeline()
    {
        _isUserSeeking = false;
        SetTimeline(0);
        TotalTimeText.Text = "0:00";
    }

    private void SetTimeline(double seconds)
    {
        _isTimelineUpdating = true;
        TimelineSlider.Value = seconds;
        _isTimelineUpdating = false;
        CurrentTimeText.Text = FormatTime(seconds);
    }

    private void ApplyVolume()
    {
        VideoPlayer.Volume = VolumeSlider.Value / 100.0;
        VideoPlayer.IsMuted = _isMuted;
    }

    private void ApplyFade()
    {
        var overlayOpacity = (100 - _fadePercent) / 100.0;
        if (FadeOverlay != null)
            FadeOverlay.Opacity = overlayOpacity;
    }

    private void VideoPlayer_MediaOpened(object sender, RoutedEventArgs e)
    {
        // Set timeline maximum to media duration
        if (VideoPlayer.NaturalDuration.HasTimeSpan)
        {
            var duration = VideoPlayer.NaturalDuration.TimeSpan;
            TimelineSlider.Maximum = duration.TotalSeconds;
            TotalTimeText.Text = FormatTime(duration.TotalSeconds);
        }

        // Capture video dimensions for aspect-ratio-aware floating mode
        _videoWidth = VideoPlayer.NaturalVideoWidth;
        _videoHeight = VideoPlayer.NaturalVideoHeight;

        ApplyVolume();

        // Apply current fade opacity
        _isProgrammaticFadeChange = true;
        FadeSlider.Value = _fadePercent;
        _isProgrammaticFadeChange = false;
        ApplyFade();

        if (IsFloatingMode)
        {
            ApplyFloatingSize();
        }
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.Source == null) return;

        if (_isPlaying)
        {
            VideoPlayer.Pause();
            _isPlaying = false;
        }
        else
        {
            if (VideoPlayer.NaturalDuration.HasTimeSpan && VideoPlayer.Position >= VideoPlayer.NaturalDuration.TimeSpan)
            {
                // Media ended, restart from beginning
                VideoPlayer.Position = TimeSpan.Zero;
            }
            VideoPlayer.Play();
            _isPlaying = true;
            _positionUpdateTimer.Start();
        }

        UpdatePlayPauseButton();
        ShowControls();
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        CloseMedia();
    }

    private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        VideoPlayer.Stop();
        _positionUpdateTimer.Stop();
        SetTimeline(0);
        _isPlaying = false;
        UpdatePlayPauseButton();
        ShowControls();
    }

    private void VideoPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        ShowErrorState("Unable to play this media. The file format or codec may not be supported.");
    }

    // ---- Timeline / Seek ----

    private void TimelineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Seek only when the user clicks or drags, not when the timer moves the slider
        if (_isTimelineUpdating || VideoPlayer.Source == null || !VideoPlayer.NaturalDuration.HasTimeSpan) return;

        VideoPlayer.Position = TimeSpan.FromSeconds(e.NewValue);
        CurrentTimeText.Text = FormatTime(e.NewValue);
        ShowControls();
    }

    // ---- Volume / Mute ----

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Ignore programmatic slider changes (from mute/unmute)
        if (_isProgrammaticVolumeChange) return;

        // Auto-unmute when user adjusts volume while muted
        if (_isMuted)
        {
            _isMuted = false;
            MuteButton.IsChecked = false;
            MuteButton.Content = "🔊";
            VideoPlayer.IsMuted = false;
        }

        VideoPlayer.Volume = VolumeSlider.Value / 100.0;
    }

    private void FadeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Ignore programmatic slider changes (from load / mode switch)
        if (_isProgrammaticFadeChange) return;

        _fadePercent = (int)Math.Round(FadeSlider.Value);
        ApplyFade();
    }

    private void Mute_Click(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.Source == null) return;

        _isMuted = !_isMuted;
        MuteButton.IsChecked = _isMuted;

        if (_isMuted)
        {
            _volumeBeforeMute = VolumeSlider.Value;
            _isProgrammaticVolumeChange = true;
            VolumeSlider.Value = 0;
            _isProgrammaticVolumeChange = false;
            VideoPlayer.IsMuted = true;
            VideoPlayer.Volume = 0;
            MuteButton.Content = "🔇";
        }
        else
        {
            _isProgrammaticVolumeChange = true;
            VolumeSlider.Value = _volumeBeforeMute;
            _isProgrammaticVolumeChange = false;
            VideoPlayer.IsMuted = false;
            VideoPlayer.Volume = _volumeBeforeMute / 100.0;
            MuteButton.Content = "🔊";
        }
    }

    // ---- Full screen ----

    private void FullScreen_Click(object sender, RoutedEventArgs e)
    {
        ToggleFullScreen();
    }

    private void ToggleFullScreen()
    {
        if (FullScreenButton.IsChecked != true)
        {
            ExitFullScreen();
            return;
        }

        _savedWindowStyle = WindowStyle;
        _savedWindowState = WindowState;
        _savedResizeMode = ResizeMode;
        _savedTopmost = Topmost;
        _isFullScreen = true;
        _savedFrameBackground = WindowFrame.Background;
        WindowFrame.Background = Brushes.Black;
        var chrome = WindowChrome.GetWindowChrome(this);
        chrome.CaptionHeight = 0;
        chrome.ResizeBorderThickness = new Thickness(0);

        TopBar.Visibility = Visibility.Collapsed;
        Footer.Visibility = Visibility.Collapsed;
        SelectedFileText.Visibility = Visibility.Collapsed;
        RootGrid.Margin = new Thickness(0);

        // Go through Normal first so a maximized window also covers the taskbar
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowState = WindowState.Maximized;
        UpdateWindowFrame();
    }

    private void ExitFullScreen()
    {
        if (!_isFullScreen) return;

        WindowState = WindowState.Normal;
        WindowStyle = _savedWindowStyle;
        ResizeMode = _savedResizeMode;
        Topmost = _savedTopmost;
        WindowState = _savedWindowState;

        TopBar.ClearValue(VisibilityProperty);
        Footer.ClearValue(VisibilityProperty);
        SelectedFileText.ClearValue(VisibilityProperty);
        RootGrid.ClearValue(MarginProperty);

        FullScreenButton.IsChecked = false;
        _isFullScreen = false;

        WindowFrame.Background = _savedFrameBackground;
        var chrome = WindowChrome.GetWindowChrome(this);
        chrome.CaptionHeight = 42;
        chrome.ResizeBorderThickness = new Thickness(6);
        WindowGlass.RemoveSystemButtons(this);
        UpdateWindowFrame();
    }

    // ---- Aspect ratio lock ----

    private void AspectRatioLock_Click(object sender, RoutedEventArgs e)
    {
        _isAspectRatioLocked = AspectRatioLockToggle.IsChecked == true;

        if (_isAspectRatioLocked && IsFloatingMode && _videoWidth > 0)
        {
            ApplyFloatingSize();
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isAspectRatioLocked || _isResizing || !IsFloatingMode || _isFullScreen
            || WindowState != WindowState.Normal || _videoWidth <= 0 || _videoHeight <= 0)
        {
            return;
        }

        _isResizing = true;
        try
        {
            var aspectRatio = _videoWidth / _videoHeight;
            var chrome = GetChromeSize();

            if (e.WidthChanged)
            {
                Height = Math.Max(MinHeight, (ActualWidth - chrome.Width) / aspectRatio + chrome.Height);
            }
            else
            {
                Width = Math.Max(MinWidth, (ActualHeight - chrome.Height) * aspectRatio + chrome.Width);
            }
        }
        finally
        {
            _isResizing = false;
        }
    }

    // ---- Hide / minimize ----

    private void Hide_Click(object sender, RoutedEventArgs e)
    {
        // Minimize the window (hide from view but keep running)
        WindowState = WindowState.Minimized;
    }

    // ---- Escape to exit full screen ----

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape && _isFullScreen)
        {
            ExitFullScreen();
        }
    }

    // ---- Auto-hide controls ----

    private void VideoContainer_MouseEnter(object sender, MouseEventArgs e)
    {
        ShowControls();
    }

    private void VideoContainer_MouseLeave(object sender, MouseEventArgs e)
    {
        _autoHideTimer.Start();
    }

    private void VideoContainer_MouseMove(object sender, MouseEventArgs e)
    {
        ShowControls();
    }

    private void VideoContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Toggle play/pause when clicking the video area, but not the control bar
        if (!ControlBar.IsMouseOver)
        {
            PlayPause_Click(sender, e);
        }
    }

    private void ShowControls()
    {
        // Remove the fade animation, otherwise it keeps holding Opacity at 0
        ControlBar.BeginAnimation(OpacityProperty, null);
        ControlBar.Opacity = 1;
        ControlBar.Visibility = Visibility.Visible;
        _autoHideTimer.Stop();
        _autoHideTimer.Start();
    }

    private void HideControls()
    {
        // Keep controls visible while paused or while the mouse is on them
        if (!IsLoaded || VideoPlayer.Source == null || !_isPlaying || ControlBar.IsMouseOver) return;

        var fadeOut = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = TimeSpan.FromSeconds(0.3)
        };
        fadeOut.Completed += (s, _) =>
        {
            if (ControlBar.Opacity == 0)
            {
                ControlBar.Visibility = Visibility.Collapsed;
            }
        };
        ControlBar.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void AutoHideTimer_Tick(object? sender, EventArgs e)
    {
        HideControls();
        if (!ControlBar.IsMouseOver) _autoHideTimer.Stop();
    }

    private void PositionUpdateTimer_Tick(object? sender, EventArgs e)
    {
        if (VideoPlayer.Source == null || _isUserSeeking) return;

        if (!VideoPlayer.NaturalDuration.HasTimeSpan) return;

        var position = VideoPlayer.Position.TotalSeconds;
        var duration = VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds;

        // Update timeline slider without triggering user-seeking logic
        SetTimeline(position);

        // Update play/pause button state
        if (position >= duration)
        {
            _isPlaying = false;
            PlayPauseButton.Content = "▶  Play";
            CenterPlayOverlay.Visibility = Visibility.Visible;
        }
    }

    // ---- Helpers ----

    private void UpdatePlayPauseButton()
    {
        if (VideoPlayer.Source == null)
        {
            PlayPauseButton.Content = "▶  Play";
            PlayPauseButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            _isPlaying = false;
            return;
        }

        PlayPauseButton.IsEnabled = true;
        StopButton.IsEnabled = true;

        if (_isPlaying)
        {
            PlayPauseButton.Content = "⏸  Pause";
            CenterPlayOverlay.Visibility = Visibility.Collapsed;
        }
        else
        {
            PlayPauseButton.Content = "▶  Play";
            CenterPlayOverlay.Visibility = Visibility.Visible;
        }
    }

    private static string FormatTime(double totalSeconds)
    {
        var ts = TimeSpan.FromSeconds(totalSeconds);
        if (ts.TotalHours >= 1)
        {
            return $"{ts.Hours}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
        return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }
}
