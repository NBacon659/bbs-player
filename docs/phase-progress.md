# Phase progress: BBS Player
Schedule: BUILD_SCHEDULE.md

| Phase | Status | Date | Notes |
|---|---|---|---|
| BP-1 | in progress | 2026-12-01 | Code written; Core tests pass (66); app code type-checked on Linux. Waiting on Nick's Windows build and manual checklist. |
| BP-2 | not started | | |
| BP-3 | not started | | |
| BP-4 | not started | | |
| BP-5 | not started | | |
| BP-6 | not started | | |
| BP-7 | not started | | |
| BP-8 | not started | | |
| BP-9 | not started | | |
| BP-10 | not started | | |

## Decisions
- 2026-12-01 pre-schedule: stack is C# WinUI 3 + LibVLCSharp; license GPL-3.0-or-later; name and logo excluded via TRADEMARKS.md.
- 2026-12-01 pre-schedule: DVD playback stays in for now; distribution question deferred to BP-10.
- 2026-12-01 BP-1: three-project solution (app, Core, tests), chosen by Nick.
- 2026-12-01 BP-1: hand-rolled ObservableObject/RelayCommand instead of a toolkit dependency (40 lines, no source generators).
- 2026-12-01 BP-1: built-in skins are compiled UserControls using x:Bind, so binding mistakes are build errors; loadable skin packages come in BP-8.
- 2026-12-01 BP-1: messages (errors, notices) are shown by the shell, not the skin. Revisit in BP-8 if a skin needs to own them.
- 2026-12-01 BP-1: version bumped to 0.3.0.

- 2026-12-08 out of schedule (Nick's request): skin chooser and a first shaped "Logo" skin built ahead of BP-8/BP-9, on branch claude/logo-shaped-player-skin-37d438. Skins are listed in SkinCatalog; a skin may ask the shell for a borderless, fixed-size, round window (SkinWindowLayout) and supply a backdrop behind the video. BP-1 code was built and run on Windows for the first time on that branch.

## Carried forward
- Logo SVG is at src/BbsPlayer/Assets/logo.svg for the shaped skin (BP-9). The icon and installer bitmaps were made from the PNG; regenerate from the SVG in BP-10 for sharper small sizes.
- How Claude verifies without Windows: Core is built and tested with a .NET 8 SDK in the Linux sandbox; the app's C# is type-checked there too (EnableWindowsTargeting, `msbuild -t:Compile`, with hand-written stubs for XAML-generated members). XAML itself (x:Bind paths, resource keys) is only checked by Nick's Windows build.
- Old single-project leftovers at the repo root (AppSettings.cs, bin, obj) are removed by Nick in the BP-1 runbook; Claude's shell cannot delete files.
