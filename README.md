# PIX Float

<p align="center">
  <img src="pix-float-logo.png" alt="PIX Float logo" width="112" />
</p>

<h3 align="center">Your Work. Your Visuals. Your Control.</h3>

<p align="center">
  A lightweight Windows media player built around one idea: keep your videos close while you get things done.
</p>

<p align="center">
  <a href="https://github.com/Gowtham1745/PIX-Float"><img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-2878FF?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 10 and 11" /></a>
  <img src="https://img.shields.io/badge/Language-C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" alt="C sharp" />
  <img src="https://img.shields.io/badge/Framework-.NET%2010-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-WPF-0078D4?style=for-the-badge&logo=windows&logoColor=white" alt="WPF" />
  <img src="https://img.shields.io/badge/Status-In%20Development-8B5CF6?style=for-the-badge" alt="In development" />
</p>

<p align="center">
  <a href="#overview">Overview</a> ·
  <a href="#features">Features</a> ·
  <a href="#roadmap">Roadmap</a> ·
  <a href="#getting-started">Getting Started</a> ·
  <a href="#technology">Technology</a> ·
  <a href="#contributing">Contributing</a>
</p>

---

## Overview

**PIX Float** is a Windows desktop media player designed to make local media convenient to watch while working, browsing, studying, or creating.

The goal is simple: open a media file, keep it accessible in a compact floating player, and stay focused on the work happening behind it.

PIX Float is being developed with **C#, .NET 10 and WPF**, with a clean dark interface and a distinctive blue-and-cyan visual identity.

> **One media space. Your desktop. Your control.**

## Features

### Local media playback

- Open local video files, including common formats such as MP4, MKV, AVI, MOV and WMV, subject to Windows media support.
- Open local audio files, including common formats such as MP3 and WAV, subject to Windows media support.
- Play local video with audio.
- A dedicated desktop interface with a welcome / empty state.
- Dark, liquid-glass-inspired styling.

### Floating-player experience

- A compact player mode is part of the project direction.
- The intended experience is a movable, resizable, always-on-top video window.
- Aspect-ratio-aware sizing is a key design goal for landscape, portrait and 4:3 videos.

### Playback experience

- The player interface is being developed around familiar controls: play/pause, stop, timeline seeking, volume, mute and fullscreen.
- These controls and floating-mode behaviour are being validated as development continues.

## Screenshots

Screenshots will be added here after the current desktop and floating experiences are captured and verified.

<!-- Suggested future screenshots:
- docs/screenshots/main-window.png
- docs/screenshots/video-playback.png
- docs/screenshots/floating-player.png
-->

## Roadmap

PIX Float is actively evolving. Planned features are clearly separated from the current local-media baseline.

| Status | Feature | Description |
|:--:|---|---|
| In progress | Playback controls | Verify and refine play/pause, stop, seeking, volume, mute and fullscreen |
| Planned | True floating video window | Keep the actual video in a compact, movable, resizable, always-on-top window |
| Planned | Aspect-ratio awareness | Preserve landscape, portrait, 4:3 and custom video proportions |
| Planned | YouTube playback | Open supported YouTube links inside PIX Float using the official embedded player |
| Planned | Playlist and queue | Add, remove, reorder and play the next supported video |
| Planned | Browser handoff | Explore sending a YouTube link from a browser to PIX Float |
| Planned | Drag and drop | Open local media by dropping files into the app |
| Planned | Keyboard shortcuts | Add convenient playback and window controls |
| Planned | Transparency | Adjustable window opacity and a cleaner floating experience |

**YouTube note:** YouTube support is planned, not currently advertised as a working feature. Implementation will follow YouTube's official player/API requirements and will not bypass ads, DRM, sign-in or other playback restrictions.

## Getting Started

### Requirements

- Windows 10 or Windows 11 (64-bit)
- .NET 10 SDK
- Visual Studio 2022 or a compatible editor (optional)
- Git

### Run from source

1. Clone the repository:

   ```powershell
   git clone https://github.com/Gowtham1745/PIX-Float.git
   cd PIX-Float
   ```

2. Build the project:

   ```powershell
   dotnet build PIX.Float.csproj
   ```

3. Run PIX Float:

   ```powershell
   dotnet run --project PIX.Float.csproj
   ```

### Install PIX Float (Windows)

The project is adding a guided Windows installer. The intended download is a single **PIX Float Setup** `.exe` from GitHub Releases. It will publish a self-contained Windows x64 build, so users should not need to install the .NET runtime separately.

The setup wizard is designed to let users choose an installation folder, create a Start Menu shortcut, optionally create a desktop shortcut, and launch PIX Float after installation. Windows controls taskbar pinning; after installation, users can right-click the PIX Float shortcut or running app and choose **Pin to taskbar** where Windows offers that option.

Installer source: `installer/PIX-Float.iss`. The GitHub Actions workflow builds the installer on Windows and attaches it to tagged GitHub Releases. Until a release artifact is published and tested, the installer should be treated as under development.

### Publish a Windows build

To publish a self-contained Windows x64 build locally:

```powershell
dotnet publish PIX.Float.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

To create the setup `.exe`, install Inno Setup 6 and compile `installer/PIX-Float.iss`.

## Technology

| Component | Technology |
|---|---|
| Language | C# |
| Framework | .NET 10 |
| Desktop UI | Windows Presentation Foundation (WPF) |
| UI markup | XAML |
| Current media component | WPF MediaElement |
| Target platform | Windows 10 / 11 |

## Project Structure

```text
PIX-Float/
├── pix-float-logo.png
├── pix-float-logo.ico
├── App.xaml
├── App.xaml.cs
├── AssemblyInfo.cs
├── MainWindow.xaml
├── MainWindow.xaml.cs
├── Styles.xaml
├── PIX.Float.csproj
├── README.md
└── .gitignore
```

## Design Direction

PIX Float uses a focused colour system:

- **Midnight Navy** — primary dark surfaces
- **Electric Blue** — primary actions and highlights
- **Ice Cyan** — subtle accent and active states
- **Cloud White** — readable text and contrast
- **Soft Violet** — occasional secondary accent

The interface aims to feel modern and calm: clear hierarchy, restrained glow, readable controls and no unnecessary visual clutter.

## Contributing

Ideas, bug reports and suggestions are welcome.

- Open an issue to report a problem or suggest a feature.
- Include your Windows version and steps to reproduce bugs.
- For code contributions, explain the change and test it on Windows before submitting a pull request.

Please avoid reporting planned features as existing functionality.

## License

A license has not yet been added to this repository. Until a license file is published, the source code is not granted an open-source reuse license.

---

<p align="center">
  <strong>PIX Float</strong><br/>
  Your Work. Your Visuals. Your Control.
</p>
