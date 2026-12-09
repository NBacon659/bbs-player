using System;
using System.Collections.Generic;

namespace BbsPlayer.Core.Playback
{
    public enum PlaybackState
    {
        Stopped,
        Playing,
        Paused,
    }

    /// <summary>Directions for driving a disc menu.</summary>
    public enum MenuDirection
    {
        Up,
        Down,
        Left,
        Right,
        Activate,
    }

    /// <summary>A selectable title, audio track or subtitle track.</summary>
    public sealed record TrackInfo(int Id, string Name);

    /// <summary>
    /// The playback engine as the rest of the app sees it. The only implementation today wraps LibVLC,
    /// but nothing outside that class knows it.
    ///
    /// Contract: every event is raised on the UI thread.
    /// </summary>
    public interface IPlayerEngine : IDisposable
    {
        /// <summary>False until the video surface exists. Calls made before then are ignored.</summary>
        bool IsReady { get; }

        PlaybackState State { get; }

        long TimeMs { get; }

        long LengthMs { get; }

        bool IsSeekable { get; }

        /// <summary>0 to 100.</summary>
        int Volume { get; set; }

        bool IsMuted { get; set; }

        /// <summary>1.0 is normal speed.</summary>
        float Rate { get; set; }

        /// <summary>"16:9", "4:3" and so on; null for the video's own aspect ratio.</summary>
        string? AspectRatio { get; set; }

        int CurrentTitle { get; }

        int CurrentAudioTrack { get; }

        int CurrentSubtitleTrack { get; }

        event EventHandler? Ready;

        event EventHandler<PlaybackState>? StateChanged;

        event EventHandler<long>? TimeChanged;

        event EventHandler<long>? LengthChanged;

        /// <summary>Playback ran to the end of the media.</summary>
        event EventHandler? EndReached;

        event EventHandler? ErrorOccurred;

        void Open(MediaSource source);

        /// <summary>Resumes when paused; restarts the current media when stopped.</summary>
        void Play();

        void Pause();

        void Stop();

        void Seek(long timeMs);

        void NextChapter();

        void PreviousChapter();

        void NavigateMenu(MenuDirection direction);

        void ShowDiscMenu();

        IReadOnlyList<TrackInfo> GetTitles();

        void SetTitle(int id);

        IReadOnlyList<TrackInfo> GetAudioTracks();

        void SetAudioTrack(int id);

        IReadOnlyList<TrackInfo> GetSubtitleTracks();

        void SetSubtitleTrack(int id);

        bool AddSubtitleFile(string path);

        /// <summary>Saves the current frame as an image at its native size.</summary>
        bool TakeSnapshot(string filePath);
    }
}
