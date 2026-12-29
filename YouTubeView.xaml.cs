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
}

public partial class YouTubeView : UserControl
{
    private const string Host = "app.pixfloat.example";
    private static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");
    private static readonly string HistoryFile = Path.Combine(Folder, "history.json");
    private static readonly string KeyFile = Path.Combine(Folder, "apikey.txt");
    private static readonly HttpClient Http = new();
    private List<Video> _history = new();
    private Task<bool>? _ready;
    private bool _updating, _muted, _mini, _full;
    private string _lastId = "";
    private Rect _before;
    private bool _playing, _clean, _library = true;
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
function load(v,l){ if(!player||!player.loadVideoById){pending=[v,l];return;}
 if(l) player.loadPlaylist({listType:'playlist',list:l}); else player.loadVideoById(v); }
function onYouTubeIframeAPIReady(){ player=new YT.Player('p',{width:'100%',height:'100%',
 playerVars:{controls:0,playsinline:1,origin:location.origin},
 events:{onReady:()=>{if(pending)load(...pending)},
 onError:e=>send({error:(e.data===101||e.data===150)?'The owner does not allow this video outside YouTube.':'This video cannot be played (error '+e.data+').'})}});
 setInterval(()=>{ if(!player||!player.getVideoData)return; const d=player.getVideoData();
  send({t:player.getCurrentTime()||0,d:player.getDuration()||0,s:player.getPlayerState(),id:d.video_id||'',title:d.title||'',ch:d.author||''}) },500); }
const s=document.createElement('script'); s.src='https://www.youtube.com/iframe_api';
s.onerror=()=>send({error:'Cannot reach YouTube. Check your internet.'}); document.head.appendChild(s);
</script></body></html>
""";

    public YouTubeView()
    {
        InitializeComponent();
        try { _history = JsonSerializer.Deserialize<List<Video>>(File.ReadAllText(HistoryFile)) ?? new(); }
        catch { /* first run or damaged file */ }
        Items.ItemsSource = _history;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => Watch();
        timer.Start();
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

        var clean = _playing && !UrlBox.IsKeyboardFocused && !KeyBox.IsKeyboardFocused
                    && !(inside && DateTime.Now - _lastActive < TimeSpan.FromSeconds(2.5));
        if (clean == _clean) return;

        _clean = clean;
        CleanChanged?.Invoke(clean);
        Arrange();
    }

    // Decides what is visible for the current window size
    private void Arrange()
    {
        var small = Main != null && (Main.ActualHeight < 420 || Main.ActualWidth < 640);
        Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

        LinkBar.Visibility = Show(!_clean && !small && !_full && !_mini);
        Side.Visibility = Show(!_clean && !small && !_full && !_mini && _library);
        Bar.Visibility = Show(!_clean);
        TimelineRow.Visibility = Status.Visibility = Show(!small);
        Volume.Visibility = Show(!small);
        Background = _clean ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(11, 14, 20));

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
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Folder, "webview"),
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
            await Web.EnsureCoreWebView2Async(env);
            Web.CoreWebView2.SetVirtualHostNameToFolderMapping(Host, site, CoreWebView2HostResourceAccessKind.Allow);
            Web.CoreWebView2.WebMessageReceived += (_, e) => Receive(e.TryGetWebMessageAsString());
            var loaded = new TaskCompletionSource<bool>();
            Web.CoreWebView2.NavigationCompleted += (_, e) => loaded.TrySetResult(e.IsSuccess);
            Web.CoreWebView2.Navigate($"https://{Host}/player.html");
            return await loaded.Task;
        }
        catch (Exception ex) { Status.Text = "YouTube could not start: " + ex.Message; return false; }
    }

    private async Task Play(string video, string list)
    {
        Status.Text = "Loading...";
        Keyboard.ClearFocus();
        if (!await (_ready ??= StartAsync())) { _ready = null; return; }
        await Run($"load({JsonSerializer.Serialize(video)},{JsonSerializer.Serialize(list)})");
    }

    private void Receive(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.TryGetProperty("error", out var error)) { Status.Text = error.GetString(); return; }

        double t = r.GetProperty("t").GetDouble(), d = r.GetProperty("d").GetDouble();
        _updating = true;
        Timeline.Maximum = Math.Max(1, d);
        if (!Timeline.IsMouseCaptureWithin) Timeline.Value = t;
        _updating = false;
        Now.Text = TimeSpan.FromSeconds(t).ToString(t >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
        Total.Text = TimeSpan.FromSeconds(d).ToString(d >= 3600 ? @"h\:mm\:ss" : @"m\:ss");

        var id = r.GetProperty("id").GetString()!;
        var title = r.GetProperty("title").GetString()!;
        var state = r.GetProperty("s").GetInt32();
        _playing = state == 1 || (state == 3 && _playing);   // 1 = playing, 3 = buffering
        if (state != 1 || title == "") return;
        Status.Text = title;
        if (id == _lastId) return;

        _lastId = id;
        _history.RemoveAll(v => v.Id == id);
        _history.Insert(0, new Video(id, title, r.GetProperty("ch").GetString()!));
        if (_history.Count > 100) _history.RemoveAt(100);
        SaveHistory();
    }

    private void SaveHistory()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(HistoryFile, JsonSerializer.Serialize(_history));
        Items.Items.Refresh();
    }

    private void History_Click(object s, RoutedEventArgs e) { KeyPanel.Visibility = Visibility.Collapsed; Items.ItemsSource = _history; }

    private void Clear_Click(object s, RoutedEventArgs e) { _history.Clear(); _lastId = ""; SaveHistory(); }

    // Recommendations: search the channels watched most among recent videos
    private async void ForYou_Click(object s, RoutedEventArgs e)
    {
        if (!File.Exists(KeyFile)) { KeyPanel.Visibility = Visibility.Visible; Status.Text = "Paste a free YouTube Data API key to get recommendations."; return; }
        if (_history.Count == 0) { Status.Text = "Watch a few videos first."; return; }
        try
        {
            var key = File.ReadAllText(KeyFile).Trim();
            var found = new List<Video>();
            var channels = _history.Take(30).GroupBy(v => v.Channel).OrderByDescending(g => g.Count()).Take(3);
            foreach (var channel in channels)
            {
                var url = "https://www.googleapis.com/youtube/v3/search?part=snippet&type=video&videoEmbeddable=true&maxResults=8" +
                          $"&q={Uri.EscapeDataString(channel.Key)}&key={Uri.EscapeDataString(key)}";
                using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
                foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
                {
                    var sn = item.GetProperty("snippet");
                    var id = item.GetProperty("id").GetProperty("videoId").GetString()!;
                    if (_history.All(v => v.Id != id) && found.All(v => v.Id != id))
                        found.Add(new Video(id, WebUtility.HtmlDecode(sn.GetProperty("title").GetString()!), sn.GetProperty("channelTitle").GetString()!));
                }
            }
            Items.ItemsSource = found;
        }
        catch (Exception) { KeyPanel.Visibility = Visibility.Visible; Status.Text = "Could not get recommendations. Check the key, its daily limit and your internet."; }
    }

    private void SaveKey_Click(object s, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(KeyFile, KeyBox.Password.Trim());
        KeyPanel.Visibility = Visibility.Collapsed;
        ForYou_Click(s, e);
    }

    private async void Item_Selected(object s, SelectionChangedEventArgs e)
    {
        if (Items.SelectedItem is not Video v) return;
        Items.SelectedItem = null;
        await Play(v.Id, "");
    }

    private async void Load_Click(object s, RoutedEventArgs e)
    {
        if (YouTubeLink.TryParse(UrlBox.Text, out var video, out var list)) await Play(video, list);
        else Status.Text = "That is not a YouTube video or playlist link.";
    }

    private void Url_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Load_Click(s, e); }
    private async void Toggle_Click(object s, RoutedEventArgs e) => await Run("player?.getPlayerState()===1?player.pauseVideo():player?.playVideo()");
    private async void Stop_Click(object s, RoutedEventArgs e) { _lastId = ""; await Run("player?.stopVideo()"); }
    private async void Rewind_Click(object s, RoutedEventArgs e) => await Run("player?.seekTo(player.getCurrentTime()-10,true)");
    private async void Forward_Click(object s, RoutedEventArgs e) => await Run("player?.seekTo(player.getCurrentTime()+10,true)");
    private async void Mute_Click(object s, RoutedEventArgs e) { _muted = !_muted; await Run(_muted ? "player?.mute()" : "player?.unMute()"); }
    private async void Volume_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (IsLoaded) await Run($"player?.setVolume({(int)e.NewValue})"); }
    private async void Seek_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (!_updating && IsLoaded) await Run($"player?.seekTo({(int)e.NewValue},true)"); }
    private void Library_Click(object s, RoutedEventArgs e) { _library = !_library; Arrange(); }

    // Fades the whole window, title bar included
    private void Fade_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (IsLoaded) Main.Opacity = e.NewValue / 100; }

    public void ApplyFade() => Main.Opacity = Fade.Value / 100;

    private void Mini_Click(object s, RoutedEventArgs e)
    {
        if (_full) Full_Click(s, e);
        var w = Main;
        w.WindowState = WindowState.Normal;
        _mini = !_mini;
        if (_mini) { _before = new Rect(w.Left, w.Top, w.Width, w.Height); w.Width = 480; w.Height = 440; }
        else { w.Width = _before.Width; w.Height = _before.Height; }
        w.Topmost = _mini;
        Arrange();
    }

    private void Full_Click(object s, RoutedEventArgs e)
    {
        _full = !_full;
        Main.WindowState = _full ? WindowState.Maximized : WindowState.Normal;
        Arrange();
    }

    public async void Leave()
    {
        if (_mini) Mini_Click(this, new RoutedEventArgs());
        if (_full) Full_Click(this, new RoutedEventArgs());
        _playing = _clean = false;
        CleanChanged?.Invoke(false);
        Arrange();
        Visibility = Visibility.Collapsed;
        Main.Opacity = 1;
        await Run("player?.pauseVideo()");
    }

    private void Back_Click(object s, RoutedEventArgs e) => Leave();
}
