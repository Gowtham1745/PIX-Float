using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace PIX.Float;

public record Video(string Id, string Title, string Channel)
{
    public string Thumb => $"https://i.ytimg.com/vi/{Id}/mqdefault.jpg";
    public string Duration { get; init; } = "";
    public DateTime Watched { get; init; }
}

public partial class YouTubeView : UserControl
{
    private const string Host = "app.pixfloat.example";
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");
    private static readonly string HistoryFile = Path.Combine(Folder, "history.json");
    private static readonly string KeyFile = Path.Combine(Folder, "apikey.txt");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private List<Video> _history = new();
    private Task<bool>? _ready;
    private CoreWebView2Environment? _environment;
    private readonly DispatcherTimer _watchTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _loadTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private bool _framed, _error, _pageBroken, _pressed, _wasTopmost;
    private Point _pressPoint;
    private DateTime _errorAt;
    private bool _updating, _muted, _mini, _full;
    private bool _quickHidden, _muteBeforeQuickHide;
    private string _lastId = "";
    private string _speedAppliedId = "";
    private double _lastPos, _lastDur;
    private DateTime _lastResumeSave = DateTime.MinValue;
    private Rect _before;
    private bool _playing, _clean;
    private bool _browsing = true;
    private Point _lastCursor;
    private DateTime _lastActive = DateTime.Now;

    /// <summary>Tells the main window to hide or show its top bar and footer.</summary>
    public Action<bool>? CleanChanged;

    [StructLayout(LayoutKind.Sequential)] private struct CursorPoint { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out CursorPoint point);

    private const string Page = """
<!DOCTYPE html><html><head><meta name="referrer" content="strict-origin-when-cross-origin">
<style>html,body,#p{margin:0;width:100%;height:100%;background:#0B0E14;overflow:hidden}</style></head><body><div id="p"></div><script>
let player, pending; const send = o => chrome.webview.postMessage(JSON.stringify(o));
function load(v,l,start){ if(!player||!player.loadVideoById){pending=[v,l,start||0];return;}
 if(l) player.loadPlaylist({listType:'playlist',list:l});
 else if(start&&start>0) player.loadVideoById({videoId:v,startSeconds:start});
 else player.loadVideoById(v); }
function onYouTubeIframeAPIReady(){ player=new YT.Player('p',{width:'100%',height:'100%',
 playerVars:{controls:0,playsinline:1,origin:location.origin},
 events:{onReady:()=>{if(pending)load(...pending)},
 onError:e=>send({error:(e.data===101||e.data===150)?'The owner does not allow this video outside YouTube.':'This video cannot be played (error '+e.data+').'})}});
 setInterval(()=>{ if(!player||!player.getVideoData)return; const d=player.getVideoData();
  send({t:player.getCurrentTime()||0,d:player.getDuration()||0,s:player.getPlayerState(),id:d.video_id||'',title:d.title||'',ch:d.author||''}) },500); }
const s=document.createElement('script'); s.src='https://www.youtube.com/iframe_api';
s.onerror=()=>send({error:'Cannot reach YouTube. Check your internet.',reload:true}); document.head.appendChild(s);
</script></body></html>
""";

    public YouTubeView()
    {
        InitializeComponent();
        try { _history = JsonSerializer.Deserialize<List<Video>>(File.ReadAllText(HistoryFile)) ?? new(); }
        catch { /* first run or damaged file */ }
        Loaded += (_, _) => { if (_browsing) ShowHome(false); };

        _watchTimer.Tick += (_, _) => Watch();
        _watchTimer.Start();
        _loadTimer.Tick += (_, _) =>
        {
            if (_quickHidden) { _loadTimer.Stop(); return; }
            ShowError("The video did not start. Check your internet or try another link.");
        };
        SizeChanged += (_, _) => Arrange();
    }

    // Video only: everything else hides while playing, and returns when the mouse moves over the window
    private void Watch()
    {
        if (!IsVisible || PresentationSource.FromVisual(this) == null || Main.WindowState == WindowState.Minimized) return;

        GetCursorPos(out var c);
        var p = Main.PointFromScreen(new Point(c.X, c.Y));
        var inside = p.X >= 0 && p.Y >= 0 && p.X <= Main.ActualWidth && p.Y <= Main.ActualHeight;
        if (inside && (p != _lastCursor || Mouse.LeftButton == MouseButtonState.Pressed)) _lastActive = DateTime.Now;
        _lastCursor = p;

        var clean = _playing && !_browsing
                    && !(inside && DateTime.Now - _lastActive < TimeSpan.FromSeconds(3));
        if (clean == _clean) return;

        _clean = clean;
        UpdateFrame();
        UpdateCursor();
        Arrange();
    }

    // Title bar and frame are hidden while playing idle, and always in mini mode
    private void UpdateFrame()
    {
        var framed = _clean || _mini;
        if (framed == _framed) return;
        _framed = framed;
        CleanChanged?.Invoke(framed);
    }

    private void UpdateCursor()
    {
        if (_clean)
        {
            Main.Cursor = Cursors.None;
            Main.ForceCursor = true;
        }
        else
        {
            Main.ClearValue(CursorProperty);
            Main.ClearValue(ForceCursorProperty);
        }
    }

    // Decides what is visible for the current window size
    private void Arrange()
    {
        var small = Main != null && (Main.ActualHeight < 420 || Main.ActualWidth < 640);
        Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

        Browse.Visibility = Show(_browsing);
        BarBack.Visibility = Show(!_clean);
        TimelineRow.Visibility = Show(!small || _mini);
        Status.Visibility = Show(_error || (!small && !_mini));
        Volume.Visibility = Show(!small);
        AutoPlay.Visibility = Show(!_mini);   // keeps the mini control bar short
        SpeedBox.Visibility = Show(!_mini);
        PinButton.Visibility = CloseButton.Visibility = Surface.Visibility = Show(_mini);
        FullButton.Visibility = Show(!_mini);

        // In mini mode the control bar lies over the video so the window stays tight around it
        Grid.SetRowSpan(VideoHost, _mini ? 2 : 1);
        Grid.SetRowSpan(Surface, _mini ? 2 : 1);
        BarBack.Background = _mini ? new SolidColorBrush(Color.FromArgb(204, 11, 14, 20)) : Brushes.Transparent;
        Background = _clean || _mini ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(11, 14, 20));

        if (_clean)
        {
            // Exactly the video's 16:9 shape, so no empty bars are drawn around it
            var width = Math.Min(ActualWidth, ActualHeight * 16 / 9);
            Web.Width = width;
            Web.Height = width * 9 / 16;
        }
        else
        {
            Web.Width = Web.Height = double.NaN;
        }
    }

    private Window Main => Window.GetWindow(this)!;

    public async Task Run(string script)
    {
        if (Web.CoreWebView2 != null) await Web.ExecuteScriptAsync(script);
    }

    private async Task<bool> StartAsync()
    {
        try
        {
            var site = Path.Combine(Folder, "youtube");
            Directory.CreateDirectory(site);
            File.WriteAllText(Path.Combine(site, "player.html"), Page);
            if (Web.CoreWebView2 == null)
            {
                _environment ??= await CoreWebView2Environment.CreateAsync(null, Path.Combine(Folder, "webview"),
                    new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                await Web.EnsureCoreWebView2Async(_environment);
                Web.CoreWebView2!.SetVirtualHostNameToFolderMapping(Host, site, CoreWebView2HostResourceAccessKind.Allow);
                Web.CoreWebView2.WebMessageReceived += (_, e) => Receive(e.TryGetWebMessageAsString());
                Web.CoreWebView2.ProcessFailed += (_, e) => Failed(e.ProcessFailedKind);
            }

            var loaded = new TaskCompletionSource<bool>();
            void Done(object? sender, CoreWebView2NavigationCompletedEventArgs e)
            {
                Web.CoreWebView2.NavigationCompleted -= Done;
                loaded.TrySetResult(e.IsSuccess);
            }
            Web.CoreWebView2.NavigationCompleted += Done;
            Web.CoreWebView2.Navigate($"https://{Host}/player.html");
            return await loaded.Task;
        }
        catch (Exception ex) { ShowError("YouTube could not start: " + ex.Message); return false; }
    }

    private async Task Play(string video, string list)
    {
        SaveYouTubeResume();
        _browsing = false;
        _lastId = "";
        _speedAppliedId = "";
        _lastPos = _lastDur = 0;
        _playlist = list != "";
        ApplyFade();
        if (_pageBroken) { _ready = null; _pageBroken = false; }
        _error = false;
        Status.Text = "Loading...";
        _loadTimer.Stop();
        _loadTimer.Start();
        Arrange();
        Keyboard.ClearFocus();
        if (!await (_ready ??= StartAsync()))
        {
            _ready = null;
            if (!_error) ShowError("YouTube could not load. Check your internet.");
            return;
        }
        if (_browsing || !IsVisible || _quickHidden)
        {
            _loadTimer.Stop();
            if (_quickHidden) Status.Text = "Paused";
            return;   // the user went back or hid the window while it was starting
        }
        var startSeconds = list == "" && video != "" ? (int)Math.Floor(ResumeStore.Get(ResumeStore.YouTubeKey(video))) : 0;
        try { await Run($"load({JsonSerializer.Serialize(video)},{JsonSerializer.Serialize(list)},{startSeconds})"); }
        catch (Exception ex) { ShowError("Playback failed: " + ex.Message); }
    }

    private void ShowError(string message)
    {
        _loadTimer.Stop();
        _error = true;
        _errorAt = DateTime.Now;
        _playing = false;
        Status.Text = message;
        if (_browsing) Message.Text = message;
        Arrange();
    }

    private void Failed(CoreWebView2ProcessFailedKind kind)
    {
        if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            ShowError("The video engine closed. Restart PIX Float to use YouTube again.");
        else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
        {
            _pageBroken = true;
            ShowError("The video player crashed. Paste the link again.");
        }
    }

    public void SaveYouTubeResume()
    {
        if (_lastId != "" && _lastDur > 0 && !_playlist)
            ResumeStore.Save(ResumeStore.YouTubeKey(_lastId), _lastPos, _lastDur);
    }

    /// <summary>Stops timers and closes the WebView2 processes when the app closes.</summary>
    public void Shutdown()
    {
        SaveYouTubeResume();
        _watchTimer.Stop();
        _loadTimer.Stop();
        Web.Dispose();
    }

    private void Receive(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.TryGetProperty("error", out var error))
        {
            if (r.TryGetProperty("reload", out _)) _pageBroken = true;
            ShowError(error.GetString()!);
            return;
        }

        if (_browsing)
        {
            // A video that finishes loading after "Back to browse" must not play unseen
            if (r.GetProperty("s").GetInt32() == 1) _ = Run("player?.pauseVideo()");
            return;
        }

        double t = r.GetProperty("t").GetDouble(), d = r.GetProperty("d").GetDouble();
        _lastPos = t;
        _lastDur = d;
        _updating = true;
        Timeline.Maximum = Math.Max(1, d);
        if (!Timeline.IsMouseCaptureWithin) Timeline.Value = t;
        _updating = false;
        Now.Text = TimeSpan.FromSeconds(t).ToString(t >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
        Total.Text = TimeSpan.FromSeconds(d).ToString(d >= 3600 ? @"h\:mm\:ss" : @"m\:ss");

        var id = r.GetProperty("id").GetString()!;
        var title = r.GetProperty("title").GetString()!;
        var state = r.GetProperty("s").GetInt32();
        if (_quickHidden)
        {
            _loadTimer.Stop();
            _playing = false;
            PlayButton.Content = FindResource("Icon.Play");
            if (state is 1 or 3) _ = Run("player?.pauseVideo();player?.mute()");
            if (state == 0 && id != _endedId) _endedId = id;   // do not trigger autoplay when shown again
            return;
        }
        _playing = state == 1 || (state == 3 && _playing);   // 1 = playing, 3 = buffering
        PlayButton.Content = FindResource(state == 1 ? "Icon.Pause" : "Icon.Play");
        if (state == 1)
        {
            _loadTimer.Stop();
            // Keep an error readable for a few seconds, even if the previous video is still playing
            if (_error && DateTime.Now - _errorAt > TimeSpan.FromSeconds(6)) { _error = false; Arrange(); }
        }
        // state 0 = ended. A pasted playlist advances by itself.
        if (state == 1 && id != "" && id != _speedAppliedId)
        {
            _speedAppliedId = id;
            _ = ApplySpeedAsync();
        }
        if (state == 1) _endedId = "";
        else if (state == 0 && id != _endedId)
        {
            _endedId = id;
            if (id != "") ResumeStore.Clear(ResumeStore.YouTubeKey(id));
            if (AutoPlay.IsChecked == true && !_playlist) _ = Step(1);
        }
        if (state == 1 && !_playlist && id != "" && d > 0 && DateTime.UtcNow - _lastResumeSave > TimeSpan.FromSeconds(5))
        {
            _lastResumeSave = DateTime.UtcNow;
            ResumeStore.Save(ResumeStore.YouTubeKey(id), t, d);
        }
        if (state != 1 || title == "") return;
        if (!_error) Status.Text = title;
        if (id == _lastId) return;

        _lastId = id;
        _history.RemoveAll(v => v.Id == id);
        _history.Insert(0, new Video(id, title, r.GetProperty("ch").GetString()!)
                           { Duration = d > 0 ? Format(TimeSpan.FromSeconds(d)) : "", Watched = DateTime.Now });
        if (_history.Count > 100) _history.RemoveAt(100);
        SaveHistory();
    }

    private void SaveHistory()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(HistoryFile, JsonSerializer.Serialize(_history));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = "Could not save history.";
        }
    }

    private async void Toggle_Click(object s, RoutedEventArgs e) => await Run("player?.getPlayerState()===1?player.pauseVideo():player?.playVideo()");
    private async void Stop_Click(object s, RoutedEventArgs e) { _lastId = ""; _loadTimer.Stop(); await Run("player?.stopVideo()"); }
    private async void Rewind_Click(object s, RoutedEventArgs e) => await Run("player?.seekTo(player.getCurrentTime()-10,true)");
    private async void Forward_Click(object s, RoutedEventArgs e) => await Run("player?.seekTo(player.getCurrentTime()+10,true)");
    private async void Mute_Click(object s, RoutedEventArgs e) { _muted = !_muted; MuteButton.Content = FindResource(_muted ? "Icon.Mute" : "Icon.Volume"); await Run(_muted ? "player?.mute()" : "player?.unMute()"); }
    private async void Volume_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (IsLoaded) await Run($"player?.setVolume({(int)e.NewValue})"); }
    private async void Speed_Changed(object s, SelectionChangedEventArgs e) { if (IsLoaded) await ApplySpeedAsync(); }
    private async Task ApplySpeedAsync()
    {
        if (SpeedBox.SelectedItem is ComboBoxItem item && double.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate))
        {
            try { await Run($"player?.setPlaybackRate({rate.ToString(System.Globalization.CultureInfo.InvariantCulture)})"); }
            catch { /* window may be closing */ }
        }
    }
    private async void Seek_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (!_updating && IsLoaded) await Run($"player?.seekTo({(int)e.NewValue},true)"); }
    // Fades the video, browse screen and title bar; the control bar stays readable
    private void Fade_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (IsLoaded) ApplyFade(); }

    public void ApplyFade() => SetOpacity(Fade.Value / 100);

    public async Task TogglePlayPauseAsync()
    {
        try { await Run("player?.getPlayerState()===1?player.pauseVideo():player?.playVideo()"); }
        catch { /* window may be closing */ }
    }

    public async Task SeekRelativeAsync(int seconds)
    {
        try { await Run($"player?.seekTo(Math.max(0,(player.getCurrentTime()||0)+({seconds})),true)"); }
        catch { /* window may be closing */ }
    }

    public void AdjustFade(double delta) => Fade.Value = Math.Clamp(Fade.Value + delta, Fade.Minimum, Fade.Maximum);

    public Task NextAsync() => Step(1);
    public Task PreviousAsync() => Step(-1);

    private void SetOpacity(double value)
    {
        Browse.Opacity = value;
        VideoHost.Opacity = _browsing ? 0 : value;   // the WebView2 control's own Opacity is read-only
        if (Main.FindName("TopBar") is UIElement top) top.Opacity = value;
    }

    public bool TryGetPreMiniState(out Rect bounds, out bool alwaysOnTop)
    {
        bounds = _before;
        alwaysOnTop = _wasTopmost;
        return _mini;
    }

    private void Mini_Click(object s, RoutedEventArgs e)
    {
        if (_full) Full_Click(s, e);
        var w = Main;
        w.WindowState = WindowState.Normal;
        _mini = !_mini;
        if (_mini)
        {
            _before = new Rect(w.Left, w.Top, w.Width, w.Height);
            _wasTopmost = w.Topmost;
            w.Width = 480;
            w.Height = 270;
            w.Topmost = true;
            PinButton.IsChecked = true;
        }
        else
        {
            w.Width = _before.Width;
            w.Height = _before.Height;
            w.Topmost = _wasTopmost;
        }
        UpdateFrame();
        Arrange();
    }

    private void Pin_Click(object s, RoutedEventArgs e) => Main.Topmost = PinButton.IsChecked == true;
    private void Close_Click(object s, RoutedEventArgs e) => Main.Close();

    private void Surface_Down(object s, MouseButtonEventArgs e)
    {
        _pressed = true;
        _pressPoint = e.GetPosition(this);
        Surface.CaptureMouse();
    }

    private void Surface_Move(object s, MouseEventArgs e)
    {
        if (!_pressed || e.LeftButton != MouseButtonState.Pressed) return;
        var moved = e.GetPosition(this) - _pressPoint;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _pressed = false;
        Surface.ReleaseMouseCapture();
        Main.DragMove();
    }

    private void Surface_Up(object s, MouseButtonEventArgs e)
    {
        var click = _pressed;
        _pressed = false;
        Surface.ReleaseMouseCapture();
        if (click) Toggle_Click(s, e);
    }

    public bool ExitFullScreenIfActive()
    {
        if (!_full) return false;
        Full_Click(this, new RoutedEventArgs());
        return true;
    }

    private void Full_Click(object s, RoutedEventArgs e)
    {
        _full = !_full;
        Main.WindowState = _full ? WindowState.Maximized : WindowState.Normal;
        Arrange();
    }

    public async Task EnterQuickHideAsync()
    {
        if (_quickHidden) return;
        _quickHidden = true;
        _muteBeforeQuickHide = _muted;
        _loadTimer.Stop();
        _playing = false;
        PlayButton.Content = FindResource("Icon.Play");
        try { await Run("player?.pauseVideo();player?.mute()"); }
        catch { /* window may be closing */ }
    }

    public async Task ExitQuickHideAsync()
    {
        if (!_quickHidden) return;
        _quickHidden = false;
        try { await Run(_muteBeforeQuickHide ? "player?.mute()" : "player?.unMute()"); }
        catch { /* window may be closing */ }
    }

    public async void Leave()
    {
        SaveYouTubeResume();
        if (_mini) Mini_Click(this, new RoutedEventArgs());
        if (_full) Full_Click(this, new RoutedEventArgs());
        _playing = _clean = false;
        _loadTimer.Stop();
        UpdateFrame();
        UpdateCursor();
        Arrange();
        Visibility = Visibility.Collapsed;
        SetOpacity(1);
        await Run("player?.pauseVideo()");
    }

    private void Back_Click(object s, RoutedEventArgs e) => Leave();
}
