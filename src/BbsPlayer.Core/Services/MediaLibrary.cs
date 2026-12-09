using System;
using System.Collections.Generic;
using System.Linq;

namespace BbsPlayer.Core.Services
{
    /// <summary>What the player remembers about files: the recent list and where each one was left off.</summary>
    public sealed class MediaLibrary
    {
        public const int MaxRecentFiles = 10;
        public const int MaxResumeEntries = 100;

        /// <summary>Positions within this distance of either end are not worth resuming from.</summary>
        public const long ResumeMarginMs = 30_000;

        private readonly AppSettings _settings;

        public MediaLibrary(ISettingsStore store)
        {
            _settings = store.Settings;
        }

        public IReadOnlyList<string> RecentFiles => _settings.RecentFiles;

        public void AddRecent(string path)
        {
            _settings.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            _settings.RecentFiles.Insert(0, path);

            if (_settings.RecentFiles.Count > MaxRecentFiles)
            {
                _settings.RecentFiles.RemoveRange(MaxRecentFiles, _settings.RecentFiles.Count - MaxRecentFiles);
            }
        }

        public void ClearRecent() => _settings.RecentFiles.Clear();

        /// <summary>Where to resume a file from, or 0 to start at the beginning.</summary>
        public long GetResumePosition(string path) =>
            _settings.ResumePositions.TryGetValue(path, out var position) ? position : 0;

        /// <summary>
        /// Remembers a position if it is worth coming back to; forgets the file if it is near the
        /// start or the end.
        /// </summary>
        public void RecordPosition(string path, long timeMs, long lengthMs)
        {
            var worthResuming = timeMs > ResumeMarginMs && lengthMs > 0 && timeMs < lengthMs - ResumeMarginMs;
            if (!worthResuming)
            {
                Forget(path);
                return;
            }

            _settings.ResumePositions[path] = timeMs;

            while (_settings.ResumePositions.Count > MaxResumeEntries)
            {
                // Drop an entry other than the one just written.
                var victim = _settings.ResumePositions.Keys.First(k => k != path);
                _settings.ResumePositions.Remove(victim);
            }
        }

        public void Forget(string path) => _settings.ResumePositions.Remove(path);
    }
}
