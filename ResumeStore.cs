using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PIX.Float;

/// <summary>
/// Stores playback resume positions for local media and YouTube videos in %LocalAppData%\PIXFloat\resume.json.
/// </summary>
internal static class ResumeStore
{
    private sealed record Entry(double Seconds, DateTime UpdatedUtc);

    private const int MaxEntries = 200;
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");
    private static readonly string FilePath = Path.Combine(Folder, "resume.json");
    private static readonly object Gate = new();
    private static Dictionary<string, Entry>? _entries;

    public static string LocalKey(string path) => "local:" + Path.GetFullPath(path).ToLowerInvariant();
    public static string YouTubeKey(string videoId) => "yt:" + videoId;

    private static Dictionary<string, Entry> Load()
    {
        if (_entries != null) return _entries;
        try
        {
            if (File.Exists(FilePath))
                _entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(FilePath)) ?? new();
            else
                _entries = new();
        }
        catch
        {
            _entries = new();
        }
        return _entries;
    }

    public static double Get(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return 0;
        lock (Gate)
        {
            var map = Load();
            return map.TryGetValue(key, out var e) && double.IsFinite(e.Seconds) && e.Seconds >= 5 ? e.Seconds : 0;
        }
    }

    public static void Save(string key, double positionSeconds, double durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(key) || !double.IsFinite(positionSeconds) || !double.IsFinite(durationSeconds))
            return;

        lock (Gate)
        {
            var map = Load();
            var nearlyFinished = durationSeconds <= 10 || positionSeconds >= durationSeconds - 10 || (positionSeconds / durationSeconds) >= 0.95;
            var changed = false;

            if (nearlyFinished || positionSeconds < 5)
            {
                changed = map.Remove(key);
            }
            else
            {
                map[key] = new Entry(positionSeconds, DateTime.UtcNow);
                changed = true;
                if (map.Count > MaxEntries)
                {
                    foreach (var oldest in map.OrderBy(kv => kv.Value.UpdatedUtc).Take(map.Count - MaxEntries).Select(kv => kv.Key).ToList())
                        map.Remove(oldest);
                }
            }

            if (!changed) return;
            Persist(map);
        }
    }

    public static void Clear(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        lock (Gate)
        {
            var map = Load();
            if (map.Remove(key)) Persist(map);
        }
    }

    private static void Persist(Dictionary<string, Entry> map)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(map));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore write errors so playback/exit is never interrupted
        }
    }
}
