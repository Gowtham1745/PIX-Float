using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PIX.Float;

// Global playback, seek, fade and track hotkeys (separate from Ctrl+Alt+H quick hide).
public partial class MainWindow
{
    private const uint GkModAlt = 0x0001;
    private const uint GkModControl = 0x0002;
    private const uint GkModNoRepeat = 0x4000;
    private const int GkWmHotKey = 0x0312;

    private const int HkPlayPause = 0x5101;
    private const int HkSeekBack = 0x5102;
    private const int HkSeekForward = 0x5103;
    private const int HkFadeUp = 0x5104;
    private const int HkFadeDown = 0x5105;
    private const int HkNext = 0x5106;
    private const int HkPrevious = 0x5107;

    private static readonly (int Id, uint Vk, string Label)[] GlobalKeySpecs =
    [
        (HkPlayPause, 0x20, "Ctrl+Alt+Space (Play/Pause)"),
        (HkSeekBack, 0x25, "Ctrl+Alt+Left (Back 10s)"),
        (HkSeekForward, 0x27, "Ctrl+Alt+Right (Forward 10s)"),
        (HkFadeUp, 0x26, "Ctrl+Alt+Up (Fade up)"),
        (HkFadeDown, 0x28, "Ctrl+Alt+Down (Fade down)"),
        (HkNext, 0x4E, "Ctrl+Alt+N (Next)"),
        (HkPrevious, 0x50, "Ctrl+Alt+P (Previous)")
    ];

    private HwndSource? _globalKeysSource;
    private readonly List<int> _registeredGlobalKeys = new();

    private void InitGlobalKeys(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        _globalKeysSource = HwndSource.FromHwnd(hwnd);
        _globalKeysSource?.AddHook(GlobalKeysWndProc);

        var failed = new List<string>();
        foreach (var (id, vk, label) in GlobalKeySpecs)
        {
            if (RegisterHotKey(hwnd, id, GkModControl | GkModAlt | GkModNoRepeat, vk))
                _registeredGlobalKeys.Add(id);
            else
                failed.Add(label);
        }

        if (failed.Count > 0)
        {
            var msg = "Some global shortcuts are already used by another app and were skipped:\n\n• "
                      + string.Join("\n• ", failed)
                      + "\n\nAll other shortcuts continue working.";
            Dispatcher.BeginInvoke(() =>
                MessageBox.Show(this, msg, "PIX Float — Global Shortcuts", MessageBoxButton.OK, MessageBoxImage.Information));
        }
    }

    private void DisposeGlobalKeys(IntPtr hwnd)
    {
        _globalKeysSource?.RemoveHook(GlobalKeysWndProc);
        _globalKeysSource = null;

        foreach (var id in _registeredGlobalKeys)
        {
            if (hwnd != IntPtr.Zero) UnregisterHotKey(hwnd, id);
        }
        _registeredGlobalKeys.Clear();
    }

    private IntPtr GlobalKeysWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != GkWmHotKey) return IntPtr.Zero;

        var id = wParam.ToInt32();
        if (HandleGlobalKey(id)) handled = true;
        return IntPtr.Zero;
    }

    private bool HandleGlobalKey(int id)
    {
        // Ignore playback shortcuts while quick-hidden so audio cannot resume unseen.
        var isKnown = id is HkPlayPause or HkSeekBack or HkSeekForward or HkFadeUp or HkFadeDown or HkNext or HkPrevious;
        if (!isKnown) return false;
        if (_isQuickHidden) return true;

        var ytActive = _youTube != null && _youTube.IsVisible;

        switch (id)
        {
            case HkPlayPause:
                if (ytActive) _ = _youTube!.TogglePlayPauseAsync();
                else if (VideoPlayer.Source != null) PlayPause_Click(this, new RoutedEventArgs());
                return true;
            case HkSeekBack:
                if (ytActive) _ = _youTube!.SeekRelativeAsync(-10);
                else Skip(-10);
                return true;
            case HkSeekForward:
                if (ytActive) _ = _youTube!.SeekRelativeAsync(10);
                else Skip(10);
                return true;
            case HkFadeUp:
                if (ytActive) _youTube!.AdjustFade(5);
                else FadeSlider.Value = Math.Min(FadeSlider.Maximum, FadeSlider.Value + 5);
                return true;
            case HkFadeDown:
                if (ytActive) _youTube!.AdjustFade(-5);
                else FadeSlider.Value = Math.Max(FadeSlider.Minimum, FadeSlider.Value - 5);
                return true;
            case HkNext:
                if (ytActive) _ = _youTube!.NextAsync();
                else OnGlobalNext();
                return true;
            case HkPrevious:
                if (ytActive) _ = _youTube!.PreviousAsync();
                else OnGlobalPrevious();
                return true;
            default:
                return false;
        }
    }

    partial void OnGlobalNext();
    partial void OnGlobalPrevious();
}
