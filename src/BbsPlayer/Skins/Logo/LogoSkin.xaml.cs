using System;
using System.Collections.Generic;
using System.Globalization;
using BbsPlayer.Core.Services;
using BbsPlayer.Core.ViewModels;
using BbsPlayer.Shell;
using BbsPlayer.Skins.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace BbsPlayer.Skins
{
    /// <summary>
    /// The Logo skin: a round, borderless window filled with the logo artwork. The artwork is enlarged so
    /// the pig's headphones sit against the left and right edges of the video, which takes the place of its
    /// face; the controls are a bar across the bottom of the disc. Dragging the artwork moves the window.
    /// </summary>
    public sealed partial class LogoSkin : UserControl, ISkin
    {
        public const string Id = "logo";

        private const string SizeOption = Id + ".size";
        private const int DefaultSize = 840;

        private static readonly (string Label, int Size)[] Sizes =
        {
            ("Small", 700), ("Medium", DefaultSize), ("Large", 980),
        };

        // The artwork's own coordinate space, and the box between the pig's headphones that the screen fills.
        private const double ArtWidth = 228.8;
        private const double ArtHeight = 228.07;
        private const double FaceLeft = 66;
        private const double FaceRight = 156;
        private const double FaceCentreY = 122;

        // How much larger than the window the artwork is drawn. Any more and the headphones run under the ring.
        private const double ArtScale = 1.3;

        // Where things sit on the disc, as fractions of its diameter.
        private const double ScreenCentreY = 0.52;
        private const double ControlsTop = 0.70;
        private const double ControlsWidth = 0.52;
        private const double RingWidth = 11.0 / 512;

        private readonly IShell _shell;
        private readonly ISettingsStore _settings;
        private readonly LogoBackdrop _backdrop = new LogoBackdrop();
        private readonly SeekSliderBinder _seekBinder;
        private readonly WindowDragBinder _dragBinder;

        private bool _menuOpen;

        public LogoSkin(SkinContext context)
        {
            ViewModel = context.ViewModel;
            _shell = context.Shell;
            _settings = context.Settings;

            InitializeComponent();

            _seekBinder = SeekSliderBinder.Attach(SeekSlider, ViewModel);
            _dragBinder = WindowDragBinder.Attach(_backdrop.DragSurface, _shell);

            WindowLayout = Arrange(ReadSize());
        }

        /// <summary>Bound from XAML with x:Bind.</summary>
        public PlayerViewModel ViewModel { get; }

        public FrameworkElement View => this;

        public FrameworkElement? Backdrop => _backdrop;

        public SkinWindowLayout? WindowLayout { get; private set; }

        public event EventHandler? WindowLayoutChanged;

        public bool IsMenuOpen => _menuOpen;

        public void NotifyActivity()
        {
            // Nothing here hides, so there is nothing to bring back.
        }

        public void FocusDefault() => PlayPauseButton.Focus(FocusState.Programmatic);

        public void Detach()
        {
            _seekBinder.Dispose();
            _dragBinder.Dispose();
        }

        // x:Bind function bindings
        public string PlayPauseGlyph(bool isPlaying) => Glyphs.PlayPause(isPlaying);

        public string MuteGlyph(bool isMuted) => Glyphs.VolumeOrMute(isMuted);

        // ---------------------------------------------------------------- layout

        /// <summary>Positions everything for a disc of this diameter and returns the window that goes with it.</summary>
        private SkinWindowLayout Arrange(double diameter)
        {
            // Place the artwork so the box between the headphones lands centred on the disc.
            var art = diameter * ArtScale;
            var screenWidth = Math.Round(art * (FaceRight - FaceLeft) / ArtWidth);
            var screenHeight = Math.Round(screenWidth * 9 / 16);
            var video = new Rect(
                Math.Round((diameter - screenWidth) / 2),
                Math.Round(diameter * ScreenCentreY - screenHeight / 2),
                screenWidth,
                screenHeight);

            var artBounds = new Rect(
                diameter / 2 - art * ((FaceLeft + FaceRight) / 2) / ArtWidth,
                diameter * ScreenCentreY - art * FaceCentreY / ArtWidth,
                art,
                art * ArtHeight / ArtWidth);

            _backdrop.Arrange(artBounds, video, diameter * RingWidth);

            ScreenArea.Width = video.Width;
            ScreenArea.Height = video.Height;
            ScreenArea.Margin = new Thickness(video.X, video.Y, 0, 0);

            ControlBar.Width = Math.Round(diameter * ControlsWidth);
            ControlBar.Margin = new Thickness(0, Math.Round(diameter * ControlsTop), 0, 0);

            return new SkinWindowLayout(diameter, diameter, Elliptical: true, video);
        }

        private int ReadSize()
        {
            if (_settings.Settings.SkinOptions.TryGetValue(SizeOption, out var text) &&
                int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size))
            {
                return Math.Clamp(size, Sizes[0].Size, Sizes[^1].Size);
            }

            return DefaultSize;
        }

        private void SetSize(int size)
        {
            _settings.Settings.SkinOptions[SizeOption] = size.ToString(CultureInfo.InvariantCulture);
            _settings.Save();

            WindowLayout = Arrange(size);
            WindowLayoutChanged?.Invoke(this, EventArgs.Empty);
        }

        // ---------------------------------------------------------------- buttons and menus

        private void Fullscreen_Click(object sender, RoutedEventArgs e) => _shell.ToggleFullscreen();

        private void Minimize_Click(object sender, RoutedEventArgs e) => _shell.MinimizeWindow();

        private void Close_Click(object sender, RoutedEventArgs e) => _shell.CloseWindow();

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
            PlayerMenus.FillMore(MoreFlyout, ViewModel, _shell, AddSizeOptions);
        }

        private void AddSizeOptions(IList<MenuFlyoutItemBase> items)
        {
            var current = ReadSize();
            foreach (var (label, size) in Sizes)
            {
                var item = new ToggleMenuFlyoutItem { Text = $"{label} logo", IsChecked = size == current };
                item.Click += (s, e) => SetSize(size);
                items.Add(item);
            }
        }

        private void Flyout_Closed(object? sender, object e) => _menuOpen = false;
    }
}
