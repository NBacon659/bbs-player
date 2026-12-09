using System;
using BbsPlayer.Core.Services;
using BbsPlayer.Core.ViewModels;
using BbsPlayer.Shell;
using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace BbsPlayer.Skins
{
    /// <summary>Everything a skin is given to work with. Skins never see the playback engine.</summary>
    public sealed record SkinContext(PlayerViewModel ViewModel, IShell Shell, ISettingsStore Settings);

    /// <summary>
    /// A window a skin asks for instead of the ordinary resizable one: borderless, a fixed size, and
    /// optionally round. All measurements are in device-independent pixels.
    /// </summary>
    /// <param name="Elliptical">Clip the window to the ellipse that fills it.</param>
    /// <param name="VideoArea">Where the video sits inside the window.</param>
    public sealed record SkinWindowLayout(double Width, double Height, bool Elliptical, Rect VideoArea);

    /// <summary>
    /// A skin is the layer of controls drawn over the video, plus optionally the shape of the window
    /// and artwork behind the video. The shell hosts exactly one at a time and can swap it for another.
    /// To add a skin, implement this and list it in <see cref="SkinCatalog"/>.
    /// </summary>
    public interface ISkin
    {
        /// <summary>The element the shell places over the video (and over the whole window for a shaped skin).</summary>
        FrameworkElement View { get; }

        /// <summary>Artwork the shell places behind the video, or null. Only shown for a shaped skin.</summary>
        FrameworkElement? Backdrop { get; }

        /// <summary>The window this skin wants, or null for the ordinary window with the video filling it.</summary>
        SkinWindowLayout? WindowLayout { get; }

        /// <summary>Raised when <see cref="WindowLayout"/> changes, for example after a size option.</summary>
        event EventHandler? WindowLayoutChanged;

        /// <summary>True while one of the skin's menus is open, so the shell leaves the keyboard alone.</summary>
        bool IsMenuOpen { get; }

        /// <summary>The user moved the mouse or pressed a key: bring hidden controls back.</summary>
        void NotifyActivity();

        /// <summary>Puts keyboard focus somewhere inside the skin so shortcuts keep working.</summary>
        void FocusDefault();

        /// <summary>Called when the skin is being replaced: stop timers and drop event subscriptions.</summary>
        void Detach();
    }
}
