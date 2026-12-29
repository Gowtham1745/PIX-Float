using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace PIX.Float;

public partial class YouTubeWindow : Window
{
    private const string Host = "app.pixfloat.example";
    private Task<bool>? _ready;

    // The official YouTube IFrame player. Its own controls, ads and branding stay as they are.
    private const string Page = """
<!DOCTYPE html><html><head><meta name="referrer" content="strict-origin-when-cross-origin">
<style>html,body,#p{margin:0;width:100%;height:100%;background:#0B0E14;overflow:hidden}</style></head>
<body><div id="p"></div><script>
let player, pending;
const say = t => chrome.webview.postMessage(t);
function load(v, l) {
  if (!player || !player.loadVideoById) { pending = [v, l]; return; }
  if (l) player.loadPlaylist({ listType: 'playlist', list: l }); else player.loadVideoById(v);
}
function onYouTubeIframeAPIReady() {
  player = new YT.Player('p', { width: '100%', height: '100%',
    playerVars: { playsinline: 1, origin: location.origin },
    events: {
      onReady: () => { if (pending) load(...pending); },
      onStateChange: e => { if (e.data === 1) say(player.getVideoData().title); },
      onError: e => say(
        e.data === 100 ? 'This video was removed or is private.' :
        e.data === 101 || e.data === 150 ? 'The owner does not allow this video to play outside YouTube.' :
        'YouTube could not play this video (error ' + e.data + ').')
    } });
}
const s = document.createElement('script');
s.src = 'https://www.youtube.com/iframe_api';
s.onerror = () => say('Cannot reach YouTube. Check your internet connection.');
document.head.appendChild(s);
</script></body></html>
""";

    public YouTubeWindow()
    {
        InitializeComponent();
        StateChanged += async (_, _) =>
        {
            // No background playback: pause when minimised
            if (WindowState == WindowState.Minimized && Web.CoreWebView2 != null)
                await Web.ExecuteScriptAsync("player?.pauseVideo?.()");
        };
        Closed += (_, _) => Web.Dispose();
    }

    private async Task<bool> StartAsync()
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");
            var site = Path.Combine(folder, "youtube");
            Directory.CreateDirectory(site);
            File.WriteAllText(Path.Combine(site, "player.html"), Page);

            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(folder, "webview"), options);
            await Web.EnsureCoreWebView2Async(env);

            // A real https address gives YouTube the Referer it requires
            var core = Web.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping(Host, site, CoreWebView2HostResourceAccessKind.Allow);
            core.WebMessageReceived += (_, e) => Status.Text = e.TryGetWebMessageAsString();
            core.ContainsFullScreenElementChanged += (_, _) => SetFullScreen(core.ContainsFullScreenElement);

            var loaded = new TaskCompletionSource<bool>();
            core.NavigationCompleted += (_, e) => loaded.TrySetResult(e.IsSuccess);
            core.Navigate($"https://{Host}/player.html");
            return await loaded.Task;
        }
        catch (Exception ex)
        {
            Status.Text = "YouTube player could not start. Is the WebView2 Runtime installed? " + ex.Message;
            return false;
        }
    }

    private async void Play_Click(object sender, RoutedEventArgs e)
    {
        if (!YouTubeLink.TryParse(UrlBox.Text, out var video, out var list))
        {
            Status.Text = "That is not a YouTube video or playlist link.";
            return;
        }

        Status.Text = "Loading...";
        if (!await (_ready ??= StartAsync())) { _ready = null; return; }
        await Web.ExecuteScriptAsync($"load({JsonSerializer.Serialize(video)},{JsonSerializer.Serialize(list)})");
    }

    private void SetFullScreen(bool on)
    {
        if (on) { WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; }
        else { WindowStyle = WindowStyle.SingleBorderWindow; WindowState = WindowState.Normal; }
    }

    private void Pin_Click(object sender, RoutedEventArgs e) => Topmost = PinBox.IsChecked == true;

    private void Mini_Click(object sender, RoutedEventArgs e)
    {
        var mini = Width > 600;
        WindowState = WindowState.Normal;
        (Width, Height) = mini ? (500, 380) : (960, 620);
        Topmost = mini;
        PinBox.IsChecked = mini;
    }
}
