using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml;

namespace PIX.Float;

// Browse screen: search, For You, history and the API key
public partial class YouTubeView
{
    private const string Api = "https://www.googleapis.com/youtube/v3/";
    private const string NoKey = "Search and For You need an API key. Pasted links and History work without it.";
    private readonly Dictionary<string, List<Video>> _searches = new(StringComparer.OrdinalIgnoreCase);
    private List<Video>? _feed;
    private string _feedSeed = "";
    private int _request;          // only the newest request may update the screen
    private bool _historyTab;
    private List<Video> _queue = new();   // the list the current video was picked from
    private int _queueIndex = -1;
    private bool _playlist;
    private string _endedId = "";

    private sealed class ApiException : Exception
    {
        public bool BadKey { get; }
        public bool Quota { get; }
        public ApiException(string message, bool badKey = false, bool quota = false) : base(message) { BadKey = badKey; Quota = quota; }
    }

    private static string ReadKey()
    {
        try { return File.Exists(KeyFile) ? File.ReadAllText(KeyFile).Trim() : ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    private static string Format(TimeSpan t) => t.ToString(t.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");

    // ---- API ----

    private static async Task<JsonDocument> Get(string query, string key)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Api + query);
            request.Headers.TryAddWithoutValidation("X-Goog-Api-Key", key);   // keeps the key out of URLs
            using var response = await Http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (response.IsSuccessStatusCode) return JsonDocument.Parse(body);

            if (response.StatusCode == HttpStatusCode.TooManyRequests || body.Contains("quotaExceeded") ||
                body.Contains("rateLimitExceeded", StringComparison.OrdinalIgnoreCase) || body.Contains("dailyLimitExceeded"))
                throw new ApiException("YouTube API quota exceeded — try again later.", quota: true);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new ApiException("YouTube rejected the API key. Check the key and that YouTube Data API v3 is enabled for it.", badKey: true);
            throw new ApiException($"YouTube returned error {(int)response.StatusCode}. Try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new ApiException("Cannot reach YouTube. Check your internet.");
        }
    }

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? WebUtility.HtmlDecode(v.GetString() ?? "") : "";

    private static async Task<List<Video>> SearchAsync(string text, int count, string key)
    {
        using var doc = await Get($"search?part=snippet&type=video&videoEmbeddable=true&maxResults={count}&q={Uri.EscapeDataString(text)}", key);
        var found = new List<Video>();
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            var id = Text(item.GetProperty("id"), "videoId");
            var sn = item.GetProperty("snippet");
            if (id != "") found.Add(new Video(id, Text(sn, "title"), Text(sn, "channelTitle")));
        }
        return found;
    }

    private static string ReadDuration(JsonElement item)
    {
        if (!item.TryGetProperty("contentDetails", out var details)) return "";
        var iso = Text(details, "duration");
        try
        {
            var time = XmlConvert.ToTimeSpan(iso);
            return time > TimeSpan.Zero ? Format(time) : "";   // live streams report zero
        }
        catch (FormatException) { return ""; }
    }

    // Search results carry no duration, so ask for all of them in one cheap call
    private static async Task<List<Video>> AddDurations(List<Video> videos, string key)
    {
        if (videos.Count == 0) return videos;
        try
        {
            using var doc = await Get("videos?part=contentDetails&id=" + string.Join(",", videos.Take(50).Select(v => v.Id)), key);
            var times = doc.RootElement.GetProperty("items").EnumerateArray()
                           .ToDictionary(i => Text(i, "id"), ReadDuration);
            return videos.Select(v => v with { Duration = times.GetValueOrDefault(v.Id, "") }).ToList();
        }
        catch (ApiException) { return videos; }
    }

    private static async Task<List<Video>> TrendingAsync(string key)
    {
        string region;
        try { region = RegionInfo.CurrentRegion.TwoLetterISORegionName; }
        catch (ArgumentException) { region = "IN"; }
        if (region.Length != 2) region = "IN";

        using var doc = await Get($"videos?part=snippet,contentDetails&chart=mostPopular&maxResults=24&regionCode={region}", key);
        return doc.RootElement.GetProperty("items").EnumerateArray()
                  .Select(i => new Video(Text(i, "id"), Text(i.GetProperty("snippet"), "title"), Text(i.GetProperty("snippet"), "channelTitle"))
                               { Duration = ReadDuration(i) })
                  .ToList();
    }

    // ---- Screen ----

    private void Prepare(bool history, bool searching)
    {
        _request++;
        _historyTab = history;
        HomeTab.FontWeight = history ? FontWeights.Normal : FontWeights.Bold;
        HistoryTab.FontWeight = history ? FontWeights.Bold : FontWeights.Normal;
        ClearSearchButton.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        RefreshButton.Visibility = !history && !searching ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        ResumeButton.Visibility = _lastId != "" ? Visibility.Visible : Visibility.Collapsed;
        KeyPanel.Visibility = ReadKey() == "" ? Visibility.Visible : Visibility.Collapsed;
        Busy.Visibility = Visibility.Collapsed;
        Message.Text = "";
        Items.ItemsSource = null;
        Scroller.ScrollToTop();
    }

    private void ShowList(List<Video> videos, string empty)
    {
        Items.ItemsSource = videos;
        Message.Text = videos.Count == 0 ? empty : "";
    }

    private void ShowHistory()
    {
        Prepare(history: true, searching: false);
        ShowList(_history.ToList(), "No history yet");
    }

    private async Task LoadAsync(Func<string, Task<List<Video>>> fetch, Action<List<Video>> keep)
    {
        var request = _request;
        var key = ReadKey();
        if (key == "") { Message.Text = NoKey; return; }
        Busy.Visibility = Visibility.Visible;
        try
        {
            var videos = await fetch(key);
            keep(videos);
            if (request == _request) ShowList(videos, "No results found");
        }
        catch (ApiException ex)
        {
            if (request != _request) return;
            Message.Text = ex.Message;
            if (ex.BadKey) KeyPanel.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            if (request == _request) Message.Text = "YouTube sent an unexpected reply. Try again.";
        }
        finally
        {
            if (request == _request) Busy.Visibility = Visibility.Collapsed;
        }
    }

    private async void ShowHome(bool refresh)
    {
        Prepare(history: false, searching: false);

        // A new search costs quota, so the feed is rebuilt only when the top channels change
        var channels = _history.Take(30).Where(v => v.Channel != "").GroupBy(v => v.Channel)
                               .OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key).ToList();
        var seed = string.Join("|", channels.OrderBy(n => n));
        if (!refresh && _feed != null && seed == _feedSeed) { ShowList(_feed, "No results found"); return; }

        await LoadAsync(async key =>
        {
            var watched = _history.Select(v => v.Id).ToHashSet();
            var found = new List<Video>();
            foreach (var channel in channels) found.AddRange(await SearchAsync(channel, 8, key));
            found = found.Where(v => !watched.Contains(v.Id)).DistinctBy(v => v.Id).ToList();
            return found.Count > 0 ? await AddDurations(found, key) : await TrendingAsync(key);
        }, videos => { _feed = videos; _feedSeed = seed; });
    }

    private async Task SearchOrOpen()
    {
        var text = UrlBox.Text.Trim();
        if (text == "") return;
        if (YouTubeLink.TryParse(text, out var video, out var list))
        {
            // Next after a pasted link continues with For You, or History if there is no feed yet
            _queue = (_feed ?? _history).Where(v => v.Id != video).ToList();
            _queueIndex = -1;
            await Play(video, list);
            return;
        }

        Prepare(history: false, searching: true);
        if (text.Contains("://") || text.Contains("youtube.com") || text.Contains("youtu.be"))
        {
            Message.Text = "That is not a YouTube video or playlist link.";
            return;
        }
        if (_searches.TryGetValue(text, out var cached)) { ShowList(cached, "No results found"); return; }
        await LoadAsync(async key => await AddDurations(await SearchAsync(text, 20, key), key),
                        videos => _searches[text] = videos);
    }

    private async void SaveKey_Click(object s, RoutedEventArgs e)
    {
        var key = KeyBox.Password.Trim();
        if (key == "") { Message.Text = "Paste your API key first."; return; }

        SaveButton.IsEnabled = false;
        Busy.Visibility = Visibility.Visible;
        var note = "";
        try
        {
            try { using var test = await Get("search?part=snippet&type=video&maxResults=1&q=test", key); }
            catch (ApiException ex) when (ex.Quota) { note = ex.Message; }   // the key works but is used up today
            Directory.CreateDirectory(Folder);
            File.WriteAllText(KeyFile, key);
            KeyBox.Clear();
            if (_historyTab) ShowHistory(); else ShowHome(true);
            if (note != "") Message.Text = "Key saved. " + note;
        }
        catch (ApiException ex) { Message.Text = ex.Message; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message.Text = "Could not save the key."; }
        finally
        {
            SaveButton.IsEnabled = true;
            if (note != "" || KeyBox.Password != "") Busy.Visibility = Visibility.Collapsed;
        }
    }

    // ---- Switching between browsing and playing ----

    private async void ShowBrowse()
    {
        if (_mini) Mini_Click(this, new RoutedEventArgs());
        _browsing = true;
        _playing = _clean = _error = false;
        _loadTimer.Stop();
        UpdateFrame();
        UpdateCursor();
        Arrange();
        ApplyFade();
        if (_historyTab) ShowHistory(); else ShowHome(false);
        await Run("player?.pauseVideo()");
    }

    public bool HandleEscape()
    {
        if (ExitFullScreenIfActive()) return true;
        if (_browsing) return false;
        ShowBrowse();
        return true;
    }

    private async void Resume_Click(object s, RoutedEventArgs e)
    {
        _browsing = false;
        Arrange();
        ApplyFade();
        await Run("player?.playVideo()");
    }

    private async void Card_Click(object s, RoutedEventArgs e)
    {
        if (((FrameworkElement)s).DataContext is not Video v) return;
        _queue = (Items.ItemsSource as List<Video>)?.ToList() ?? new();
        _queueIndex = _queue.IndexOf(v);
        await Play(v.Id, "");
    }

    private async Task Step(int direction)
    {
        if (_quickHidden) return;
        if (_playlist)
        {
            await Run(direction > 0 ? "player?.nextVideo()" : "player?.previousVideo()");
            return;
        }
        var next = _queueIndex + direction;
        if (next >= 0 && next < _queue.Count)
        {
            _queueIndex = next;
            await Play(_queue[next].Id, "");
        }
        else if (direction < 0) await Run("player?.seekTo(0,true)");
        else Status.Text = "No more videos in this list.";
    }

    private async void Previous_Click(object s, RoutedEventArgs e) => await Step(-1);
    private async void Next_Click(object s, RoutedEventArgs e) => await Step(1);

    private void Browse_Click(object s, RoutedEventArgs e) => ShowBrowse();
    private void Home_Click(object s, RoutedEventArgs e) { UrlBox.Clear(); ShowHome(false); }
    private void Refresh_Click(object s, RoutedEventArgs e) => ShowHome(true);
    private void History_Click(object s, RoutedEventArgs e) => ShowHistory();
    private void Clear_Click(object s, RoutedEventArgs e) { _history.Clear(); _lastId = ""; SaveHistory(); ShowHistory(); }
    private async void Search_Click(object s, RoutedEventArgs e) => await SearchOrOpen();
    private async void Url_KeyDown(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await SearchOrOpen(); } }
    private void Url_TextChanged(object s, TextChangedEventArgs e) => Placeholder.Visibility = UrlBox.Text == "" ? Visibility.Visible : Visibility.Collapsed;
}
