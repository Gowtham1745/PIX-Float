using System;
using System.Text.RegularExpressions;

namespace PIX.Float;

/// <summary>Reads a video ID and/or playlist ID from a YouTube link.</summary>
public static class YouTubeLink
{
    public static bool TryParse(string? text, out string video, out string list)
    {
        video = list = "";
        text = text?.Trim() ?? "";
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return false;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.")) host = host[4..];
        if (host is not ("youtube.com" or "m.youtube.com" or "music.youtube.com" or "youtu.be")) return false;

        var parts = uri.AbsolutePath.Trim('/').Split('/');
        if (host == "youtu.be") video = parts[0];
        else if (parts.Length > 1 && parts[0] is "shorts" or "live" or "embed") video = parts[1];

        foreach (var pair in uri.Query.TrimStart('?').Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length < 2) continue;
            if (kv[0] == "v") video = kv[1];
            if (kv[0] == "list") list = kv[1];
        }

        if (!Regex.IsMatch(video, "^[A-Za-z0-9_-]{11}$")) video = "";
        if (!Regex.IsMatch(list, "^[A-Za-z0-9_-]{10,64}$")) list = "";
        return video != "" || list != "";
    }
}
