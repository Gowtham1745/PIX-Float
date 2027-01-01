# PIX Float: Antigravity master handover (30-12-2026)

Copy everything below this line into Antigravity, with the project folder open.

---

You are continuing development of an existing, working app. Do not start over.

## Project
- PIX Float: a Windows desktop media player. Main purpose: watch local or YouTube video in a floating, dimmable window while working.
- Developer: Gowtham. Explain in simple English.
- Local folder: C:\Gowtham_Prince\NVIDIA NEMOTRON\Pix Float
- Repo: https://github.com/Gowtham1745/PIX-Float (branch main)
- App publish folder: C:\Gowtham_Prince\PIX Float App
- Stack: C# .NET 10, WPF, XAML, MediaElement, Microsoft.Web.WebView2 (WebView2CompositionControl). Target net10.0-windows10.0.19041.0. Builds run in Windows PowerShell 5.1.
- Latest commit seen on GitHub: 409648e "Before quick hide"

## Files
- MainWindow.xaml / .xaml.cs: local player, fade, floating mini player, full screen, splash, loading, title bar, animated start screen
- MainWindow.YouTube.cs: hosts YouTube in the main window
- YouTubeView.xaml / .xaml.cs: WebView2 player, auto-hide, fade, mini mode, autoplay
- YouTubeView.Browse.cs: search, For You, trending, history, API key, previous/next
- YouTubeLink.cs: link parsing
- Styles.xaml, WindowGlass.cs, installer/PIX-Float.iss, .github/workflows/windows-installer.yml

## Completed (in the code on GitHub)
- Local video and audio player, stealth fade (black FadeOverlay), transparent window, custom title bar, splash, loading overlay, floating mini player
- YouTube inside the main window: fade on video and title bar, auto-hide after 3 s, 480x270 mini mode, full screen
- YouTube browse screen: search, For You, History, click to play, back to browse
- YouTube previous, next, autoplay
- New logo and multi-size icon; splash covers the whole window
- Animated gradient glow on the start screen

## Fixed
- Old circle icon replaced; logo empty margins cropped
- Splash covered only the title bar row
- YouTube mini mode: top of video acted as a title bar; hidden welcome buttons took clicks

## Verification status
- Debug and Release builds were shown passing for the logo and browse work. No build log was reviewed after previous/next/autoplay or the start screen glow.
- Gowtham reports the app looks and works fine. YouTube search was set up with his key.
- Not specifically confirmed: YouTube mini mode, full screen, Esc.

## Known issues and limits
- YouTube full screen may leave the taskbar visible or a thin border (from code review, not reproduced)
- Esc may not work after clicking inside the video
- YouTube search is limited by Google to 100 calls a day; results are cached per session
- API key: %LocalAppData%\PIXFloat\apikey.txt (plain text). History: history.json in the same folder. Never print or commit the key.
- Logo text reads "Pix"; Gowtham wanted "PIX". Ask before editing the image.
- README still calls YouTube "planned"
- Version differs: footer says v0.3.0, csproj and installer say 0.2.0
- Installer workflow exists; no tested release is known
- No LICENSE file
- The "Release" folder in the project root is a manual copy; real builds are in bin\Release
- A git stash "streaming-services" (dropped Netflix/Prime launcher) may exist locally. Do not restore it.

## Rules
- Inspect the actual files, git status and git log before changing anything
- Do not rewrite working code, remove features or change the architecture
- ButtonBaseTemplate TargetType stays "ButtonBase"
- Do not change local playback, fade, transparency, loading or floating logic unless the task requires it, and say so first
- No new NuGet packages; do not change the target framework
- WebView2CompositionControl.Opacity is read-only; set it on the container
- Close PIX Float before building. After copying files from a zip, set LastWriteTime to now and delete obj and bin
- Debug and Release must build with 0 warnings and 0 errors
- Commit before changes; list every file changed; say clearly what you could not test

## Roadmap (one at a time: build, test, commit)
1. Quick hide hotkey  <- NEXT
2. Global playback and fade keys
3. Click-through mode (local video)
4. Remember window size, position, fade, volume, always-on-top
5. Resume position (local and YouTube)
6. Corner snapping
7. System tray icon
8. Video queue
9. Subtitles (.srt) and speed 0.5x to 2x
10. One-click installer release

## Immediate task: quick hide (not started, no code exists)
- Ctrl+Alt+H works from any app: pause, mute, hide PIX Float including its taskbar button
- Press again: window returns to the same place, still paused; restore the earlier mute state
- Works for local and YouTube video, and in normal, mini and full screen
- If the hotkey is already taken by another app, show a readable message, no crash
- Unregister the hotkey on close
- Prefer a new partial class file (MainWindow.QuickHide.cs) using Win32 RegisterHotKey

First give a short plan. After my OK, implement it, build Debug and Release, and give test steps:
hide and show while playing local video and YouTube; repeat 5 times; try mini and full screen; close the app and confirm the hotkey is released.
