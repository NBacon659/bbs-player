# BBS Player

A Windows media player by BaconBitsStudio. C# + WinUI 3 for the interface, LibVLC (via LibVLCSharp) for playback, so it plays DVDs and most video/audio files.

## Run

Requires the .NET SDK 8 or newer (`dotnet --list-sdks`).

```powershell
dotnet run
```

The first build downloads the NuGet packages, including the ~150 MB LibVLC engine.

## Controls

| Key | Action |
|---|---|
| Space | Play / pause |
| F or F11, double-click | Fullscreen (Esc exits) |
| M | Mute |
| Ctrl+O | Open file |
| Arrows, Enter | DVD menu navigation while a disc is playing |
| Left / Right | Seek 10 s (Ctrl+Left / Ctrl+Right on a disc) |
| Up / Down | Volume (Ctrl+Up / Ctrl+Down on a disc) |

## Stack

- `Microsoft.WindowsAppSDK` 1.8 (WinUI 3), unpackaged and self-contained
- `LibVLCSharp.WinUI` 3.10 (core API + `VideoView`)
- `VideoLAN.LibVLC.Windows` 3.0.18 (the VLC engine; pinned to the version the official LibVLCSharp WinUI sample uses)
