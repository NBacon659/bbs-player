using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using BbsPlayer.Core.Common;
using BbsPlayer.Core.Mvvm;
using BbsPlayer.Core.Playback;
using BbsPlayer.Core.Services;

namespace BbsPlayer.Core.ViewModels
{
    /// <summary>A short notice for the user, such as "Snapshot saved" or a playback error.</summary>
    public sealed record UserMessage(string Text, bool IsError);

    /// <summary>
    /// The player as a skin sees it: bindable state plus commands. Skins talk to this and nothing else;
    /// it talks to the engine and the library.
    /// </summary>
    public sealed class PlayerViewModel : ObservableObject
    {
        public static readonly IReadOnlyList<float> SpeedOptions = new[] { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f };

        public static readonly IReadOnlyList<string> SubtitleExtensions = new[] { ".srt", ".ass", ".ssa", ".sub", ".vtt" };

        private static readonly IReadOnlyList<string> AnyFile = new[] { "*" };

        private readonly IPlayerEngine _engine;
        private readonly MediaLibrary _library;
        private readonly ISettingsStore _settings;
        private readonly IFilePicker _filePicker;
        private readonly IDiscDrives _discDrives;
        private readonly IFileProbe _probe;
        private readonly string _snapshotFolder;

        private MediaSource? _current;
        private long _pendingResumeMs;
        private bool _isSeeking;
        private string[] _startupArgs = Array.Empty<string>();

        private PlaybackState _state = PlaybackState.Stopped;
        private string _nowPlaying = string.Empty;
        private double _positionMs;
        private double _lengthMs = 1;
        private string _positionText = TimeFormat.Clock(0);
        private string _lengthText = TimeFormat.Clock(0);
        private double _volume;
        private bool _isMuted;

        public PlayerViewModel(
            IPlayerEngine engine,
            MediaLibrary library,
            ISettingsStore settings,
            IFilePicker filePicker,
            IDiscDrives discDrives,
            IFileProbe probe,
            string snapshotFolder)
        {
            _engine = engine;
            _library = library;
            _settings = settings;
            _filePicker = filePicker;
            _discDrives = discDrives;
            _probe = probe;
            _snapshotFolder = snapshotFolder;

            _volume = Math.Clamp(settings.Settings.Volume, 0, 100);

            _engine.Ready += (s, e) => OnEngineReady();
            _engine.StateChanged += (s, state) => OnStateChanged(state);
            _engine.TimeChanged += (s, time) => OnTimeChanged(time);
            _engine.LengthChanged += (s, length) => OnLengthChanged(length);
            _engine.EndReached += (s, e) => OnEndReached();
            _engine.ErrorOccurred += (s, e) =>
                RaiseError("That couldn't be played. If it's a disc, check that it's inserted and readable.");

            PlayPauseCommand = new RelayCommand(TogglePlayPause);
            StopCommand = new RelayCommand(Stop);
            NextChapterCommand = new RelayCommand(() => _engine.NextChapter());
            PreviousChapterCommand = new RelayCommand(() => _engine.PreviousChapter());
            ToggleMuteCommand = new RelayCommand(() => IsMuted = !IsMuted);
            OpenFileCommand = new RelayCommand(() => _ = OpenFileAsync());
            PlayFirstDiscCommand = new RelayCommand(PlayFirstDisc);
            AddSubtitleCommand = new RelayCommand(() => _ = AddSubtitleAsync());
            TakeSnapshotCommand = new RelayCommand(TakeSnapshot);
        }

        /// <summary>Raised when there is something to tell the user. The shell decides how to show it.</summary>
        public event EventHandler<UserMessage>? MessageRaised;

        // ------------------------------------------------------------ commands

        public ICommand PlayPauseCommand { get; }

        public ICommand StopCommand { get; }

        public ICommand NextChapterCommand { get; }

        public ICommand PreviousChapterCommand { get; }

        public ICommand ToggleMuteCommand { get; }

        public ICommand OpenFileCommand { get; }

        public ICommand PlayFirstDiscCommand { get; }

        public ICommand AddSubtitleCommand { get; }

        public ICommand TakeSnapshotCommand { get; }

        // ------------------------------------------------------------ bindable state

        public PlaybackState State
        {
            get => _state;
            private set
            {
                if (!SetProperty(ref _state, value)) return;

                OnPropertyChanged(nameof(IsPlaying));
                OnPropertyChanged(nameof(IsStopped));
            }
        }

        public bool IsPlaying => _state == PlaybackState.Playing;

        /// <summary>True when nothing is on screen: before anything is opened, and after stop.</summary>
        public bool IsStopped => _state == PlaybackState.Stopped;

        /// <summary>True once something has been opened, even if it has since been stopped.</summary>
        public bool HasMedia => _current != null;

        /// <summary>True while a disc is the current media. Arrow keys drive its menu.</summary>
        public bool IsDisc => _current?.IsDisc == true;

        /// <summary>Name of the current media, or empty.</summary>
        public string NowPlaying
        {
            get => _nowPlaying;
            private set => SetProperty(ref _nowPlaying, value);
        }

        /// <summary>Current position in milliseconds. Held still while the user drags the seek bar.</summary>
        public double PositionMs
        {
            get => _positionMs;
            private set => SetProperty(ref _positionMs, value);
        }

        /// <summary>Length in milliseconds, never less than 1 so it is always a valid slider maximum.</summary>
        public double LengthMs
        {
            get => _lengthMs;
            private set => SetProperty(ref _lengthMs, value);
        }

        public string PositionText
        {
            get => _positionText;
            private set => SetProperty(ref _positionText, value);
        }

        public string LengthText
        {
            get => _lengthText;
            private set => SetProperty(ref _lengthText, value);
        }

        /// <summary>0 to 100.</summary>
        public double Volume
        {
            get => _volume;
            set
            {
                var clamped = Math.Clamp(value, 0, 100);
                if (!SetProperty(ref _volume, clamped)) return;

                _engine.Volume = (int)clamped;
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            set
            {
                if (!SetProperty(ref _isMuted, value)) return;

                _engine.IsMuted = value;
            }
        }

        public bool IsSeeking => _isSeeking;

        public IReadOnlyList<string> RecentFiles => _library.RecentFiles;

        // ------------------------------------------------------------ opening media

        /// <summary>
        /// Command-line arguments to act on once the engine is ready:
        /// a file path (file associations), or "--disc E:\" (AutoPlay).
        /// </summary>
        public void SetStartupArguments(string[] args)
        {
            _startupArgs = args ?? Array.Empty<string>();
            if (_engine.IsReady) OnEngineReady();
        }

        /// <summary>Opens a media file, a drive root, or a folder containing VIDEO_TS.</summary>
        public void OpenPath(string path, bool forceDisc = false)
        {
            var source = MediaSource.FromPath(path, _probe, forceDisc);
            if (source == null)
            {
                RaiseError($"Couldn't open \"{path.Trim().Trim('"')}\".");
                return;
            }

            Open(source);
        }

        /// <summary>Opens a dropped file. A subtitle file dropped on playing media is attached instead.</summary>
        public void OpenDropped(string path)
        {
            var isSubtitle = SubtitleExtensions.Contains(PathText.Extension(path), StringComparer.OrdinalIgnoreCase);
            if (HasMedia && isSubtitle)
            {
                AddSubtitleFile(path);
                return;
            }

            OpenPath(path);
        }

        public void Open(MediaSource source)
        {
            if (!_engine.IsReady) return;

            // Remember where the previous file was before replacing it.
            RecordResumePosition();

            _current = source;
            _pendingResumeMs = 0;

            if (!source.IsDisc)
            {
                _pendingResumeMs = _library.GetResumePosition(source.Path);
                _library.AddRecent(source.Path);
            }

            _settings.Save();

            NowPlaying = source.DisplayName;
            OnPropertyChanged(nameof(HasMedia));
            OnPropertyChanged(nameof(IsDisc));
            OnPropertyChanged(nameof(RecentFiles));

            _engine.Open(source);
        }

        public IReadOnlyList<DiscDrive> GetDiscDrives() => _discDrives.GetDrives();

        public void ClearRecentFiles()
        {
            _library.ClearRecent();
            _settings.Save();
            OnPropertyChanged(nameof(RecentFiles));
        }

        private async Task OpenFileAsync()
        {
            var path = await _filePicker.PickFileAsync(AnyFile);
            if (path != null) OpenPath(path);
        }

        private void PlayFirstDisc()
        {
            var drive = _discDrives.GetDrives().FirstOrDefault(d => d.IsReady);
            if (drive == null)
            {
                RaiseError("No disc found. Insert a DVD and try again.");
                return;
            }

            OpenPath(drive.Root, forceDisc: true);
        }

        private void OnEngineReady()
        {
            // The engine ignores volume set before it exists.
            _engine.Volume = (int)_volume;

            var args = _startupArgs;
            _startupArgs = Array.Empty<string>();
            if (args.Length == 0) return;

            if (string.Equals(args[0], "--disc", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Length > 1) OpenPath(args[1], forceDisc: true);
                return;
            }

            OpenPath(args[0]);
        }

        // ------------------------------------------------------------ transport

        public void TogglePlayPause()
        {
            if (!HasMedia) return;

            if (IsPlaying) _engine.Pause();
            else _engine.Play();
        }

        public void Stop()
        {
            RecordResumePosition();
            _settings.Save();
            _engine.Stop();
        }

        public void SeekTo(long timeMs)
        {
            if (!_engine.IsSeekable) return;

            _engine.Seek(Math.Max(0, timeMs));
        }

        public void SeekBy(long deltaMs) => SeekTo(_engine.TimeMs + deltaMs);

        /// <summary>The user grabbed the seek bar: stop moving it from playback until they let go.</summary>
        public void BeginSeek() => _isSeeking = true;

        /// <summary>The user is dragging: show where they would land without seeking yet.</summary>
        public void PreviewSeek(long timeMs) => PositionText = TimeFormat.Clock(timeMs);

        /// <summary>The user released the seek bar.</summary>
        public void EndSeek(long timeMs)
        {
            if (!_isSeeking) return;

            _isSeeking = false;
            SeekTo(timeMs);
        }

        public void ChangeVolume(int delta) => Volume = _volume + delta;

        /// <summary>Sends a direction to the disc menu. Returns false when no disc is playing.</summary>
        public bool NavigateMenu(MenuDirection direction)
        {
            if (!IsDisc) return false;

            _engine.NavigateMenu(direction);
            return true;
        }

        public void ShowDiscMenu()
        {
            if (IsDisc) _engine.ShowDiscMenu();
        }

        // ------------------------------------------------------------ tracks and picture

        public IReadOnlyList<TrackInfo> GetTitles() => _engine.GetTitles();

        public int CurrentTitle => _engine.CurrentTitle;

        public void SelectTitle(int id) => _engine.SetTitle(id);

        public IReadOnlyList<TrackInfo> GetAudioTracks() => _engine.GetAudioTracks();

        public int CurrentAudioTrack => _engine.CurrentAudioTrack;

        public void SelectAudioTrack(int id) => _engine.SetAudioTrack(id);

        public IReadOnlyList<TrackInfo> GetSubtitleTracks() => _engine.GetSubtitleTracks();

        public int CurrentSubtitleTrack => _engine.CurrentSubtitleTrack;

        public void SelectSubtitleTrack(int id) => _engine.SetSubtitleTrack(id);

        public float Speed
        {
            get => _engine.Rate;
            set
            {
                _engine.Rate = value;
                OnPropertyChanged();
            }
        }

        public string? AspectRatio
        {
            get => _engine.AspectRatio;
            set
            {
                _engine.AspectRatio = value;
                OnPropertyChanged();
            }
        }

        public void AddSubtitleFile(string path)
        {
            if (!HasMedia) return;

            if (_engine.AddSubtitleFile(path)) RaiseInfo($"Subtitles added: {PathText.LastSegment(path)}");
            else RaiseError("That subtitle file couldn't be loaded.");
        }

        private async Task AddSubtitleAsync()
        {
            if (!HasMedia) return;

            var path = await _filePicker.PickFileAsync(SubtitleExtensions);
            if (path != null) AddSubtitleFile(path);
        }

        public void TakeSnapshot()
        {
            if (!HasMedia) return;

            try
            {
                Directory.CreateDirectory(_snapshotFolder);
                var file = Path.Combine(_snapshotFolder, $"snapshot-{DateTime.Now:yyyyMMdd-HHmmss}.png");

                if (_engine.TakeSnapshot(file)) RaiseInfo($"Snapshot saved to {file}");
                else RaiseError("The snapshot couldn't be taken.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                RaiseError("The snapshot couldn't be saved to your Pictures folder.");
            }
        }

        // ------------------------------------------------------------ lifetime

        /// <summary>Call when the app is closing: saves the resume position and settings.</summary>
        public void Shutdown()
        {
            RecordResumePosition();
            _settings.Settings.Volume = (int)_volume;
            _settings.Save();
        }

        // ------------------------------------------------------------ engine events

        private void OnStateChanged(PlaybackState state)
        {
            State = state;

            if (state == PlaybackState.Playing)
            {
                // LibVLC ignores volume changes made before audio output exists, so re-apply here.
                _engine.Volume = (int)_volume;

                if (_pendingResumeMs > 0)
                {
                    var resumeAt = _pendingResumeMs;
                    _pendingResumeMs = 0;

                    _engine.Seek(resumeAt);
                    RaiseInfo($"Resumed from {TimeFormat.Clock(resumeAt)}. Press Home to start over.");
                }
            }
            else if (state == PlaybackState.Stopped)
            {
                _isSeeking = false;
                PositionMs = 0;
                PositionText = TimeFormat.Clock(0);
            }
        }

        private void OnTimeChanged(long timeMs)
        {
            if (_isSeeking) return;

            PositionMs = timeMs;
            PositionText = TimeFormat.Clock(timeMs);
        }

        private void OnLengthChanged(long lengthMs)
        {
            LengthMs = Math.Max(1, lengthMs);
            LengthText = TimeFormat.Clock(lengthMs);
        }

        private void OnEndReached()
        {
            // Finished: nothing to resume next time.
            if (_current != null && !_current.IsDisc)
            {
                _library.Forget(_current.Path);
                _settings.Save();
            }

            _engine.Stop();
        }

        /// <summary>Stores the current file's position so it can be resumed later. Files only, not discs.</summary>
        private void RecordResumePosition()
        {
            if (_current == null || _current.IsDisc) return;
            if (_engine.State == PlaybackState.Stopped) return; // Position is gone once stopped.

            _library.RecordPosition(_current.Path, _engine.TimeMs, _engine.LengthMs);
        }

        private void RaiseInfo(string text) => MessageRaised?.Invoke(this, new UserMessage(text, false));

        private void RaiseError(string text) => MessageRaised?.Invoke(this, new UserMessage(text, true));
    }
}
