# PIX Float

<p align="center">
  <img src="pix-float-logo.png" alt="PIX Float logo" width="420" />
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
  <a href="#shortcuts-work-from-any-app">Shortcuts</a> ·
  <a href="#getting-started">Getting Started</a> ·
  <a href="#technology">Technology</a> ·
  <a href="#contributing">Contributing</a>
</p>

<p align="center">
  <img src="demo.gif" alt="PIX Float demo" width="720" />
</p>

<p align="center">
  <a href="https://github.com/Gowtham1745/PIX-Float/releases"><strong>Download PIX Float for Windows</strong></a>
</p>

---

## Overview
<img width="1080" height="1350" alt="PIX-Float-1 (1)" src="https://github.com/user-attachments/assets/83b7f21e-86ea-4b87-8ada-2749878b589b" />
<img width="1080" height="1350" alt="PIX-Float-3 (1)" src="https://github.com/user-attachments/assets/519b955a-6cd1-40ce-8ba5-9236e95ba17c" /><img width="1080" height="1350" alt="PIX-Float-4 (1)" src="https://github.com/user-attachments/assets/9c9ececa-8f98-4d4a-a780-dd2fb1cad6ab" />
<img width="1080" height="1350" alt="PIX-Float-5 (1)" src="https://github.com/user-attachments/assets/fc215958-662b-4aca-985e-4d2d55846011" />
<img width="1080" height="1350" alt="PIX-Float-6 (1)" src="https://github.com/user-attachments/assets/cbd9c28e-2096-4492-9f8d-2dbf5d7c995f" />
<img width="1080" height="1350" alt="PIX-Float-7 (1)" src="https://github.com/user-attachments/assets/193318a3-2f8c-46a3-a34e-a1ad03979fcb" />
<img width="1080" height="1350" alt="PIX-Float-2 (1)" src="https://github.com/user-attachments/assets/90122691-34f8-4d94-b846-6acfbc72a05c" />
## See what it can do

- Click through the mini player and keep working
- Fade the video and see your work behind it
- Controls stay hidden until you press one small button
- The mini player stays out of Alt+Tab
- Ctrl+Alt+H hides it instantly

*Animated illustrations of the Windows version.*

https://github.com/user-attachments/assets/80e733d1-5ebb-4968-94ac-b6fb2da5a72f

**PIX Float** is a Windows desktop media player designed to make local media convenient to watch while working, browsing, studying, or creating.

The goal is simple: open a media file, keep it accessible in a compact floating player, and stay focused on the work happening behind it.

PIX Float is being developed with **C#, .NET 10 and WPF**, with a clean dark interface and a distinctive blue-and-cyan visual identity.

> **One media space. Your desktop. Your control.**

## Features

- **Local video and audio:** MP4, MKV, AVI, MOV, WMV, MP3, WAV and more (depends on Windows media support). Drag and drop works.
- **Floating mini player:** always on top, aspect ratio lock, snaps to screen edges and corners.
- **YouTube inside the app:** search and recommendations need your own free YouTube Data API v3 key.
- **Queue:** add, remove and reorder local files, with auto-play of the next one.
- **Subtitles and speed:** `.srt` subtitles and 0.5x to 2x playback.
- **Fade:** dim the video when you want it less visible.
- **Resume:** continue where you stopped.
- **Tray icon:** open, play/pause or exit.

## Shortcuts (work from any app)

| Keys | Action |
|---|---|
| Ctrl+Alt+H | Quick hide: pause, mute and hide. Press again to bring it back |
| Ctrl+Alt+Space | Play / pause |
| Ctrl+Alt+Left / Right | Back / forward 10 seconds |
| Ctrl+Alt+Up / Down | Fade up / down |
| Ctrl+Alt+N / P | Next / previous |
| Ctrl+Alt+T | Click-through mode (local video only) |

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

Download **PIX Float Setup** from [Releases](https://github.com/Gowtham1745/PIX-Float/releases). You do not need to install .NET separately.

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
| Media components | WPF MediaElement, Microsoft WebView2 |
| Target platform | Windows 10 / 11 |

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

PIX Float is released under the [MIT License](LICENSE).

---

<p align="center">
  <strong>PIX Float</strong><br/>
  Your Work. Your Visuals. Your Control.
</p>
