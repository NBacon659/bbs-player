using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BbsPlayer
{
    /// <summary>
    /// User settings, stored as JSON in %LOCALAPPDATA%\BaconBitsStudio\BBS Player\settings.json.
    /// </summary>
    internal sealed class AppSettings
    {
        private const int MaxRecentFiles = 10;
        private const int MaxResumeEntries = 100;

        public int Volume { get; set; } = 80;

        public bool AlwaysOnTop { get; set; }

        /// <summary>Most recent first.</summary>
        public List<string> RecentFiles { get; set; } = new List<string>();

        /// <summary>File path to playback position in milliseconds.</summary>
        public Dictionary<string, long> ResumePositions { get; set; } = new Dictionary<string, long>();

        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BaconBitsStudio", "BBS Player", "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        loaded.RecentFiles ??= new List<string>();
                        loaded.ResumePositions ??= new Dictionary<string, long>();
                        loaded.Volume = Math.Clamp(loaded.Volume, 0, 100);
                        return loaded;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // A missing or corrupt settings file just means starting from defaults.
            }

            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Settings are a convenience; never take the player down over them.
            }
        }

        public void AddRecentFile(string path)
        {
            RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            RecentFiles.Insert(0, path);
            if (RecentFiles.Count > MaxRecentFiles)
            {
                RecentFiles.RemoveRange(MaxRecentFiles, RecentFiles.Count - MaxRecentFiles);
            }
        }

        public void SetResumePosition(string path, long positionMs)
        {
            ResumePositions[path] = positionMs;
            while (ResumePositions.Count > MaxResumeEntries)
            {
                ResumePositions.Remove(ResumePositions.Keys.First());
            }
        }
    }
}
