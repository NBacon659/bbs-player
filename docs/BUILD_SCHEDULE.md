# BBS Player build schedule

Goal: take BBS Player from a working DVD/file player (0.2) to a modular, skinnable player that
matches the everyday behavior of established players, then decide how to publish it.

## Rules

- One phase at a time. Nick builds, tests and commits between phases.
- Code is modular by default: playback engine, view models, services, shell and skins are separate
  pieces that talk through interfaces. A skin never touches the engine directly.
- Logic that does not need Windows UI lives in `BbsPlayer.Core` and has unit tests.
- Claude cannot build or run the WinUI app (its shell is a Linux sandbox), so every phase ends with a
  manual checklist that Nick runs. Build errors get pasted back and fixed before the phase is done.
- Nick runs all git commands himself. Runbook commands are PowerShell.
- Status colors and theme accents avoid red/green as the only signal (blue/orange axis).
- DVD playback stays in for now. The distribution question is revisited in BP-10.

## BP-1: Foundation (modular architecture)

Split the single code-behind into layers with no change in features.

- Solution layout: `src/BbsPlayer` (WinUI app), `src/BbsPlayer.Core` (plain .NET library),
  `tests/BbsPlayer.Core.Tests` (xUnit).
- Core: `IPlayerEngine` contract, `PlayerViewModel` (state + commands every skin binds to), settings,
  recent/resume library, media-source classification, time formatting.
- App: `VlcPlayerEngine` (the only code that touches LibVLC), window shell (title bar, fullscreen,
  drag and drop, keyboard), `DefaultSkin` (today's floating control bar) as a swappable control.
- Installer and build script updated for the new paths.

Done when: `dotnet test` passes; `dotnet run --project src/BbsPlayer` builds and starts; every 0.2
feature still works (checklist in the phase report); the installer still builds.

## BP-2: Themes

- Theme model (colors, corner radius, bar opacity, light/dark base) loaded from JSON.
- Built-in themes, including one from the logo palette; user themes from a folder in AppData.
- Theme picker in the More menu, applied live and remembered.

Done when: switching themes restyles the whole window without restart; a hand-written JSON theme
dropped in the themes folder shows up in the picker; a broken theme file is skipped with a message.

## BP-3: Standard behaviors I (how the app behaves in Windows)

- Single instance: opening a second file reuses the open window.
- Playlist / play queue, multi-file open and drop, folder auto-advance, next/previous file.
- Media keys and the Windows media overlay (play/pause/next, title shown).
- Mouse cursor hides in fullscreen with the controls.
- Resume for discs (title and time).

Done when: each item above is demonstrated by its checklist step.

## BP-4: Standard behaviors II (playback controls)

- Settings page (replaces scattered menu toggles).
- Audio delay and subtitle delay.
- Equalizer with presets; video adjustments (brightness, contrast, saturation).
- Open network stream (URL).

Done when: each control changes playback audibly/visibly and persists where it should.

## BP-5: Seek bar upgrades

- Chapter marks on the seek bar.
- Time tooltip on hover; thumbnail preview where the engine supports it.

Done when: a DVD title and a chaptered file show marks; hover shows the correct time.

## BP-6: DVD menu mouse support

- Spike first: find a reliable way to send pointer position and clicks to the DVD menu with the
  current video output. If the spike fails, document why and keep keyboard navigation.

Done when: menu buttons can be clicked on the Twilight Zone disc, or the spike report explains the
blocker and the alternative.

## BP-7: Audio spectrum visualizer

- Capture the app's audio, run a frequency analysis, publish band levels through a service.
- Default visualizer shown for audio-only playback; band levels available to any skin.

Done when: bars move in time with music and stay flat when paused or muted at the source.

## BP-8: Layout skins

- Skin package format: a folder with a manifest, a layout file and images.
- Skin loader and picker; skins bind only to `PlayerViewModel`.
- Two built-in layouts (the default bar and a compact mini player); user skins from AppData.

Done when: skins switch live; a copied-and-edited skin folder loads; a broken skin falls back to
the default with a message.

## BP-9: Shaped skins

- Shell support for non-rectangular, borderless windows with drag regions.
- "Bacon" skin built from the logo SVG, with the visualizer inside it.

Done when: the shaped skin shows only the logo outline on the desktop, can be dragged, plays media
and returns cleanly to a normal skin.

## BP-10: Release prep

- Revisit the DVD / libdvdcss distribution decision; build variants if needed.
- Version 1.0, installer polish, README and site download notes.

Done when: the decision is recorded and the published installer matches it.
