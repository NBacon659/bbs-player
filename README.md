# BBS Player

A Windows media and DVD player by BaconBitsStudio. C# + WinUI 3 for the interface, LibVLC (via LibVLCSharp) for playback.

## Run from source

Requires the .NET SDK 8 or newer (`dotnet --list-sdks`).

```powershell
dotnet run
```

Open something directly:

```powershell
dotnet run -- "C:\Videos\movie.mkv"
dotnet run -- --disc E:\
```

## Build the installer

Requires Inno Setup 6 (`winget install JRSoftware.InnoSetup`).

```powershell
.\build-installer.ps1
```

The installer lands in `installer\output`. It registers BBS Player for common video and audio file types and as a DVD AutoPlay option. Windows does not let an installer make itself the default app; after installing, pick BBS Player in **Settings > Apps > Default apps** (or use **More > Set as default player** in the app).

When you bump the version, change it in both `BbsPlayer.csproj` and `installer\BbsPlayer.iss`.

## Features

- DVD playback with menus, titles, chapters, audio tracks and subtitles
- Plays most video and audio files; drag and drop to open
- Resumes files where you left off; recent files list
- Playback speed, aspect ratio, external subtitle files, snapshots, always on top
- Floating auto-hiding controls, fullscreen

## Controls

| Key | Action |
|---|---|
| Space | Play / pause |
| F or F11, double-click | Fullscreen (Esc exits) |
| M | Mute |
| Mouse wheel | Volume |
| Home | Restart from the beginning |
| Ctrl+O | Open file |
| Ctrl+S | Snapshot (saved to Pictures\BBS Player) |
| Arrows, Enter | DVD menu navigation while a disc is playing |
| Left / Right | Seek 10 s (Ctrl+Left / Ctrl+Right on a disc) |
| Up / Down | Volume (Ctrl+Up / Ctrl+Down on a disc) |

## Roadmap

- Mouse clicks on DVD menus
- Playlist / play queue and folder auto-advance
- Single instance (opening a second file reuses the open window)
- Media keys and Windows media overlay integration
- Audio and subtitle delay, equalizer, video adjustments
- Seek-bar thumbnails and chapter marks
- Resume for discs
- Hide the mouse cursor in fullscreen
- Network streams
- Settings page

## License

Copyright (C) 2026 BaconBitsStudio LLC.

BBS Player is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It is distributed without any warranty. See `LICENSE` and `THIRD-PARTY-NOTICES.md`.

The GPL covers the code only. The BBS Player and BaconBitsStudio names and the logo are not licensed under it: if you repackage or fork this project you must remove the logo and rename it. See `TRADEMARKS.md`.
