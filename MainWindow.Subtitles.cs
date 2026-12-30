using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PIX.Float;

// Local .srt subtitle rendering and 0.5x–2x playback speed control for local media.
public partial class MainWindow
{
    private sealed record SubtitleCue(double StartSeconds, double EndSeconds, string Text);

    private static readonly Regex SrtTagRegex = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly double[] SpeedOptions = [0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0];

    private List<SubtitleCue> _subtitles = new();
    private bool _subtitlesVisible = true;
    private double _playbackSpeed = 1.0;
    private bool _subsAndSpeedUiReady;

    private Border? _subtitleBanner;
    private TextBlock? _subtitleText;
    private Button? _ccButton;
    private ComboBox? _speedBox;

    private void InitSubtitlesAndSpeedUi()
    {
        if (_subsAndSpeedUiReady) return;
        _subsAndSpeedUiReady = true;

        _subtitleText = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center
        };

        _subtitleBanner = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(24, 0, 24, 72),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Child = _subtitleText
        };

        // Insert right above VideoPlayer (below FadeOverlay so stealth fade dims subtitles too)
        var insertIndex = Math.Min(1, VideoContainer.Children.Count);
        VideoContainer.Children.Insert(insertIndex, _subtitleBanner);

        // Add CC and Speed controls into the right-hand stack next to FullScreenButton
        if (FullScreenButton.Parent is StackPanel rightPanel)
        {
            _ccButton = new Button
            {
                Content = "CC",
                Width = 34,
                Height = 28,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8, 0, 4, 0),
                ToolTip = "Subtitles (.srt): click to load/toggle, right-click to pick file",
                Style = (Style)FindResource("ControlButton")
            };
            _ccButton.Click += (_, _) => HandleCcClick();
            _ccButton.MouseRightButtonUp += (_, e) => { PickSubtitleFile(); e.Handled = true; };

            _speedBox = new ComboBox
            {
                Width = 64,
                Height = 26,
                FontSize = 11,
                Margin = new Thickness(4, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Playback speed (0.5x – 2x)",
                Background = new SolidColorBrush(Color.FromRgb(26, 36, 52)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255))
            };
            foreach (var sp in SpeedOptions)
                _speedBox.Items.Add(FormatSpeedLabel(sp));
            _speedBox.SelectedIndex = 2; // 1x
            _speedBox.SelectionChanged += (_, _) =>
            {
                if (_speedBox.SelectedIndex < 0 || _speedBox.SelectedIndex >= SpeedOptions.Length) return;
                _playbackSpeed = SpeedOptions[_speedBox.SelectedIndex];
                ApplyLocalPlaybackSpeed();
            };

            var fsIndex = rightPanel.Children.IndexOf(FullScreenButton);
            if (fsIndex < 0) fsIndex = rightPanel.Children.Count;
            rightPanel.Children.Insert(fsIndex, _ccButton);
            rightPanel.Children.Insert(fsIndex + 1, _speedBox);
        }
    }

    private static string FormatSpeedLabel(double speed) =>
        speed.ToString("0.##", CultureInfo.InvariantCulture) + "x";

    private void ApplyLocalPlaybackSpeed()
    {
        try { VideoPlayer.SpeedRatio = _playbackSpeed; }
        catch { /* ignore if media backend does not support changing speed yet */ }
    }

    private void HandleCcClick()
    {
        if (_subtitles.Count == 0)
        {
            PickSubtitleFile();
            return;
        }

        _subtitlesVisible = !_subtitlesVisible;
        UpdateSubtitleDisplay(VideoPlayer.Source != null && VideoPlayer.NaturalDuration.HasTimeSpan
            ? VideoPlayer.Position.TotalSeconds
            : 0);
        UpdateCcIndicator();
    }

    private void PickSubtitleFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select subtitle file (.srt)",
            Filter = "SubRip subtitles (*.srt)|*.srt|All files|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog() != true) return;
        LoadSubtitlesFromFile(dialog.FileName);
    }

    private void TryAutoLoadSubtitles(string mediaPath)
    {
        ClearSubtitles();
        try
        {
            var srtPath = Path.ChangeExtension(mediaPath, ".srt");
            if (File.Exists(srtPath)) LoadSubtitlesFromFile(srtPath);
        }
        catch
        {
            // Ignore path errors for unusual URIs
        }
    }

    private void LoadSubtitlesFromFile(string srtPath)
    {
        try
        {
            var raw = File.ReadAllText(srtPath);
            _subtitles = ParseSrt(raw);
            _subtitlesVisible = _subtitles.Count > 0;
            UpdateCcIndicator();
            if (VideoPlayer.Source != null && VideoPlayer.NaturalDuration.HasTimeSpan)
                UpdateSubtitleDisplay(VideoPlayer.Position.TotalSeconds);
        }
        catch
        {
            ClearSubtitles();
        }
    }

    private void ClearSubtitles()
    {
        _subtitles.Clear();
        if (_subtitleBanner != null) _subtitleBanner.Visibility = Visibility.Collapsed;
        if (_subtitleText != null) _subtitleText.Text = "";
        UpdateCcIndicator();
    }

    private void UpdateCcIndicator()
    {
        if (_ccButton == null) return;
        var active = _subtitles.Count > 0 && _subtitlesVisible;
        _ccButton.Opacity = active ? 1.0 : 0.6;
        _ccButton.ToolTip = _subtitles.Count == 0
            ? "Load subtitles (.srt)"
            : active ? "Hide subtitles (right-click to load another .srt)" : "Show subtitles (right-click to load another .srt)";
    }

    private void UpdateSubtitleDisplay(double positionSeconds)
    {
        if (_subtitleBanner == null || _subtitleText == null) return;

        if (!_subtitlesVisible || _subtitles.Count == 0 || VideoPlayer.Source == null)
        {
            _subtitleBanner.Visibility = Visibility.Collapsed;
            return;
        }

        string? activeText = null;
        for (var i = 0; i < _subtitles.Count; i++)
        {
            var cue = _subtitles[i];
            if (positionSeconds >= cue.StartSeconds && positionSeconds <= cue.EndSeconds)
            {
                activeText = cue.Text;
                break;
            }
            if (cue.StartSeconds > positionSeconds) break;
        }

        if (string.IsNullOrEmpty(activeText))
        {
            _subtitleBanner.Visibility = Visibility.Collapsed;
            return;
        }

        _subtitleText.Text = activeText;
        _subtitleText.FontSize = IsFloatingMode ? 12 : 18;
        _subtitleBanner.Margin = new Thickness(24, 0, 24, IsFloatingMode ? 16 : 72);
        _subtitleBanner.Visibility = Visibility.Visible;
    }

    private static List<SubtitleCue> ParseSrt(string content)
    {
        var list = new List<SubtitleCue>();
        var normalized = content.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        var blocks = normalized.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

        foreach (var block in blocks)
        {
            var lines = block.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2) continue;

            var timeLineIdx = lines[0].Contains("-->") ? 0 : (lines.Length >= 3 && lines[1].Contains("-->") ? 1 : -1);
            if (timeLineIdx < 0) continue;

            var parts = lines[timeLineIdx].Split("-->", 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) continue;

            if (!TryParseSrtTime(parts[0], out var start) || !TryParseSrtTime(parts[1], out var end))
                continue;
            if (end <= start) continue;

            var text = string.Join("\n", lines, timeLineIdx + 1, lines.Length - timeLineIdx - 1).Trim();
            text = SrtTagRegex.Replace(text, "").Trim();
            if (text.Length > 0)
                list.Add(new SubtitleCue(start, end, text));
        }

        list.Sort((a, b) => a.StartSeconds.CompareTo(b.StartSeconds));
        return list;
    }

    private static bool TryParseSrtTime(string token, out double seconds)
    {
        seconds = 0;
        var clean = token.Trim().Split(' ')[0].Replace(',', '.');
        if (TimeSpan.TryParseExact(clean, [@"hh\:mm\:ss\.fff", @"h\:mm\:ss\.fff", @"hh\:mm\:ss\.ff", @"hh\:mm\:ss"],
                CultureInfo.InvariantCulture, out var ts))
        {
            seconds = ts.TotalSeconds;
            return true;
        }
        return false;
    }
}
