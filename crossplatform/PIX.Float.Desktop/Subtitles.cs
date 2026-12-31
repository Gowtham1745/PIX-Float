using System.Globalization;
using System.Text.RegularExpressions;

namespace PIX.Float.Desktop;

internal sealed record SubtitleCue(double Start, double End, string Text);

// Same .srt rules as the Windows app
internal static class Subtitles
{
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Compiled);

    public static List<SubtitleCue> Load(string path)
    {
        var list = new List<SubtitleCue>();
        var text = File.ReadAllText(path).TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');

        foreach (var block in text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2) continue;

            var i = lines[0].Contains("-->") ? 0 : lines.Length >= 3 && lines[1].Contains("-->") ? 1 : -1;
            if (i < 0) continue;

            var parts = lines[i].Split("-->", 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !TryTime(parts[0], out var start) || !TryTime(parts[1], out var end) || end <= start)
                continue;

            var body = Tags.Replace(string.Join("\n", lines.Skip(i + 1)), "").Trim();
            if (body.Length > 0) list.Add(new SubtitleCue(start, end, body));
        }

        list.Sort((a, b) => a.Start.CompareTo(b.Start));
        return list;
    }

    private static bool TryTime(string token, out double seconds)
    {
        var clean = token.Trim().Split(' ')[0].Replace(',', '.');
        var ok = TimeSpan.TryParseExact(clean,
            [@"hh\:mm\:ss\.fff", @"h\:mm\:ss\.fff", @"hh\:mm\:ss\.ff", @"hh\:mm\:ss"],
            CultureInfo.InvariantCulture, out var time);
        seconds = time.TotalSeconds;
        return ok;
    }
}
