
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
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

    // Splash screen state
    private bool _splashDone;
    private Storyboard? _splashStoryboard;

    // Loading overlay state
    private bool _isLoading;
    private Storyboard? _spinnerStoryboard;

    // Floating mode chrome auto-hide
    private readonly DispatcherTimer _floatingHideTimer;
    private bool _floatingDragStarted;
    private bool _floatingDidDrag;
    private Point _floatingDragStartPoint;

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

        // Floating mode chrome auto-hide timer (~2.5s idle)
        _floatingHideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(2500)
        };
        _floatingHideTimer.Tick += FloatingHideTimer_Tick;

        // Must come after every timer is created, because it stops them
        ShowEmptyState();

        // Initialize fade overlay to default (fully opaque video)
        ApplyFade();

        LoadAppSettings();

        // Initialize loading spinner storyboard (infinite rotation)
        _spinnerStoryboard = new Storyboard();
        var spinnerRotate = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(0.9)))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(spinnerRotate, LoadingSpinnerRotate);
        Storyboard.SetTargetProperty(spinnerRotate, new PropertyPath(RotateTransform.AngleProperty));
        _spinnerStoryboard.Children.Add(spinnerRotate);

    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        InitQueueUi();
        InitSubtitlesAndSpeedUi();
        if (_splashDone) return;

        _splashStoryboard = new Storyboard();

        // --- SplashLogo: fade 0->1, scale 0.85->1 over 0.5s with CubicEase EaseOut ---
        var logoFade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(0.5)));
        Storyboard.SetTarget(logoFade, SplashLogo);
        Storyboard.SetTargetProperty(logoFade, new PropertyPath(UIElement.OpacityProperty));

        var logoScaleX = new DoubleAnimation(0.85, 1, new Duration(TimeSpan.FromSeconds(0.5)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(logoScaleX, SplashLogo.RenderTransform);
        Storyboard.SetTargetProperty(logoScaleX, new PropertyPath(ScaleTransform.ScaleXProperty));

        var logoScaleY = new DoubleAnimation(0.85, 1, new Duration(TimeSpan.FromSeconds(0.5)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(logoScaleY, SplashLogo.RenderTransform);
        Storyboard.SetTargetProperty(logoScaleY, new PropertyPath(ScaleTransform.ScaleYProperty));

        // --- SplashTitle: fade 0->1 starting at 0.3s over 0.4s ---
        var titleFade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(0.4)))
        {
            BeginTime = TimeSpan.FromSeconds(0.3)
        };
        Storyboard.SetTarget(titleFade, SplashTitle);
        Storyboard.SetTargetProperty(titleFade, new PropertyPath(UIElement.OpacityProperty));

        // --- SplashTagline: fade 0->1 starting at 0.5s over 0.4s ---
        var taglineFade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(0.4)))
        {
            BeginTime = TimeSpan.FromSeconds(0.5)
        };
        Storyboard.SetTarget(taglineFade, SplashTagline);
        Storyboard.SetTargetProperty(taglineFade, new PropertyPath(UIElement.OpacityProperty));

        // --- SplashProgress: width 0->180 from 0.3s to 1.5s ---
        var progressWidth = new DoubleAnimation(0, 180, new Duration(TimeSpan.FromSeconds(1.2)))
        {
            BeginTime = TimeSpan.FromSeconds(0.3)
        };
        Storyboard.SetTarget(progressWidth, SplashProgress);
        Storyboard.SetTargetProperty(progressWidth, new PropertyPath(WidthProperty));

        // --- Fade out the whole overlay starting at 1.6s over 0.35s ---
        var overlayFadeOut = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(0.35)))
        {
            BeginTime = TimeSpan.FromSeconds(1.6)
        };
        Storyboard.SetTarget(overlayFadeOut, SplashOverlay);
        Storyboard.SetTargetProperty(overlayFadeOut, new PropertyPath(UIElement.OpacityProperty));

        _splashStoryboard.Children.Add(logoFade);
        _splashStoryboard.Children.Add(logoScaleX);
        _splashStoryboard.Children.Add(logoScaleY);
        _splashStoryboard.Children.Add(titleFade);
        _splashStoryboard.Children.Add(taglineFade);
        _splashStoryboard.Children.Add(progressWidth);
        _splashStoryboard.Children.Add(overlayFadeOut);

        _splashStoryboard.Completed += (_, __) =>
        {
            SplashOverlay.Visibility = Visibility.Collapsed;
            _splashDone = true;
        };

        _splashStoryboard.Begin();
    }

    private void SkipSplash()
    {
        if (_splashDone) return;
        _splashDone = true;
        _splashStoryboard?.Stop();
        SplashOverlay.Visibility = Visibility.Collapsed;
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
                UpdateControlLayout();
            }
        }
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

        _floatingDragStarted = false;
        _floatingDidDrag = false;
        IsFloatingMode = !IsFloatingMode;
        ModeToggle.IsChecked = IsFloatingMode;

        if (IsFloatingMode)
        {
            _autoHideTimer.Stop();   // the desktop timer must not hide mini player buttons
            ApplyFloatingSize();
            ApplyFloatingLayout();
            ShowFloatingChrome();
        }
        else
        {
            Width = _desktopWidth;
            Height = _desktopHeight;
            ApplyDesktopLayout();

            // Put the mini player buttons away and bring back the normal controls
            _floatingHideTimer.Stop();
            FloatingTopBar.Visibility = Visibility.Collapsed;
            FloatingTopBar.IsHitTestVisible = false;
            ControlBar.IsHitTestVisible = true;
            Cursor = Cursors.Arrow;
            ShowControls();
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
        // In floating mode the window tightly wraps the video: no chrome, no margins.
        if (IsFloatingMode)
        {
            return new Size(0, 0);
        }

        UpdateLayout();
        return new Size(
            Math.Max(0, ActualWidth - VideoContainer.ActualWidth),
            Math.Max(0, ActualHeight - VideoContainer.ActualHeight));
    }

    /// <summary>
    /// Calculates the floating window size so the video area matches the video's shape.
    /// In floating mode the window tightly wraps the video with no extra chrome.
    /// </summary>
    private Size CalculateFloatingSize()
    {
        if (_videoWidth <= 0 || _videoHeight <= 0 || PlayerPanel.Visibility != Visibility.Visible)
        {
            return new Size(400, 320);
        }

        var aspectRatio = _videoWidth / _videoHeight;

        // Fit inside a 480 x 420 box, then grow if the window would be too narrow
        var contentWidth = Math.Min(480, 420 * aspectRatio);
        contentWidth = Math.Max(contentWidth, MinWidth);
        var contentHeight = contentWidth / aspectRatio;

        var maxHeight = SystemParameters.WorkArea.Height * 0.85;
        if (contentHeight > maxHeight)
        {
            contentHeight = maxHeight;
            contentWidth = contentHeight * aspectRatio;
        }

        return new Size(
            Math.Max(MinWidth, contentWidth),
            Math.Max(MinHeight, contentHeight));
    }

    /// <summary>
    /// Applies tight floating layout: zero margins/padding/borders, CaptionHeight=0.
    /// </summary>
    private void ApplyFloatingLayout()
    {
        // Zero out window frame chrome in floating mode
        WindowFrame.BorderThickness = new Thickness(0);
        WindowFrame.Padding = new Thickness(0);
        WindowFrame.Margin = new Thickness(0);
        WindowFrame.CornerRadius = new CornerRadius(0);

        // Zero out root grid margin
        RootGrid.Margin = new Thickness(0);

        // Zero out VideoContainer margin
        VideoContainer.Margin = new Thickness(0);

        // Collapse top bar row content in floating mode (TopBar is already collapsed via DataTrigger)
        // Footer is already collapsed via DesktopOnly style

        // Set WindowChrome CaptionHeight to 0 so top 42px of video doesn't swallow clicks
        var chrome = WindowChrome.GetWindowChrome(this);
        chrome.CaptionHeight = 0;
    }

    /// <summary>
    /// Restores desktop layout: margins, borders, CaptionHeight=42.
    /// </summary>
    private void ApplyDesktopLayout()
    {
        WindowFrame.BorderThickness = new Thickness(0);
        WindowFrame.Padding = new Thickness(0);
        WindowFrame.Margin = new Thickness(0);
        WindowFrame.CornerRadius = new CornerRadius(16);

        RootGrid.Margin = new Thickness(20, 0, 20, 16);

        VideoContainer.Margin = new Thickness(0);

        var chrome = WindowChrome.GetWindowChrome(this);
        chrome.CaptionHeight = 42;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // ---- Responsive controls ----

    // Small windows show only the essential buttons
    private void UpdateControlLayout()
    {
        var narrow = IsFloatingMode || ActualWidth < 640;
        var tiny = IsFloatingMode && ActualWidth < 420;

        StopButton.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        VolumeSlider.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        FullScreenButton.Visibility = IsFloatingMode ? Visibility.Collapsed : Visibility.Visible;
        BackButton.Visibility = tiny && ActualWidth < 360 ? Visibility.Collapsed : Visibility.Visible;
        ForwardButton.Visibility = BackButton.Visibility;
    }

    // ---- Skip and keyboard shortcuts ----

    private void Back_Click(object sender, RoutedEventArgs e) => Skip(-10);

    private void Forward_Click(object sender, RoutedEventArgs e) => Skip(10);

    private void Skip(double seconds)
    {
        if (VideoPlayer.Source == null || !VideoPlayer.NaturalDuration.HasTimeSpan) return;

        var duration = VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds;
        var target = Math.Clamp(VideoPlayer.Position.TotalSeconds + seconds, 0, duration);
        VideoPlayer.Position = TimeSpan.FromSeconds(target);
        SetTimeline(target);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (ctrl && e.Key == Key.O)
        {
            OpenVideo_Click(this, e);
            e.Handled = true;
            return;
        }

        if (!_splashDone || VideoPlayer.Source == null) return;

        switch (e.Key)
        {
            case Key.Space: PlayPause_Click(this, e); break;
            case Key.Left: Skip(-10); break;
            case Key.Right: Skip(10); break;
            case Key.Up when ctrl: FadeSlider.Value += 5; break;
            case Key.Down when ctrl: FadeSlider.Value -= 5; break;
            case Key.Up: VolumeSlider.Value += 5; break;
            case Key.Down: VolumeSlider.Value -= 5; break;
            case Key.M: Mute_Click(this, e); break;
            case Key.F when !IsFloatingMode:
                FullScreenButton.IsChecked = !_isFullScreen;
                ToggleFullScreen();
                break;
            default: return;
        }

        e.Handled = true;
    }

    // ---- State management ----

    private void ShowEmptyState()
    {
        EmptyStatePanel.Visibility = Visibility.Visible;
        PlayerPanel.Visibility = Visibility.Collapsed;
        VideoPlayer.Visibility = Visibility.Collapsed;
        ControlBar.Visibility = Visibility.Collapsed;
        CenterPlayOverlay.Visibility = Visibility.Collapsed;
        FloatingTopBar.Visibility = Visibility.Collapsed;
        FloatingTopBar.IsHitTestVisible = false;
        _autoHideTimer.Stop();
        _floatingHideTimer.Stop();
        _positionUpdateTimer.Stop();
        _isPlaying = false;
        Cursor = Cursors.Arrow;
        ModeToggle.IsEnabled = false;
    }

    private void ShowPlayerState()
    {
        ModeToggle.IsEnabled = true;
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        PlayerPanel.Visibility = Visibility.Visible;
        VideoPlayer.Visibility = Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        CenterPlayOverlay.Visibility = Visibility.Collapsed;
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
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
            LoadMedia(dialog.FileName);
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && File.Exists(files[0]))
        {
            LoadMedia(files[0]);
        }
    }

    private void LoadMedia(string path)
    {
        SaveLocalResumePosition();
        selectedMediaPath = path;
        SyncQueueWithManualLoad(path);

        // Show loading overlay immediately so the user gets feedback
        SkipSplash();
        ShowLoading();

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

    private void ShowErrorState(string message)
    {
        CloseMedia();
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void CloseMedia()
    {
        SaveLocalResumePosition();
        ClearSubtitles();
        DisableClickThrough();
        ExitFullScreen();

        // The mini player has no welcome screen, so go back to the normal window
        if (IsFloatingMode)
        {
            ModeToggle_Click(this, new RoutedEventArgs());
        }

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

    private void ShowLoading()
    {
        if (_isLoading) return;
        _isLoading = true;
        LoadingOverlay.Visibility = Visibility.Visible;
        _spinnerStoryboard?.Begin();
    }

    private void HideLoading()
    {
        if (!_isLoading) return;
        _isLoading = false;
        _spinnerStoryboard?.Stop();
        LoadingOverlay.Visibility = Visibility.Collapsed;
    }

    private void VideoPlayer_MediaOpened(object sender, RoutedEventArgs e)
    {
        // Hide loading overlay as soon as media is ready
        HideLoading();

        // Set timeline maximum to media duration
        if (VideoPlayer.NaturalDuration.HasTimeSpan)
        {
            var duration = VideoPlayer.NaturalDuration.TimeSpan;
            TimelineSlider.Maximum = duration.TotalSeconds;
            TotalTimeText.Text = FormatTime(duration.TotalSeconds);

            if (!string.IsNullOrEmpty(selectedMediaPath))
            {
                var resume = ResumeStore.Get(ResumeStore.LocalKey(selectedMediaPath));
                if (resume >= 5 && resume < duration.TotalSeconds - 10)
                {
                    VideoPlayer.Position = TimeSpan.FromSeconds(resume);
                    SetTimeline(resume);
                }
            }
        }

        // Capture video dimensions for aspect-ratio-aware floating mode
        _videoWidth = VideoPlayer.NaturalVideoWidth;
        _videoHeight = VideoPlayer.NaturalVideoHeight;

        ApplyVolume();
        ApplyLocalPlaybackSpeed();
        if (!string.IsNullOrEmpty(selectedMediaPath))
            TryAutoLoadSubtitles(selectedMediaPath);
        EnforceQuickHideOnLocalMedia();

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
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        HideLoading();
        CloseMedia();
    }

    private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(selectedMediaPath))
            ResumeStore.Clear(ResumeStore.LocalKey(selectedMediaPath));
        if (TryAutoPlayNextInQueue()) return;
        VideoPlayer.Stop();
        _positionUpdateTimer.Stop();
        SetTimeline(0);
        _isPlaying = false;
        UpdatePlayPauseButton();
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
    }

    private void VideoPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        HideLoading();
        ShowErrorState("Unable to play this media. The file format or codec may not be supported.");
    }

    private void VideoPlayer_BufferingStarted(object sender, RoutedEventArgs e)
    {
        ShowLoading();
    }

    private void VideoPlayer_BufferingEnded(object sender, RoutedEventArgs e)
    {
        HideLoading();
    }

    // ---- Timeline / Seek ----

    private void TimelineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Seek only when the user clicks or drags, not when the timer moves the slider
        if (_isTimelineUpdating || VideoPlayer.Source == null || !VideoPlayer.NaturalDuration.HasTimeSpan) return;

        VideoPlayer.Position = TimeSpan.FromSeconds(e.NewValue);
        CurrentTimeText.Text = FormatTime(e.NewValue);
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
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
            MuteButton.Content = FindResource("Icon.Volume");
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
            MuteButton.Content = FindResource("Icon.Mute");
        }
        else
        {
            _isProgrammaticVolumeChange = true;
            VolumeSlider.Value = _volumeBeforeMute;
            _isProgrammaticVolumeChange = false;
            VideoPlayer.IsMuted = false;
            VideoPlayer.Volume = _volumeBeforeMute / 100.0;
            MuteButton.Content = FindResource("Icon.Volume");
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
        chrome.CaptionHeight = IsFloatingMode ? 0 : 42;
        chrome.ResizeBorderThickness = new Thickness(6);
        WindowGlass.RemoveSystemButtons(this);
        UpdateWindowFrame();
    }

    // ---- Aspect ratio lock ----

    private void AspectRatioLock_Click(object sender, RoutedEventArgs e)
    {
        _isAspectRatioLocked = FloatingRatioButton.IsChecked == true;

        if (_isAspectRatioLocked && IsFloatingMode && _videoWidth > 0)
        {
            ApplyFloatingSize();
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateControlLayout();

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

        // Skip splash if user presses Esc during startup animation
        if (!_splashDone && e.Key == Key.Escape)
        {
            SkipSplash();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && _isFullScreen)
        {
            ExitFullScreen();
        }
    }

    // ---- Auto-hide controls ----

    private void VideoContainer_MouseEnter(object sender, MouseEventArgs e)
    {
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
    }

    private void VideoContainer_MouseLeave(object sender, MouseEventArgs e)
    {
        if (IsFloatingMode)
        {
            _floatingHideTimer.Start();
        }
        else
        {
            _autoHideTimer.Start();
        }
    }

    private void VideoContainer_MouseMove(object sender, MouseEventArgs e)
    {
        if (IsFloatingMode)
        {
            ShowFloatingChrome();
        }
        else
        {
            ShowControls();
        }
    }

    private void VideoContainer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Toggle play/pause when clicking the video area, but not the control bar
        // In floating mode, drag-to-move takes precedence (handled in PreviewMouseLeftButtonDown)
        if (!ControlBar.IsMouseOver && !_floatingDidDrag)
        {
            PlayPause_Click(sender, e);
        }
    }

    private void ShowControls()
    {
        if (IsFloatingMode) return;

        // Remove the fade animation, otherwise it keeps holding Opacity at 0
        ControlBar.BeginAnimation(OpacityProperty, null);
        ControlBar.Opacity = 1;
        ControlBar.Visibility = Visibility.Visible;
        _autoHideTimer.Stop();
        _autoHideTimer.Start();
    }

    private void HideControls()
    {
        if (IsFloatingMode) return;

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
        if (IsFloatingMode)
        {
            HideFloatingChrome();
        }
        else
        {
            HideControls();
        }
        if (!ControlBar.IsMouseOver) _autoHideTimer.Stop();
    }

    // ---- Floating mode chrome auto-hide ----

    private void ShowFloatingChrome()
    {
        if (!IsFloatingMode) return;

        _floatingHideTimer.Stop();

        // Fade in FloatingTopBar and ControlBar
        FloatingTopBar.BeginAnimation(OpacityProperty, null);
        FloatingTopBar.Opacity = 1;
        FloatingTopBar.Visibility = Visibility.Visible;
        FloatingTopBar.IsHitTestVisible = true;

        ControlBar.BeginAnimation(OpacityProperty, null);
        ControlBar.Opacity = 1;
        ControlBar.Visibility = Visibility.Visible;
        ControlBar.IsHitTestVisible = true;

        // Center play overlay follows existing paused logic
        if (!_isPlaying)
        {
            CenterPlayOverlay.Visibility = Visibility.Visible;
        }

        Cursor = Cursors.Arrow;

        // Start hide timer
        _floatingHideTimer.Start();
    }

    private void HideFloatingChrome()
    {
        // Keep the buttons on screen while paused
        if (!IsFloatingMode || !_isPlaying) return;

        FloatingTopBar.BeginAnimation(OpacityProperty, null);
        ControlBar.BeginAnimation(OpacityProperty, null);

        var fadeOut = new DoubleAnimation
        {
            From = 1,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(200)
        };
        fadeOut.Completed += (s, _) =>
        {
            if (FloatingTopBar.Opacity == 0)
            {
                FloatingTopBar.Visibility = Visibility.Collapsed;
                FloatingTopBar.IsHitTestVisible = false;
            }
            if (ControlBar.Opacity == 0)
            {
                ControlBar.Visibility = Visibility.Collapsed;
                ControlBar.IsHitTestVisible = false;
            }
            CenterPlayOverlay.Visibility = Visibility.Collapsed;
        };
        FloatingTopBar.BeginAnimation(OpacityProperty, fadeOut);
        ControlBar.BeginAnimation(OpacityProperty, fadeOut);

        Cursor = Cursors.None;
    }

    private void FloatingHideTimer_Tick(object? sender, EventArgs e)
    {
        _floatingHideTimer.Stop();
        HideFloatingChrome();
    }

    // ---- Floating mode drag-to-move ----

    private void VideoContainer_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsFloatingMode) return;

        var target = e.OriginalSource as DependencyObject;
        // Don't drag if clicking interactive controls
        while (target != null)
        {
            if (target is ButtonBase or Slider or Thumb or TextBox) return;
            target = VisualTreeHelper.GetParent(target);
        }

        _floatingDragStarted = true;
        _floatingDidDrag = false;
        _floatingDragStartPoint = e.GetPosition(this);
        e.Handled = true;
    }

    private void VideoContainer_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!IsFloatingMode || !_floatingDragStarted) return;

        var currentPos = e.GetPosition(this);
        var delta = Math.Abs(currentPos.X - _floatingDragStartPoint.X) +
                    Math.Abs(currentPos.Y - _floatingDragStartPoint.Y);

        if (delta > 6 && !_floatingDidDrag)
        {
            _floatingDidDrag = true;
            _floatingDragStarted = false;

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // Window can't be dragged (e.g. maximized) - ignore
            }
        }

        // Reset hide timer on move over video
        if (IsFloatingMode)
        {
            _floatingHideTimer.Stop();
            _floatingHideTimer.Start();
        }
    }

    private void VideoContainer_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!IsFloatingMode) return;

        // If we dragged, suppress the play/pause toggle
        if (_floatingDidDrag)
        {
            _floatingDidDrag = false;
            _floatingDragStarted = false;
            e.Handled = true;
            return;
        }

        // A click without dragging toggles play/pause (the press was marked handled above)
        if (_floatingDragStarted && !ControlBar.IsMouseOver && !FloatingTopBar.IsMouseOver)
        {
            PlayPause_Click(sender, e);
        }

        _floatingDragStarted = false;
        _floatingDidDrag = false;
    }

    private void PositionUpdateTimer_Tick(object? sender, EventArgs e)
    {
        if (VideoPlayer.Source == null || _isUserSeeking) return;

        if (!VideoPlayer.NaturalDuration.HasTimeSpan) return;

        var position = VideoPlayer.Position.TotalSeconds;
        var duration = VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds;

        // Update timeline slider without triggering user-seeking logic
        SetTimeline(position);
        UpdateSubtitleDisplay(position);

        // Update play/pause button state
        if (position >= duration)
        {
            _isPlaying = false;
            PlayPauseButton.Content = FindResource("Icon.Play");
            CenterPlayOverlay.Visibility = Visibility.Visible;
        }
    }

    // ---- Helpers ----

    private void UpdatePlayPauseButton()
    {
        if (VideoPlayer.Source == null)
        {
            PlayPauseButton.Content = FindResource("Icon.Play");
            PlayPauseButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            _isPlaying = false;
            return;
        }

        PlayPauseButton.IsEnabled = true;
        StopButton.IsEnabled = true;

        if (_isPlaying)
        {
            PlayPauseButton.Content = FindResource("Icon.Pause");
            CenterPlayOverlay.Visibility = Visibility.Collapsed;
        }
        else
        {
            PlayPauseButton.Content = FindResource("Icon.Play");
            CenterPlayOverlay.Visibility = Visibility.Visible;
        }
    }

    private void SaveLocalResumePosition()
    {
        if (string.IsNullOrEmpty(selectedMediaPath) || VideoPlayer.Source == null || !VideoPlayer.NaturalDuration.HasTimeSpan)
            return;

        ResumeStore.Save(
            ResumeStore.LocalKey(selectedMediaPath),
            VideoPlayer.Position.TotalSeconds,
            VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds);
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
