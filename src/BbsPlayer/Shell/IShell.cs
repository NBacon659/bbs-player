using System;

namespace BbsPlayer.Shell
{
    /// <summary>
    /// What a skin may ask of the window it lives in. Skins use this for anything that is about the
    /// window rather than about playback.
    /// </summary>
    public interface IShell
    {
        bool IsFullscreen { get; }

        bool IsAlwaysOnTop { get; set; }

        event EventHandler? FullscreenChanged;

        void ToggleFullscreen();

        void ShowAbout();

        /// <summary>Id of the skin the user has chosen (see the skin catalog).</summary>
        string SkinId { get; }

        /// <summary>Switches to another skin and remembers the choice.</summary>
        void SelectSkin(string skinId);

        // For skins that replace the window's own title bar.
        void MinimizeWindow();

        void CloseWindow();

        /// <summary>Moves the window by this many screen pixels.</summary>
        void MoveWindowBy(int deltaX, int deltaY);

        /// <summary>Opens the Windows "Default apps" settings page. Windows only lets the user choose defaults.</summary>
        void OpenDefaultAppsSettings();
    }
}
