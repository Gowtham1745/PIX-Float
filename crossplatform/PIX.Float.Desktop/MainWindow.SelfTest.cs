using LibVLCSharp.Shared;

namespace PIX.Float.Desktop;

// Command-line files, and the automated test used by GitHub Actions
public partial class MainWindow
{
    private void OpenFromCommandLine()
    {
        var files = Environment.GetCommandLineArgs().Skip(1).Where(File.Exists).Select(Path.GetFullPath).ToList();
        var report = Environment.GetEnvironmentVariable("PIXFLOAT_TEST");
        if (report != null) _ = SelfTest(report, files);
        else OpenFiles(files);
    }

    private async Task SelfTest(string report, List<string> files)
    {
        void Log(string line) => File.AppendAllText(report, line + "\n");
        void Check(string name, bool ok) => Log($"{(ok ? "PASS" : "FAIL")} {name}");
        Task Wait(double seconds) => Task.Delay(TimeSpan.FromSeconds(seconds));

        try
        {
            if (_player == null) { Log("FAIL engine: " + StatusText.Text); }
            else
            {
                foreach (var file in files) ResumeStore.Clear(ResumeStore.LocalKey(file));
                OpenFiles(files);
                await Wait(5);
                Check("video plays", _player.IsPlaying && _player.Time > 1000);
                // The Intel Mac on GitHub is a slow virtual machine that draws only a few frames a second,
                // so wait for the picture instead of expecting it after a fixed time
                for (var i = 0; i < 30 && _surface is not { Frames: > 20, HasColour: true }; i++) await Wait(1);
                Check("picture drawn", _surface is { Frames: > 20, HasColour: true });
                Log($"INFO frames {_surface?.Frames}, colour {_surface?.HasColour}");
                Check("duration", _player.Length is > 55000 and < 65000);
                Seek(30);
                await Wait(2);
                Check("seek", _player.Time is > 29000 and < 36000);
                TogglePlayPause();
                await Wait(1);
                var paused = _player.Time;
                await Wait(2);
                Check("pause", _player.State == VLCState.Paused && Math.Abs(_player.Time - paused) < 500);
                TogglePlayPause();
                await Wait(2);
                Check("resume playing", _player.IsPlaying);
                Check("subtitle shown", SubtitleBorder.IsVisible);
                PlayNext();
                await Wait(4);
                Check("queue next", _path == files[^1] && _player.IsPlaying);
                Move(-1);
                await Wait(4);
                Check("resume position", _player.Time > 25000);
                Check("controls hidden while playing", !ControlBar.IsVisible && ControlsToggle.IsVisible);
                SetControls(true);
                await Wait(1);
                Check("controls on", ControlBar.IsVisible && _player.IsPlaying);
                SetControls(false);
                await Wait(1);
                Check("controls off", !ControlBar.IsVisible && _player.IsPlaying);
                var normal = ClientSize;
                ToggleMini();
                await Wait(2);
                Check("mini player", _mini && !ControlBar.IsVisible && _player.IsPlaying);
                SetControls(true);
                FadeSlider.Value = 50;
                await Wait(1);
                Check("mini controls and see-through fade", MiniBar.IsVisible && VideoImage.Opacity < 0.6);
                SetControls(false);
                SetClickThrough(true);
                await Wait(1);
                Check("click-through on", _clickThrough);
                SetClickThrough(false);
                Check("click-through off", !_clickThrough);
                ToggleMini();
                await Wait(2);
                Check("leave mini player", !_mini && !ControlBar.IsVisible);
                Check("window size restored", Math.Abs(ClientSize.Width - normal.Width) < 5 && Math.Abs(ClientSize.Height - normal.Height) < 5);
                FadeSlider.Value = 40;   // clearly visible in the screenshot
                await Wait(1);
            }
        }
        catch (Exception ex) { Log("FAIL exception: " + ex); }

        Log("DONE");
        await Wait(8);   // time for the screenshot
        Close();
    }
}
