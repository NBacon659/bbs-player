using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace BbsPlayer.Core.Services
{
    /// <summary>User settings as stored on disk.</summary>
    public sealed class AppSettings
    {
        public int Volume { get; set; } = 80;

        public bool AlwaysOnTop { get; set; }

        /// <summary>Id of the selected skin. An id the app does not know falls back to its default skin.</summary>
        public string Skin { get; set; } = "default";

        /// <summary>Options that belong to individual skins, keyed "skinId.option".</summary>
        public Dictionary<string, string> SkinOptions { get; set; } = new Dictionary<string, string>();

        /// <summary>Most recent first.</summary>
        public List<string> RecentFiles { get; set; } = new List<string>();

        /// <summary>File path to playback position in milliseconds.</summary>
        public Dictionary<string, long> ResumePositions { get; set; } = new Dictionary<string, long>();
    }

    /// <summary>Loads and saves <see cref="AppSettings"/> as JSON.</summary>
    public sealed class JsonSettingsStore : ISettingsStore
    {
        private readonly string _filePath;

        public JsonSettingsStore(string filePath)
        {
            _filePath = filePath;
            Settings = Load(filePath);
        }

        public AppSettings Settings { get; }

        /// <summary>%LOCALAPPDATA%\BaconBitsStudio\BBS Player\settings.json</summary>
        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BaconBitsStudio", "BBS Player", "settings.json");

        public void Save()
        {
            try
            {
                var folder = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                var json = JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Settings are a convenience; never take the player down over them.
            }
        }

        private static AppSettings Load(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath));
                    if (loaded != null)
                    {
                        loaded.RecentFiles ??= new List<string>();
                        loaded.ResumePositions ??= new Dictionary<string, long>();
                        loaded.Skin ??= "default";
                        loaded.SkinOptions ??= new Dictionary<string, string>();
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
    }
}
