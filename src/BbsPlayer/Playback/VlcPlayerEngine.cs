using System;
using System.Collections.Generic;
using System.Linq;
using BbsPlayer.Core.Playback;
using LibVLCSharp.Shared;
using LibVLCSharp.Shared.Structures;

namespace BbsPlayer.Playback
{
    /// <summary>
    /// <see cref="IPlayerEngine"/> on top of LibVLC. This is the only class in the app that knows
    /// LibVLC exists.
    /// </summary>
    public sealed class VlcPlayerEngine : IPlayerEngine
    {
        private readonly Action<Action> _postToUi;

        private LibVLC? _libvlc;
        private MediaPlayer? _mp;
        private Media? _media;
        private PlaybackState _state = PlaybackState.Stopped;

        /// <param name="postToUi">Runs a delegate on the UI thread. LibVLC raises its events on its own threads.</param>
        public VlcPlayerEngine(Action<Action> postToUi)
        {
            _postToUi = postToUi ?? throw new ArgumentNullException(nameof(postToUi));
        }

        public event EventHandler? Ready;

        public event EventHandler<PlaybackState>? StateChanged;

        public event EventHandler<long>? TimeChanged;

        public event EventHandler<long>? LengthChanged;

        public event EventHandler? EndReached;

        public event EventHandler? ErrorOccurred;

        public bool IsReady => _mp != null;

        public PlaybackState State => _state;

        public long TimeMs => _mp?.Time ?? 0;

        public long LengthMs => _mp?.Length ?? 0;

        public bool IsSeekable => _mp != null && _mp.IsSeekable;

        public int Volume
        {
            get => _mp?.Volume ?? 0;
            set
            {
                if (_mp != null) _mp.Volume = Math.Clamp(value, 0, 100);
            }
        }

        public bool IsMuted
        {
            get => _mp != null && _mp.Mute;
            set
            {
                if (_mp != null) _mp.Mute = value;
            }
        }

        public float Rate
        {
            get => _mp?.Rate ?? 1f;
            set => _mp?.SetRate(value);
        }

        public string? AspectRatio
        {
            get => _mp?.AspectRatio;
            set
            {
                if (_mp != null) _mp.AspectRatio = value;
            }
        }

        public int CurrentTitle => _mp?.Title ?? -1;

        public int CurrentAudioTrack => _mp?.AudioTrack ?? -1;

        public int CurrentSubtitleTrack => _mp?.Spu ?? -1;

        /// <summary>
        /// Creates the LibVLC player. Call once, on the UI thread, when the video surface has been
        /// created and can supply its swap chain options.
        /// </summary>
        public void Initialize(string[] swapChainOptions)
        {
            if (_mp != null) return;

            _libvlc = new LibVLC(enableDebugLogs: false, swapChainOptions);
            _mp = new MediaPlayer(_libvlc);

            // Never call back into the player from inside one of its events: always hop threads first.
            _mp.Playing += (s, e) => _postToUi(() => SetState(PlaybackState.Playing));
            _mp.Paused += (s, e) => _postToUi(() => SetState(PlaybackState.Paused));
            _mp.Stopped += (s, e) => _postToUi(() => SetState(PlaybackState.Stopped));
            _mp.TimeChanged += (s, e) => _postToUi(() => TimeChanged?.Invoke(this, e.Time));
            _mp.LengthChanged += (s, e) => _postToUi(() => LengthChanged?.Invoke(this, e.Length));
            _mp.EndReached += (s, e) => _postToUi(() => EndReached?.Invoke(this, EventArgs.Empty));
            _mp.EncounteredError += (s, e) => _postToUi(() => ErrorOccurred?.Invoke(this, EventArgs.Empty));

            Ready?.Invoke(this, EventArgs.Empty);
        }

        public void Open(MediaSource source)
        {
            if (_mp == null || _libvlc == null) return;

            var media = source.IsDisc
                ? new Media(_libvlc, DiscMrl(source.Path), FromType.FromLocation)
                : new Media(_libvlc, source.Path, FromType.FromPath);

            var previous = _media;
            _media = media;

            _mp.Play(media);
            previous?.Dispose();
        }

        public void Play()
        {
            if (_media != null) _mp?.Play();
        }

        public void Pause() => _mp?.Pause();

        public void Stop() => _mp?.Stop();

        public void Seek(long timeMs)
        {
            if (_mp != null && _mp.IsSeekable) _mp.Time = Math.Max(0, timeMs);
        }

        public void NextChapter() => _mp?.NextChapter();

        public void PreviousChapter() => _mp?.PreviousChapter();

        public void NavigateMenu(MenuDirection direction)
        {
            var mode = direction switch
            {
                MenuDirection.Up => NavigationMode.Up,
                MenuDirection.Down => NavigationMode.Down,
                MenuDirection.Left => NavigationMode.Left,
                MenuDirection.Right => NavigationMode.Right,
                _ => NavigationMode.Activate,
            };

            _mp?.Navigate((uint)mode);
        }

        public void ShowDiscMenu()
        {
            // On a DVD, title 0 is the root menu.
            if (_mp != null) _mp.Title = 0;
        }

        public IReadOnlyList<TrackInfo> GetTitles() => ToTracks(_mp?.TitleDescription, "Title");

        public void SetTitle(int id)
        {
            if (_mp != null) _mp.Title = id;
        }

        public IReadOnlyList<TrackInfo> GetAudioTracks() => ToTracks(_mp?.AudioTrackDescription, "Track");

        public void SetAudioTrack(int id) => _mp?.SetAudioTrack(id);

        public IReadOnlyList<TrackInfo> GetSubtitleTracks() => ToTracks(_mp?.SpuDescription, "Track");

        public void SetSubtitleTrack(int id) => _mp?.SetSpu(id);

        public bool AddSubtitleFile(string path)
        {
            if (_mp == null || _media == null) return false;

            return _mp.AddSlave(MediaSlaveType.Subtitle, new Uri(path).AbsoluteUri, true);
        }

        public bool TakeSnapshot(string filePath)
        {
            if (_mp == null || _media == null) return false;

            // Width and height of 0 keep the video's native size.
            return _mp.TakeSnapshot(0, filePath, 0, 0);
        }

        public void Dispose()
        {
            var mp = _mp;
            _mp = null;

            if (mp != null)
            {
                mp.Stop();
                mp.Dispose();
            }

            _media?.Dispose();
            _media = null;

            _libvlc?.Dispose();
            _libvlc = null;
        }

        private void SetState(PlaybackState state)
        {
            _state = state;
            StateChanged?.Invoke(this, state);
        }

        /// <summary>"E:\" becomes "dvd:///E:/". Going through Uri takes care of escaping spaces and the like.</summary>
        private static string DiscMrl(string discRoot) =>
            "dvd:///" + new Uri(discRoot).AbsoluteUri.Substring("file:///".Length);

        private static IReadOnlyList<TrackInfo> ToTracks(TrackDescription[]? descriptions, string fallbackPrefix)
        {
            if (descriptions == null) return Array.Empty<TrackInfo>();

            return descriptions
                .Select(d => new TrackInfo(d.Id, string.IsNullOrWhiteSpace(d.Name) ? $"{fallbackPrefix} {d.Id}" : d.Name))
                .ToList();
        }
    }
}
