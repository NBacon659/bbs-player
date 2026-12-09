namespace BbsPlayer.Skins.Common
{
    /// <summary>Segoe Fluent Icons glyphs shared by skins.</summary>
    public static class Glyphs
    {
        public const string Play = "";
        public const string Pause = "";
        public const string Volume = "";
        public const string Mute = "";
        public const string Fullscreen = "";
        public const string ExitFullscreen = "";

        public static string PlayPause(bool isPlaying) => isPlaying ? Pause : Play;

        public static string VolumeOrMute(bool isMuted) => isMuted ? Mute : Volume;

        public static string FullscreenToggle(bool isFullscreen) => isFullscreen ? ExitFullscreen : Fullscreen;
    }
}
