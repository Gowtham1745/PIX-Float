# PIX Float

**Your Work. Your Visuals. Your Control.**

PIX Float is a lightweight, professional Windows desktop floating video player. Watch local videos in a customizable, always-on-top window while working across other applications.

<p align="center">
  <img src="pix-float-logo.png" alt="PIX Float Logo" width="128"/>
</p>

---

## Features

### Playback
- **Select local video** — Open MP4, MKV, AVI, MOV, WMV, M4V and other common formats
- **Select local audio** — Open MP3, WAV, WMA, M4A, AAC, FLAC, OGG and other common formats
- **Play / Pause / Stop** — Full media playback control with overlaid controls
- **Timeline / Seek bar** — Scrub through media with precise position control
- **Current time & total duration** — Displayed alongside the timeline
- **Volume control** — Slider with mute/unmute toggle
- **Full-screen mode** — Expand to full screen (Esc to exit)
- **Auto-hide controls** — Playback controls fade out after 3 seconds of inactivity
- **Click-to-play** — Click the video surface to toggle play/pause
- **Auto-empty on stop** — Returns to a clean empty state when Stop is clicked

### First-Launch Experience
- **Welcome empty state** — Clean onboarding screen when no media is loaded
- **Media entry options** — Open Video or Open Audio

### Floating Window Mode
- **Always on top** — Keep PIX Float above all other windows
- **Compact floating player** — Switch to a smaller, lightweight player view
- **Resizable and movable** — Drag edges to resize, title bar to reposition
- **Multi-mode** — Toggle between Desktop Mode (full UI) and Floating Mode (compact)

### Interface
- **Official PIX Float branding** — Logo and consistent visual identity throughout
- **Liquid-glass dark theme** — Premium layered surfaces with subtle borders and rounded corners
- **Professional controls** — Styled buttons with hover and pressed states
- **Overlaid playback controls** — Controls displayed directly on the video surface
- **Empty, loading, and error states** — Clear user feedback in every situation

### Coming Soon
- Transparency controls (adjustable window opacity)
- Custom window chrome (custom title bar)
- Global keyboard shortcuts (Space, M, arrows, etc.)
- Drag and drop media
- Quick hide (global keyboard shortcut)
- Multi-monitor support
- Multiple user profiles

---

## Screenshots

| Desktop Mode | Floating Mode |
|-------------|--------------|
| Full-featured player with settings panel | Compact, always-on-top player |

*(Screenshots will be added to `docs/screenshots/` in a future release)*

---

## Technology Stack

- **C# 13 / .NET 10**
- **WPF (Windows Presentation Foundation)**
- **Windows 11** (compatible with Windows 10)
- **MediaElement** — Native Windows media playback

---

## Windows Executable Release

PIX Float is published as a standalone, directly-launchable Windows executable. No installer is required.

### Download Location

```
Release/PIX Float.exe
```

### System Requirements

- Windows 10 or Windows 11 (x64)
- .NET 10 Runtime (installed by the publisher if using framework-dependent deployment)

### How to Run

1. Navigate to the `Release/` folder.
2. Double-click `PIX Float.exe`.
3. Or use the **PIX Float** desktop shortcut (created during publishing).

### Publishing from Source

```powershell
# Build and publish a Release x64 executable (framework-dependent)
dotnet publish PIX.Float.csproj -c Release -r win-x64 --self-contained false -o Release
```

This produces `PIX Float.exe` with the official application icon embedded, ready to distribute.

---

## Project Structure

```
PIX Float/
├── pix-float-logo.png        # Official logo (360x360)
├── pix-float-logo.ico        # Windows application icon
├── Styles.xaml               # Design system (colors, typography, button styles)
├── App.xaml                  # WPF application definition
├── App.xaml.cs               # Application code-behind
├── AssemblyInfo.cs           # Assembly metadata
├── MainWindow.xaml           # Main window UI (liquid-glass redesign)
├── MainWindow.xaml.cs        # Main window logic (playback, modes, states)
├── PIX.Float.csproj          # Project file (targets .NET 10, WPF)
├── README.md                 # This file
├── Release/                  # Published executable output
│   └── PIX Float.exe
└── .gitignore                # Git ignore rules
```

---

## License

MIT License (planned).

The LICENSE file will be added to this repository before the first public release. Until then, all rights are reserved by the PIX Float project.

---

PIX Float | Open Source Project
