using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BbsPlayer.Core.Playback;
using BbsPlayer.Core.Services;

namespace BbsPlayer.Core.Tests
{
    /// <summary>A file system made of two sets of paths. Slashes are treated as the same thing.</summary>
    internal sealed class FakeFileProbe : IFileProbe
    {
        private readonly HashSet<string> _files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public FakeFileProbe File(string path)
        {
            _files.Add(Normalize(path));
            return this;
        }

        public FakeFileProbe Folder(string path)
        {
            _folders.Add(Normalize(path));
            return this;
        }

        public FakeFileProbe Label(string root, string label)
        {
            _labels[Normalize(root)] = label;
            return this;
        }

        public bool FileExists(string path) => _files.Contains(Normalize(path));

        public bool DirectoryExists(string path) => _folders.Contains(Normalize(path));

        public string? GetVolumeLabel(string driveRoot) =>
            _labels.TryGetValue(Normalize(driveRoot), out var label) ? label : null;

        private static string Normalize(string path) => path.Replace('/', '\\').TrimEnd('\\');
    }

    internal sealed class FakeSettingsStore : ISettingsStore
    {
        public AppSettings Settings { get; } = new AppSettings();

        public int SaveCount { get; private set; }

        public void Save() => SaveCount++;
    }

    internal sealed class FakeFilePicker : IFilePicker
    {
        public string? Result { get; set; }

        public IReadOnlyList<string>? LastExtensions { get; private set; }

        public Task<string?> PickFileAsync(IReadOnlyList<string> extensions)
        {
            LastExtensions = extensions;
            return Task.FromResult(Result);
        }
    }

    internal sealed class FakeDiscDrives : IDiscDrives
    {
        public List<DiscDrive> Drives { get; } = new List<DiscDrive>();

        public IReadOnlyList<DiscDrive> GetDrives() => Drives;
    }

    /// <summary>An engine that records what it was asked to do and lets tests raise its events.</summary>
    internal sealed class FakeEngine : IPlayerEngine
    {
        public List<string> Calls { get; } = new List<string>();

        public bool IsReady { get; set; } = true;

        public PlaybackState State { get; private set; } = PlaybackState.Stopped;

        public long TimeMs { get; set; }

        public long LengthMs { get; set; }

        public bool IsSeekable { get; set; } = true;

        public int Volume { get; set; }

        public bool IsMuted { get; set; }

        public float Rate { get; set; } = 1f;

        public string? AspectRatio { get; set; }

        public int CurrentTitle { get; set; }

        public int CurrentAudioTrack { get; set; }

        public int CurrentSubtitleTrack { get; set; }

        public MediaSource? Opened { get; private set; }

        public long? LastSeek { get; private set; }

        public bool SubtitleResult { get; set; } = true;

        public bool SnapshotResult { get; set; } = true;

        public event EventHandler? Ready;

        public event EventHandler<PlaybackState>? StateChanged;

        public event EventHandler<long>? TimeChanged;

        public event EventHandler<long>? LengthChanged;

        public event EventHandler? EndReached;

        public event EventHandler? ErrorOccurred;

        public void RaiseReady() => Ready?.Invoke(this, EventArgs.Empty);

        public void RaiseState(PlaybackState state)
        {
            State = state;
            StateChanged?.Invoke(this, state);
        }

        public void RaiseTime(long timeMs)
        {
            TimeMs = timeMs;
            TimeChanged?.Invoke(this, timeMs);
        }

        public void RaiseLength(long lengthMs)
        {
            LengthMs = lengthMs;
            LengthChanged?.Invoke(this, lengthMs);
        }

        public void RaiseEnd() => EndReached?.Invoke(this, EventArgs.Empty);

        public void RaiseError() => ErrorOccurred?.Invoke(this, EventArgs.Empty);

        public void Open(MediaSource source)
        {
            Opened = source;
            Calls.Add("Open");
        }

        public void Play() => Calls.Add("Play");

        public void Pause() => Calls.Add("Pause");

        public void Stop()
        {
            Calls.Add("Stop");
            RaiseState(PlaybackState.Stopped);
        }

        public void Seek(long timeMs)
        {
            LastSeek = timeMs;
            Calls.Add("Seek");
        }

        public void NextChapter() => Calls.Add("NextChapter");

        public void PreviousChapter() => Calls.Add("PreviousChapter");

        public void NavigateMenu(MenuDirection direction) => Calls.Add("Navigate:" + direction);

        public void ShowDiscMenu() => Calls.Add("ShowDiscMenu");

        public IReadOnlyList<TrackInfo> GetTitles() => Array.Empty<TrackInfo>();

        public void SetTitle(int id) => CurrentTitle = id;

        public IReadOnlyList<TrackInfo> GetAudioTracks() => Array.Empty<TrackInfo>();

        public void SetAudioTrack(int id) => CurrentAudioTrack = id;

        public IReadOnlyList<TrackInfo> GetSubtitleTracks() => Array.Empty<TrackInfo>();

        public void SetSubtitleTrack(int id) => CurrentSubtitleTrack = id;

        public bool AddSubtitleFile(string path)
        {
            Calls.Add("AddSubtitle");
            return SubtitleResult;
        }

        public bool TakeSnapshot(string filePath)
        {
            Calls.Add("Snapshot");
            return SnapshotResult;
        }

        public void Dispose()
        {
        }
    }
}
