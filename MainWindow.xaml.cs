using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LibVLCSharp.Platforms.Windows;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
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

        private const string SourceUrl = "https://github.com/NBacon659/bbs-player";
        private const string StudioUrl = "https://baconbitsstudio.com";

        // Positions within this distance of either end are not worth resuming from.
        private const long ResumeMarginMs = 30_000;

        private static readonly float[] SpeedOptions = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };
        private static readonly string[] SubtitleExtensions = { ".srt", ".ass", ".ssa", ".sub", ".vtt" };

        private readonly AppSettings _settings = AppSettings.Load();
        private readonly string[] _startupArgs;

        private LibVLC? _libvlc;
        private MediaPlayer? _mp;
        private Media? _media;

        private string? _currentFilePath; // null while a disc (or nothing) is playing
        private long _pendingResumeMs;    // applied once, when playback actually starts

        private bool _isDisc;          // current media is a DVD (arrow keys drive the disc menu)
        private bool _isSeeking;       // user is dragging the seek slider
        private bool _updatingSlider;  // slider value is being set from code, not by the user
        private bool _isFullscreen;
        private bool _pointerOverControls;
        private bool _flyoutOpen;
        private bool _dialogOpen;

        private readonly DispatcherTimer _hideTimer;
        private readonly DispatcherTimer _messageTimer;

        public MainWindow(string[] startupArgs)
        {
            _startupArgs = startupArgs;

            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.Title = "BBS Player";

            var iconPath = AssetPath("app.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);

            VolumeSlider.Value = _settings.Volume;
            ApplyAlwaysOnTop();

            // LibVLC can only be created once the VideoView has built its swap chain.
            VideoView.Initialized += VideoView_Initialized;
            Closed += MainWindow_Closed;

            // The slider's thumb marks pointer events as handled, so listen for handled events too.
            SeekSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(SeekSlider_PointerPressed), true);
            SeekSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);
            SeekSlider.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(SeekSlider_PointerReleased), true);

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _hideTimer.Tick += HideTimer_Tick;

            _messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _messageTimer.Tick += (s, e) =>
            {
                _messageTimer.Stop();
                MessageBar.IsOpen = false;
            };
        }

        private static string AssetPath(string fileName) =>
            Path.Combine(AppContext.BaseDirectory, "Assets", fileName);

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
            _mp.EndReached += (s, a) => RunOnUi(OnEndReached);
            _mp.EncounteredError += (s, a) => RunOnUi(() =>
                ShowError("That couldn't be played. If it's a disc, check that it's inserted and readable."));

            PlayPauseButton.Focus(FocusState.Programmatic);

            OpenStartupMedia();
        }

        /// <summary>Handles "BbsPlayer.exe file" (file associations) and "BbsPlayer.exe --disc E:\" (AutoPlay).</summary>
        private void OpenStartupMedia()
        {
            if (_startupArgs.Length == 0) return;

            if (string.Equals(_startupArgs[0], "--disc", StringComparison.OrdinalIgnoreCase))
            {
                if (_startupArgs.Length > 1) OpenPath(_startupArgs[1], forceDisc: true);
                return;
            }

            OpenPath(_startupArgs[0]);
        }

        private void RunOnUi(Action action)
        {
            DispatcherQueue.TryEnqueue(() => action());
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            _hideTimer.Stop();
            _messageTimer.Stop();

            SaveResumePosition();
            _settings.Volume = (int)VolumeSlider.Value;
            _settings.Save();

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
            var path = await PickFileAsync(PickerLocationId.VideosLibrary, "*");
            if (path != null) OpenPath(path);
        }

        private async Task<string?> PickFileAsync(PickerLocationId start, params string[] extensions)
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = start };
            foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);

            // Unpackaged WinUI 3 apps must tell the picker which window owns it.
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));

            var file = await picker.PickSingleFileAsync();
            return file?.Path;
        }

        private void PlayFirstDisc_Click(object sender, RoutedEventArgs e)
        {
            var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.DriveType == DriveType.CDRom && d.IsReady);
            if (drive == null)
            {
                ShowError("No disc found. Insert a DVD and try again.");
                return;
            }

            PlayDiscFolder(drive.Name);
        }

        /// <summary>Opens a media file, a drive root, or a folder containing VIDEO_TS.</summary>
        private void OpenPath(string path, bool forceDisc = false)
        {
            path = path.Trim().Trim('"');
            if (path.Length == 2 && path[1] == ':') path += "\\"; // "E:" -> "E:\"

            try
            {
                if (forceDisc || LooksLikeDisc(path))
                {
                    PlayDiscFolder(path);
                    return;
                }

                if (File.Exists(path))
                {
                    PlayFile(path);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or UriFormatException)
            {
                // Fall through to the message below.
            }

            ShowError($"Couldn't open \"{path}\".");
        }

        private static bool LooksLikeDisc(string path)
        {
            if (!Directory.Exists(path)) return false;

            return Directory.Exists(Path.Combine(path, "VIDEO_TS")) || IsVideoTsFolder(path);
        }

        private static bool IsVideoTsFolder(string path) =>
            string.Equals(Path.GetFileName(path.TrimEnd('\\', '/')), "VIDEO_TS", StringComparison.OrdinalIgnoreCase);

        private void PlayFile(string path)
        {
            if (_libvlc == null) return;

            StartPlayback(new Media(_libvlc, path, FromType.FromPath), Path.GetFileName(path), isDisc: false, filePath: path);
        }

        private void PlayDiscFolder(string folder)
        {
            if (_libvlc == null) return;

            // Point at the disc root rather than the VIDEO_TS folder inside it.
            if (IsVideoTsFolder(folder))
            {
                folder = Path.GetDirectoryName(folder.TrimEnd('\\', '/')) ?? folder;
            }

            // "E:\" -> "file:///E:/" -> "dvd:///E:/" (Uri takes care of escaping spaces etc.)
            var mrl = "dvd:///" + new Uri(folder).AbsoluteUri.Substring("file:///".Length);

            StartPlayback(new Media(_libvlc, mrl, FromType.FromLocation), DescribeDisc(folder), isDisc: true, filePath: null);
        }

        private static string DescribeDisc(string folder)
        {
            var root = Path.GetPathRoot(folder);
            var isDriveRoot = root != null &&
                string.Equals(root.TrimEnd('\\'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

            if (!isDriveRoot)
            {
                return Path.GetFileName(folder.TrimEnd('\\', '/'));
            }

            var letter = root!.TrimEnd('\\');
            try
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady && !string.IsNullOrWhiteSpace(drive.VolumeLabel))
                {
                    return $"{drive.VolumeLabel} ({letter})";
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Drive went away between the checks; fall through to the bare letter.
            }

            return letter;
        }

        private void StartPlayback(Media media, string displayName, bool isDisc, string? filePath)
        {
            if (_mp == null)
            {
                media.Dispose();
                return;
            }

            // Remember where the previous file was before replacing it.
            SaveResumePosition();

            var previous = _media;
            _media = media;
            _isDisc = isDisc;
            _currentFilePath = filePath;
            _pendingResumeMs = 0;

            if (filePath != null)
            {
                if (_settings.ResumePositions.TryGetValue(filePath, out var resumeMs)) _pendingResumeMs = resumeMs;
                _settings.AddRecentFile(filePath);
                _settings.Save();
            }

            MessageBar.IsOpen = false;
            NowPlayingText.Text = "—  " + displayName;

            _mp.Play(media);
            previous?.Dispose();
        }

        /// <summary>Stores the current file's position so it can be resumed later. Files only, not discs.</summary>
        private void SaveResumePosition()
        {
            if (_mp == null || _isDisc || _currentFilePath == null) return;

            var time = _mp.Time;
            var length = _mp.Length;

            if (time > ResumeMarginMs && length > 0 && time < length - ResumeMarginMs)
            {
                _settings.SetResumePosition(_currentFilePath, time);
            }
            else
            {
                _settings.ResumePositions.Remove(_currentFilePath);
            }
        }

        // ---------------------------------------------------------------- messages

        private void ShowError(string message)
        {
            _messageTimer.Stop();
            MessageBar.Severity = InfoBarSeverity.Error;
            MessageBar.Title = "Playback problem";
            MessageBar.Message = message;
            MessageBar.IsOpen = true;
        }

        private void ShowInfo(string message)
        {
            MessageBar.Severity = InfoBarSeverity.Informational;
            MessageBar.Title = string.Empty;
            MessageBar.Message = message;
            MessageBar.IsOpen = true;

            _messageTimer.Stop();
            _messageTimer.Start();
        }

        // ---------------------------------------------------------------- player events (UI thread)

        private void OnPlaying()
        {
            PlayPauseIcon.Glyph = PauseGlyph;
            EmptyState.Visibility = Visibility.Collapsed;

            if (_mp != null)
            {
                // LibVLC ignores volume changes made before audio output exists, so re-apply here.
                _mp.Volume = (int)VolumeSlider.Value;

                if (_pendingResumeMs > 0)
                {
                    _mp.Time = _pendingResumeMs;
                    ShowInfo($"Resumed from {FormatTime(_pendingResumeMs)}. Press Home to start over.");
                    _pendingResumeMs = 0;
                }
            }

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

        private void OnEndReached()
        {
            // Finished: nothing to resume next time.
            if (_currentFilePath != null)
            {
                _settings.ResumePositions.Remove(_currentFilePath);
                _settings.Save();
            }

            _mp?.Stop();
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

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            SaveResumePosition();
            _settings.Save();
            _mp?.Stop();
        }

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

        private void ChangeVolume(int delta)
        {
            VolumeSlider.Value = Math.Clamp(VolumeSlider.Value + delta, 0, 100);
        }

        private void InputLayer_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
        {
            var delta = e.GetCurrentPoint(InputLayer).Properties.MouseWheelDelta;
            if (delta == 0) return;

            ChangeVolume(delta > 0 ? 5 : -5);
            ShowControls();
            e.Handled = true;
        }

        private void Mute_Click(object sender, RoutedEventArgs e) => ToggleMute();

        private void ToggleMute()
        {
            if (_mp == null) return;

            var mute = !_mp.Mute;
            _mp.Mute = mute;
            MuteIcon.Glyph = mute ? MuteGlyph : VolumeGlyph;
        }

        // ---------------------------------------------------------------- drag and drop

        private void VideoHost_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
            }
        }

        private async void VideoHost_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;

            var items = await e.DataView.GetStorageItemsAsync();
            if (items.Count == 0) return;

            var path = items[0].Path;

            // A subtitle file dropped onto a playing video is attached instead of opened.
            if (_media != null && SubtitleExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            {
                AddSubtitleFile(path);
                return;
            }

            OpenPath(path);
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
                var root = drive.Name;
                var item = new MenuFlyoutItem
                {
                    Text = drive.IsReady ? DescribeDisc(root) : $"{root.TrimEnd('\\')} (no disc)",
                    IsEnabled = drive.IsReady,
                };
                item.Click += (s, a) => PlayDiscFolder(root);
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

            SubtitleFlyout.Items.Add(new MenuFlyoutSeparator());
            var addItem = new MenuFlyoutItem { Text = "Add subtitle file…", IsEnabled = _media != null };
            addItem.Click += AddSubtitle_Click;
            SubtitleFlyout.Items.Add(addItem);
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

        private void MoreFlyout_Opening(object? sender, object e)
        {
            _flyoutOpen = true;
            MoreFlyout.Items.Clear();

            var hasMedia = _mp != null && _media != null;

            // Playback speed
            var speedMenu = new MenuFlyoutSubItem { Text = "Playback speed", IsEnabled = hasMedia };
            var currentRate = _mp?.Rate ?? 1f;
            foreach (var speed in SpeedOptions)
            {
                var rate = speed;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = rate == 1f ? "Normal" : $"{rate:0.##}x",
                    IsChecked = Math.Abs(currentRate - rate) < 0.01f,
                };
                item.Click += (s, a) => _mp?.SetRate(rate);
                speedMenu.Items.Add(item);
            }
            MoreFlyout.Items.Add(speedMenu);

            // Aspect ratio
            var aspectMenu = new MenuFlyoutSubItem { Text = "Aspect ratio", IsEnabled = hasMedia };
            var currentAspect = _mp?.AspectRatio;
            foreach (var (label, value) in new (string, string?)[] { ("Default", null), ("16:9", "16:9"), ("4:3", "4:3"), ("21:9", "21:9") })
            {
                var aspect = value;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = label,
                    IsChecked = string.IsNullOrEmpty(aspect) ? string.IsNullOrEmpty(currentAspect) : aspect == currentAspect,
                };
                item.Click += (s, a) => { if (_mp != null) _mp.AspectRatio = aspect; };
                aspectMenu.Items.Add(item);
            }
            MoreFlyout.Items.Add(aspectMenu);

            var snapshotItem = new MenuFlyoutItem { Text = "Take snapshot", IsEnabled = hasMedia };
            snapshotItem.Click += (s, a) => TakeSnapshot();
            MoreFlyout.Items.Add(snapshotItem);

            MoreFlyout.Items.Add(new MenuFlyoutSeparator());

            // Recent files
            var recentMenu = new MenuFlyoutSubItem { Text = "Recent files", IsEnabled = _settings.RecentFiles.Count > 0 };
            foreach (var recent in _settings.RecentFiles)
            {
                var path = recent;
                var item = new MenuFlyoutItem { Text = Path.GetFileName(path) };
                ToolTipService.SetToolTip(item, path);
                item.Click += (s, a) => OpenPath(path);
                recentMenu.Items.Add(item);
            }
            if (_settings.RecentFiles.Count > 0)
            {
                recentMenu.Items.Add(new MenuFlyoutSeparator());
                var clearItem = new MenuFlyoutItem { Text = "Clear recent files" };
                clearItem.Click += (s, a) =>
                {
                    _settings.RecentFiles.Clear();
                    _settings.Save();
                };
                recentMenu.Items.Add(clearItem);
            }
            MoreFlyout.Items.Add(recentMenu);

            var onTopItem = new ToggleMenuFlyoutItem { Text = "Always on top", IsChecked = _settings.AlwaysOnTop };
            onTopItem.Click += (s, a) =>
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                _settings.Save();
                ApplyAlwaysOnTop();
            };
            MoreFlyout.Items.Add(onTopItem);

            var defaultItem = new MenuFlyoutItem { Text = "Set as default player…" };
            defaultItem.Click += (s, a) =>
            {
                // Windows only lets the user choose defaults, so open the Default apps page.
                _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:defaultapps"));
            };
            MoreFlyout.Items.Add(defaultItem);

            MoreFlyout.Items.Add(new MenuFlyoutSeparator());

            var aboutItem = new MenuFlyoutItem { Text = "About BBS Player" };
            aboutItem.Click += async (s, a) => await ShowAboutAsync();
            MoreFlyout.Items.Add(aboutItem);
        }

        private void Flyout_Closed(object? sender, object e)
        {
            _flyoutOpen = false;
            RestartHideTimer();
        }

        // ---------------------------------------------------------------- extras

        private async void AddSubtitle_Click(object sender, RoutedEventArgs e)
        {
            var path = await PickFileAsync(PickerLocationId.VideosLibrary, SubtitleExtensions);
            if (path != null) AddSubtitleFile(path);
        }

        private void AddSubtitleFile(string path)
        {
            if (_mp == null || _media == null) return;

            var added = _mp.AddSlave(MediaSlaveType.Subtitle, new Uri(path).AbsoluteUri, true);
            if (added) ShowInfo($"Subtitles added: {Path.GetFileName(path)}");
            else ShowError("That subtitle file couldn't be loaded.");
        }

        private void TakeSnapshot()
        {
            if (_mp == null || _media == null) return;

            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "BBS Player");
                Directory.CreateDirectory(folder);

                var file = Path.Combine(folder, $"snapshot-{DateTime.Now:yyyyMMdd-HHmmss}.png");

                // Width and height of 0 keep the video's native size.
                if (_mp.TakeSnapshot(0, file, 0, 0)) ShowInfo($"Snapshot saved to {file}");
                else ShowError("The snapshot couldn't be taken.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShowError("The snapshot couldn't be saved to your Pictures folder.");
            }
        }

        private void ApplyAlwaysOnTop()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = _settings.AlwaysOnTop;
            }
        }

        private async Task ShowAboutAsync()
        {
            if (_dialogOpen) return;

            var version = typeof(App).Assembly.GetName().Version;
            var versionText = version == null ? string.Empty : $"Version {version.Major}.{version.Minor}.{version.Build}";

            var panel = new StackPanel { Spacing = 10, MaxWidth = 420 };

            var logoPath = AssetPath("logo.png");
            if (File.Exists(logoPath))
            {
                panel.Children.Add(new Image
                {
                    Source = new BitmapImage(new Uri(logoPath)),
                    Width = 112,
                    Height = 112,
                    HorizontalAlignment = HorizontalAlignment.Center,
                });
            }

            panel.Children.Add(new TextBlock { Text = versionText, HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(new TextBlock
            {
                Text = "Copyright © 2026 BaconBitsStudio LLC",
                HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = 0.8,
            });
            panel.Children.Add(new TextBlock
            {
                Text = "BBS Player is free software, licensed under the GNU General Public License, version 3 or later. " +
                       "It comes with no warranty. Playback is powered by LibVLC and LibVLCSharp from the VideoLAN project; " +
                       "see THIRD-PARTY-NOTICES in the install folder. " +
                       "The BBS Player name and logo are trademarks of BaconBitsStudio LLC and are not covered by that license.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
            });

            var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            links.Children.Add(new HyperlinkButton { Content = "baconbitsstudio.com", NavigateUri = new Uri(StudioUrl) });
            links.Children.Add(new HyperlinkButton { Content = "Source code", NavigateUri = new Uri(SourceUrl) });
            panel.Children.Add(links);

            var dialog = new ContentDialog
            {
                Title = "BBS Player",
                Content = panel,
                CloseButtonText = "Close",
                XamlRoot = Content.XamlRoot,
            };

            _dialogOpen = true;
            try
            {
                await dialog.ShowAsync();
            }
            finally
            {
                _dialogOpen = false;
            }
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

            // Leaving fullscreen creates a fresh window presenter, so re-apply this.
            if (!fullscreen) ApplyAlwaysOnTop();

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
            if (_flyoutOpen || _dialogOpen) return; // let open menus and dialogs handle their own keys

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

                case VirtualKey.S:
                    if (!ctrl) return;
                    TakeSnapshot();
                    break;

                case VirtualKey.Home:
                    SeekTo(0);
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
                    else ChangeVolume(5);
                    break;

                case VirtualKey.Down:
                    if (discNavigation) _mp!.Navigate((uint)NavigationMode.Down);
                    else ChangeVolume(-5);
                    break;

                default:
                    return;
            }

            e.Handled = true;
            ShowControls();
        }
    }
}
