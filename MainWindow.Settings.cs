using System;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace PIX.Float;

// Persists window bounds, fade, volume and always-on-top to %LocalAppData%\PIXFloat\settings.json.
public partial class MainWindow
{
    private sealed class AppSettings
    {
        public double? Left { get; set; }
        public double? Top { get; set; }
        public double? Width { get; set; }
        public double? Height { get; set; }
        public int? FadePercent { get; set; }
        public double? Volume { get; set; }
        public bool? AlwaysOnTop { get; set; }
    }

    private static string AppDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");

    private static string SettingsFilePath => Path.Combine(AppDataFolder, "settings.json");

    private void LoadAppSettings()
    {
        AppSettings? s;
        try
        {
            if (!File.Exists(SettingsFilePath)) return;
            s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFilePath));
        }
        catch
        {
            return;
        }
        if (s == null) return;

        if (s.Width is double w && double.IsFinite(w) && w >= MinWidth && w <= SystemParameters.VirtualScreenWidth)
        {
            Width = w;
            _desktopWidth = w;
        }
        if (s.Height is double h && double.IsFinite(h) && h >= MinHeight && h <= SystemParameters.VirtualScreenHeight)
        {
            Height = h;
            _desktopHeight = h;
        }

        if (s.Left is double left && s.Top is double top && double.IsFinite(left) && double.IsFinite(top)
            && IsPositionOnScreen(left, top, Width, Height))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }

        if (s.FadePercent is int fade)
        {
            _fadePercent = Math.Clamp(fade, 10, 100);
            _isProgrammaticFadeChange = true;
            FadeSlider.Value = _fadePercent;
            _isProgrammaticFadeChange = false;
            ApplyFade();
        }

        if (s.Volume is double vol && double.IsFinite(vol))
        {
            var clamped = Math.Clamp(vol, 0, 100);
            _volumeBeforeMute = clamped;
            _isProgrammaticVolumeChange = true;
            VolumeSlider.Value = clamped;
            _isProgrammaticVolumeChange = false;
            VideoPlayer.Volume = clamped / 100.0;
        }

        if (s.AlwaysOnTop is bool topMost)
        {
            IsAlwaysOnTop = topMost;
        }
    }

    private void SaveAppSettings()
    {
        try
        {
            double left, top, width, height;
            var alwaysOnTop = IsAlwaysOnTop;
            if (_youTube != null && _youTube.TryGetPreMiniState(out var preMiniBounds, out var preMiniTopmost))
            {
                left = preMiniBounds.Left;
                top = preMiniBounds.Top;
                width = preMiniBounds.Width;
                height = preMiniBounds.Height;
                alwaysOnTop = preMiniTopmost;
            }
            else if (IsFloatingMode || _isFullScreen || WindowState != WindowState.Normal)
            {
                var bounds = RestoreBounds;
                left = bounds.IsEmpty ? Left : bounds.Left;
                top = bounds.IsEmpty ? Top : bounds.Top;
                width = IsFloatingMode ? _desktopWidth : (bounds.IsEmpty ? Width : bounds.Width);
                height = IsFloatingMode ? _desktopHeight : (bounds.IsEmpty ? Height : bounds.Height);
            }
            else
            {
                left = Left;
                top = Top;
                width = ActualWidth > 0 ? ActualWidth : Width;
                height = ActualHeight > 0 ? ActualHeight : Height;
            }

            if (!double.IsFinite(left) || !double.IsFinite(top)) return;

            var settings = new AppSettings
            {
                Left = left,
                Top = top,
                Width = Math.Max(MinWidth, width),
                Height = Math.Max(MinHeight, height),
                FadePercent = Math.Clamp(_fadePercent, 10, 100),
                Volume = Math.Clamp(_isMuted ? _volumeBeforeMute : VolumeSlider.Value, 0, 100),
                AlwaysOnTop = alwaysOnTop
            };

            Directory.CreateDirectory(AppDataFolder);
            File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Do not block exit if settings cannot be written
        }
    }

    private static bool IsPositionOnScreen(double left, double top, double width, double height)
    {
        var vl = SystemParameters.VirtualScreenLeft;
        var vt = SystemParameters.VirtualScreenTop;
        var vr = vl + SystemParameters.VirtualScreenWidth;
        var vb = vt + SystemParameters.VirtualScreenHeight;

        // Require at least a grab-able corner inside the virtual desktop
        var visibleX = Math.Min(left + width, vr) - Math.Max(left, vl);
        var visibleY = Math.Min(top + height, vb) - Math.Max(top, vt);
        return visibleX >= 80 && visibleY >= 40 && top >= vt - 10 && top < vb - 40;
    }
}
