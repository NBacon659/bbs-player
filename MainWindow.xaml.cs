using System;
using System.IO;
using System.Linq;
using LibVLCSharp.Platforms.Windows;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using VirtualKey = Windows.System.VirtualKey;

namespace BbsPlayer
{
    public sealed partial class MainWindow : Window
    {
        private const string PlayGlyph = "\uE768";
        private const string PauseGlyph = "\uE769";
        private const string VolumeGlyph = "\uE767";
        private const string MuteGlyph = "\uE74F";
        private const string FullscreenGlyph = "\uE740";
        private const string ExitFullscreenGlyph = "\uE73F";

        private LibVLC? _libvlc;
        private MediaPlayer? _mp;
        private Media? _media;

        private bool _isDisc;          // current media is a DVD (arrow keys drive the disc menu)
        private bool _isSeeking;       // user is dragging the seek slider
        private bool _updatingSlider;  // slider value is being set from code, not by the user
        private bool _isFullscreen;
        private bool _pointerOverControls;
        private bool _flyoutOpen;

        private readonly DispatcherTimer _hideTimer;

        public MainWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.Title = "BBS Player";

            // LibVLC can only be created once the VideoView has built its swap chain.
            VideoView.Initialized += VideoView_Initialized;
            Closed += MainWindow_Closed;

            // The slider's thumb marks pointer events as handled, so listen for handled events too.
            SeekSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(SeekSlider_PointerPressed), true);
            SeekSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);
            SeekSlider.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _hideTimer.Tick += HideTimer_Tick;
        }

        // ---------------------------------------------------------------- engine setup

        private void VideoView_Initialized(object? sender, InitializedEventArgs e)
        {
            _libvlc = new LibVLC(enableDebugLogs: false, e.SwapChainOptions);
            _mp = new MediaPlayer(_libvlc);

            // LibVLC raises events on its own threads: always hop to the UI thread,
            // and never call back into the player from inside the event itself.
            _mp.TimeChanged += (s, a) => RunOnUi(() => OnTimeChanged(a.Time));
            _mp.LengthChanged += (s, a) => RunOnUi(() => OnLengthChanged(a.Length));
            _mp.Playing += (s, a) => RunOnUi(OnPlaying);
            _mp.Paused += (s, a) => RunOnUi(OnPaused);
            _mp.Stopped += (s, a) => RunOnUi(OnStopped);
            _mp.EndReached += (s, a) => RunOnUi(() => _mp?.Stop());
            _mp.EncounteredError += (s, a) => RunOnUi(() =>
                ShowError("That couldn't be played. If it's a disc, check that it's inserted and readable."));

            PlayPauseButton.Focus(FocusState.Programmatic);
        }

        private void RunOnUi(Action action)
        {
            DispatcherQueue.TryEnqueue(() => action());
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            _hideTimer.Stop();

            var mp = _mp;
            _mp = null;
            if (mp != null)
            {
                mp.Stop();
                mp.Dispose();
            }

            _media?.Dispose();
            _libvlc?.Dispose();
        }

        // ---------------------------------------------------------------- opening media

        private async void OpenFile_Click(object sender, RoutedEventArgs e)
        {
            if (_libvlc == null) return;

            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
            picker.FileTypeFilter.Add("*");

            // Unpackaged WinUI 3 apps must tell the picker which window owns it.
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));

            var file = await picker.PickSingleFileAsync();
            if (file == null || _libvlc == null) return;

            StartPlayback(new Media(_libvlc, file.Path, FromType.FromPath), file.Name, isDisc: false);
        }

        private void PlayFirstDisc_Click(object sender, RoutedEventArgs e)
        {
            var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.DriveType == DriveType.CDRom && d.IsReady);
            if (drive == null)
            {
                ShowError("No disc found. Insert a DVD and try again.");
                return;
            }

            PlayDisc(drive);
        }

        private void PlayDisc(DriveInfo drive)
        {
            if (_libvlc == null) return;

            // "E:\" becomes the MRL "dvd:///E:/"
            var mrl = "dvd:///" + drive.Name.Replace('\\', '/');
            StartPlayback(new Media(_libvlc, mrl, FromType.FromLocation), DescribeDrive(drive), isDisc: true);
        }

        private static string DescribeDrive(DriveInfo drive)
        {
            var letter = drive.Name.TrimEnd('\\');
            try
            {
                if (drive.IsReady && !string.IsNullOrWhiteSpace(drive.VolumeLabel))
                {
                    return $"{drive.VolumeLabel} ({letter})";
                }
            }
            catch (IOException)
            {
                // Drive went away between the checks; fall through to the bare letter.
            }

            return letter;
        }

        private void StartPlayback(Media media, string displayName, bool isDisc)
        {
            if (_mp == null)
            {
                media.Dispose();
                return;
            }

            var previous = _media;
            _media = media;
            _isDisc = isDisc;

            ErrorBar.IsOpen = false;
            NowPlayingText.Text = "—  " + displayName;

            _mp.Play(media);
            previous?.Dispose();
        }

        private void ShowError(string message)
        {
            ErrorBar.Message = message;
            ErrorBar.IsOpen = true;
        }

        // ---------------------------------------------------------------- player events (UI thread)

        private void OnPlaying()
        {
            PlayPauseIcon.Glyph = PauseGlyph;
            EmptyState.Visibility = Visibility.Collapsed;

            // LibVLC ignores volume changes made before audio output exists, so re-apply here.
            if (_mp != null) _mp.Volume = (int)VolumeSlider.Value;

            ShowControls();
        }

        private void OnPaused()
        {
            PlayPauseIcon.Glyph = PlayGlyph;
            ShowControls();
        }

        private void OnStopped()
        {
            PlayPauseIcon.Glyph = PlayGlyph;
            EmptyState.Visibility = Visibility.Visible;

            _updatingSlider = true;
            SeekSlider.Value = 0;
            _updatingSlider = false;
            CurrentText.Text = FormatTime(0);

            ShowControls();
        }

        private void OnLengthChanged(long lengthMs)
        {
            _updatingSlider = true;
            SeekSlider.Maximum = Math.Max(1, lengthMs);
            _updatingSlider = false;
            TotalText.Text = FormatTime(lengthMs);
        }

        private void OnTimeChanged(long timeMs)
        {
            if (_isSeeking) return;

            _updatingSlider = true;
            SeekSlider.Value = timeMs;
            _updatingSlider = false;
            CurrentText.Text = FormatTime(timeMs);
        }

        private static string FormatTime(long ms)
        {
            var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
            return t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{t.Minutes}:{t.Seconds:00}";
        }

        // ---------------------------------------------------------------- transport

        private void PlayPause_Click(object sender, RoutedEventArgs e) => TogglePlayPause();

        private void TogglePlayPause()
        {
            if (_mp == null || _media == null) return;

            if (_mp.IsPlaying) _mp.Pause();
            else _mp.Play();
        }

        private void Stop_Click(object sender, RoutedEventArgs e) => _mp?.Stop();

        private void PreviousChapter_Click(object sender, RoutedEventArgs e) => _mp?.PreviousChapter();

        private void NextChapter_Click(object sender, RoutedEventArgs e) => _mp?.NextChapter();

        private void SeekSlider_PointerPressed(object sender, PointerRoutedEventArgs e) => _isSeeking = true;

        private void SeekSlider_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isSeeking) return;

            _isSeeking = false;
            SeekTo((long)SeekSlider.Value);
        }

        private void SeekSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_updatingSlider) return;

            CurrentText.Text = FormatTime((long)e.NewValue);

            // While dragging, only the label updates; the seek happens on release.
            if (!_isSeeking) SeekTo((long)e.NewValue);
        }

        private void SeekTo(long timeMs)
        {
            if (_mp == null || !_mp.IsSeekable) return;
            _mp.Time = Math.Max(0, timeMs);
        }

        private void SeekBy(long deltaMs)
        {
            if (_mp == null) return;
            SeekTo(_mp.Time + deltaMs);
        }

        // ---------------------------------------------------------------- volume

        private void VolumeSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_mp != null) _mp.Volume = (int)e.NewValue;
        }

        private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

        private void ToggleMute()
        {
            if (_mp == null) return;

            var mute = !_mp.Mute;
            _mp.Mute = mute;
            MuteIcon.Glyph = mute ? MuteGlyph : VolumeGlyph;
        }

        // ---------------------------------------------------------------- flyouts

        private void DiscFlyout_Opening(object? sender, object e)
        {
            _flyoutOpen = true;
            DiscFlyout.Items.Clear();

            var drives = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).ToList();
            if (drives.Count == 0)
            {
                DiscFlyout.Items.Add(new MenuFlyoutItem { Text = "No optical drives found", IsEnabled = false });
                return;
            }

            foreach (var drive in drives)
            {
                var target = drive;
                var item = new MenuFlyoutItem
                {
                    Text = target.IsReady ? DescribeDrive(target) : $"{target.Name.TrimEnd('\\')} (no disc)",
                    IsEnabled = target.IsReady,
                };
                item.Click += (s, a) => PlayDisc(target);
                DiscFlyout.Items.Add(item);
            }
        }

        private void TitleFlyout_Opening(object? sender, object e)
        {
            _flyoutOpen = true;
            TitleFlyout.Items.Clear();

            if (_mp == null || _media == null)
            {
                TitleFlyout.Items.Add(new MenuFlyoutItem { Text = "Nothing is playing", IsEnabled = false });
                return;
            }

            if (_isDisc)
            {
                var menuItem = new MenuFlyoutItem { Text = "Disc menu" };
                menuItem.Click += (s, a) => { if (_mp != null) _mp.Title = 0; };
                TitleFlyout.Items.Add(menuItem);
                TitleFlyout.Items.Add(new MenuFlyoutSeparator());
            }

            var titles = _mp.TitleDescription;
            if (titles.Length == 0)
            {
                TitleFlyout.Items.Add(new MenuFlyoutItem { Text = "No titles", IsEnabled = false });
                return;
            }

            var current = _mp.Title;
            foreach (var title in titles)
            {
                var id = title.Id;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = string.IsNullOrWhiteSpace(title.Name) ? $"Title {id}" : title.Name,
                    IsChecked = id == current,
                };
                item.Click += (s, a) => { if (_mp != null) _mp.Title = id; };
                TitleFlyout.Items.Add(item);
            }
        }

        private void AudioFlyout_Opening(object? sender, object e)
        {
            _flyoutOpen = true;
            FillTrackFlyout(AudioFlyout, _mp?.AudioTrackDescription, _mp?.AudioTrack ?? -1,
                id => _mp?.SetAudioTrack(id), "No audio tracks");
        }

        private void SubtitleFlyout_Opening(object? sender, object e)
        {
            _flyoutOpen = true;
            FillTrackFlyout(SubtitleFlyout, _mp?.SpuDescription, _mp?.Spu ?? -1,
                id => _mp?.SetSpu(id), "No subtitles");
        }

        private static void FillTrackFlyout(MenuFlyout flyout, TrackDescription[]? tracks, int currentId,
            Action<int> select, string emptyText)
        {
            flyout.Items.Clear();

            if (tracks == null || tracks.Length == 0)
            {
                flyout.Items.Add(new MenuFlyoutItem { Text = emptyText, IsEnabled = false });
                return;
            }

            foreach (var track in tracks)
            {
                var id = track.Id;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = string.IsNullOrWhiteSpace(track.Name) ? $"Track {id}" : track.Name,
                    IsChecked = id == currentId,
                };
                item.Click += (s, a) => select(id);
                flyout.Items.Add(item);
            }
        }

        private void Flyout_Closed(object? sender, object e)
        {
            _flyoutOpen = false;
            RestartHideTimer();
        }

        // ---------------------------------------------------------------- fullscreen

        private void Fullscreen_Click(object sender, RoutedEventArgs e) => SetFullscreen(!_isFullscreen);

        private void InputLayer_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => SetFullscreen(!_isFullscreen);

        private void SetFullscreen(bool fullscreen)
        {
            if (_isFullscreen == fullscreen) return;

            _isFullscreen = fullscreen;
            AppWindow.SetPresenter(fullscreen ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Default);
            AppTitleBar.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible;
            FullscreenIcon.Glyph = fullscreen ? ExitFullscreenGlyph : FullscreenGlyph;
            ShowControls();
        }

        // ---------------------------------------------------------------- auto-hiding controls

        private void VideoHost_PointerMoved(object sender, PointerRoutedEventArgs e) => ShowControls();

        private void ControlBar_PointerEntered(object sender, PointerRoutedEventArgs e) => _pointerOverControls = true;

        private void ControlBar_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            _pointerOverControls = false;
            RestartHideTimer();
        }

        private void InputLayer_Tapped(object sender, TappedRoutedEventArgs e)
        {
            // Keep keyboard focus inside the window so shortcuts keep working.
            PlayPauseButton.Focus(FocusState.Programmatic);
        }

        private void ShowControls()
        {
            ControlBar.Visibility = Visibility.Visible;
            RestartHideTimer();
        }

        private void RestartHideTimer()
        {
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        private void HideTimer_Tick(object? sender, object e)
        {
            _hideTimer.Stop();

            var playing = _mp != null && _mp.IsPlaying;
            if (playing && !_pointerOverControls && !_flyoutOpen && !_isSeeking)
            {
                ControlBar.Visibility = Visibility.Collapsed;
            }
        }

        // ---------------------------------------------------------------- keyboard

        private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (_flyoutOpen) return; // let open menus handle their own keys

            var ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(CoreVirtualKeyStates.Down);

            // On a disc, plain arrows and Enter drive the DVD menu. Ctrl+arrows always seek.
            var discNavigation = _isDisc && !ctrl && _mp != null;

            switch (e.Key)
            {
                case VirtualKey.Space:
                    TogglePlayPause();
                    break;

                case VirtualKey.F:
                case VirtualKey.F11:
                    SetFullscreen(!_isFullscreen);
                    break;

                case VirtualKey.Escape:
                    if (!_isFullscreen) return;
                    SetFullscreen(false);
                    break;

                case VirtualKey.M:
                    ToggleMute();
                    break;

                case VirtualKey.O:
                    if (!ctrl) return;
                    OpenFile_Click(this, new RoutedEventArgs());
                    break;

                case VirtualKey.Enter:
                    if (!discNavigation) return;
                    _mp!.Navigate((uint)NavigationMode.Activate);
                    break;

                case VirtualKey.Left:
                    if (discNavigation) _mp!.Navigate((uint)NavigationMode.Left);
                    else SeekBy(-10_000);
                    break;

                case VirtualKey.Right:
                    if (discNavigation) _mp!.Navigate((uint)NavigationMode.Right);
                    else SeekBy(10_000);
                    break;

                case VirtualKey.Up:
                    if (discNavigation) _mp!.Navigate((uint)NavigationMode.Up);
                    else VolumeSlider.Value = Math.Min(100, VolumeSlider.Value + 5);
                    break;

                case VirtualKey.Down:
                    if (discNavigation) _mp!.Navigate((uint)NavigationMode.Down);
                    else VolumeSlider.Value = Math.Max(0, VolumeSlider.Value - 5);
                    break;

                default:
                    return;
            }

            e.Handled = true;
            ShowControls();
        }
    }
}
