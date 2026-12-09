using System;
using BbsPlayer.Core.ViewModels;
using BbsPlayer.Shell;
using BbsPlayer.Skins.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace BbsPlayer.Skins
{
    /// <summary>
    /// The default skin. Everything it shows comes from <see cref="PlayerViewModel"/>; the behavior it
    /// shares with other skins (seek bar, menus, auto-hide) lives in Skins/Common.
    /// </summary>
    public sealed partial class DefaultSkin : UserControl, ISkin
    {
        private readonly IShell _shell;
        private readonly SeekSliderBinder _seekBinder;
        private readonly AutoHideController _autoHide;

        private bool _menuOpen;
        private bool _pointerOverControls;

        public DefaultSkin(SkinContext context)
        {
            ViewModel = context.ViewModel;
            _shell = context.Shell;

            InitializeComponent();

            _seekBinder = SeekSliderBinder.Attach(SeekSlider, ViewModel);
            _autoHide = new AutoHideController(ControlBar, ViewModel,
                keepVisible: () => _pointerOverControls || _menuOpen || ViewModel.IsSeeking);

            _shell.FullscreenChanged += Shell_FullscreenChanged;
            UpdateFullscreenIcon();
        }

        /// <summary>Bound from XAML with x:Bind.</summary>
        public PlayerViewModel ViewModel { get; }

        public FrameworkElement View => this;

        // An ordinary window with the video filling it.
        public FrameworkElement? Backdrop => null;

        public SkinWindowLayout? WindowLayout => null;

        public event EventHandler? WindowLayoutChanged { add { } remove { } }

        public bool IsMenuOpen => _menuOpen;

        public void NotifyActivity() => _autoHide.Show();

        public void FocusDefault() => PlayPauseButton.Focus(FocusState.Programmatic);

        public void Detach()
        {
            _shell.FullscreenChanged -= Shell_FullscreenChanged;
            _seekBinder.Dispose();
            _autoHide.Dispose();
        }

        // x:Bind function bindings
        public string PlayPauseGlyph(bool isPlaying) => Glyphs.PlayPause(isPlaying);

        public string MuteGlyph(bool isMuted) => Glyphs.VolumeOrMute(isMuted);

        private void Shell_FullscreenChanged(object? sender, EventArgs e)
        {
            UpdateFullscreenIcon();
            _autoHide.Show();
        }

        private void UpdateFullscreenIcon() => FullscreenIcon.Glyph = Glyphs.FullscreenToggle(_shell.IsFullscreen);

        private void Fullscreen_Click(object sender, RoutedEventArgs e) => _shell.ToggleFullscreen();

        private void ControlBar_PointerEntered(object sender, PointerRoutedEventArgs e) => _pointerOverControls = true;

        private void ControlBar_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            _pointerOverControls = false;
            _autoHide.Show();
        }

        private void DiscFlyout_Opening(object? sender, object e)
        {
            _menuOpen = true;
            PlayerMenus.FillDiscs(DiscFlyout, ViewModel);
        }

        private void TitleFlyout_Opening(object? sender, object e)
        {
            _menuOpen = true;
            PlayerMenus.FillTitles(TitleFlyout, ViewModel);
        }

        private void AudioFlyout_Opening(object? sender, object e)
        {
            _menuOpen = true;
            PlayerMenus.FillAudioTracks(AudioFlyout, ViewModel);
        }

        private void SubtitleFlyout_Opening(object? sender, object e)
        {
            _menuOpen = true;
            PlayerMenus.FillSubtitles(SubtitleFlyout, ViewModel);
        }

        private void MoreFlyout_Opening(object? sender, object e)
        {
            _menuOpen = true;
            PlayerMenus.FillMore(MoreFlyout, ViewModel, _shell);
        }

        private void Flyout_Closed(object? sender, object e)
        {
            _menuOpen = false;
            _autoHide.Show();
        }
    }
}
