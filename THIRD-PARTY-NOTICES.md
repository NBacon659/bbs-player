# Third-party notices

BBS Player is Copyright (C) 2026 BaconBitsStudio LLC and is licensed under the
GNU General Public License, version 3 or (at your option) any later version. See `LICENSE`.

Source code: https://github.com/NBacon659/bbs-player

The BBS Player and BaconBitsStudio names and the BaconBitsStudio logo are not licensed
under the GPL and must not be used in repackaged or modified versions. See `TRADEMARKS.md`.

BBS Player includes or depends on the following third-party software.

| Component | Used for | License |
|---|---|---|
| LibVLC (VideoLAN) | Playback engine | LGPL-2.1-or-later |
| LibVLC plugins, including libdvdnav, libdvdread, libdvdcss, liba52 and libmpeg2 | DVD navigation and decoding | GPL-2.0-or-later (some plugins LGPL) |
| LibVLCSharp (VideoLAN) | .NET bindings for LibVLC | LGPL-2.1-or-later |
| Windows App SDK / WinUI 3 (Microsoft) | User interface | MIT, with Microsoft runtime redistributable terms |
| .NET runtime (Microsoft) | Application runtime | MIT |
| SharpDX | Direct3D interop used by LibVLCSharp | MIT |

Because the bundled LibVLC plugin set includes GPL-licensed plugins, the combined
application is distributed under the GPL.

Source code for LibVLC and its plugins is available from https://www.videolan.org/ and
https://code.videolan.org/. Source code for LibVLCSharp is available from
https://code.videolan.org/videolan/LibVLCSharp.

VLC, LibVLC and the VLC cone are trademarks of VideoLAN. BBS Player is not affiliated with
or endorsed by VideoLAN.
