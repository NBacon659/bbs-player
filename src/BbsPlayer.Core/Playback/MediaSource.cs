using System;
using BbsPlayer.Core.Common;
using BbsPlayer.Core.Services;

namespace BbsPlayer.Core.Playback
{
    public enum MediaKind
    {
        File,
        Disc,
    }

    /// <summary>
    /// Something the player can open. For a disc, <see cref="Path"/> is the disc root: the folder that
    /// contains VIDEO_TS, which for a real disc is the drive root.
    /// </summary>
    public sealed record MediaSource(MediaKind Kind, string Path, string DisplayName)
    {
        private const string VideoTs = "VIDEO_TS";

        public bool IsDisc => Kind == MediaKind.Disc;

        /// <summary>
        /// Works out what a path refers to: a media file, a drive root, or a folder holding a DVD structure.
        /// Returns null when the path is none of those.
        /// </summary>
        /// <param name="forceDisc">Treat the path as a disc without checking (used for AutoPlay).</param>
        public static MediaSource? FromPath(string rawPath, IFileProbe probe, bool forceDisc = false)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return null;

            var path = rawPath.Trim().Trim('"');
            if (path.Length == 2 && PathText.IsDriveRoot(path)) path += "\\"; // "E:" -> "E:\"

            if (forceDisc || LooksLikeDisc(path, probe))
            {
                var root = DiscRoot(path);
                return new MediaSource(MediaKind.Disc, root, DescribeDisc(root, probe));
            }

            if (probe.FileExists(path))
            {
                return new MediaSource(MediaKind.File, path, PathText.LastSegment(path));
            }

            return null;
        }

        private static bool LooksLikeDisc(string path, IFileProbe probe)
        {
            if (!probe.DirectoryExists(path)) return false;

            return IsVideoTsFolder(path) || probe.DirectoryExists(PathText.Join(path, VideoTs));
        }

        private static bool IsVideoTsFolder(string path) =>
            string.Equals(PathText.LastSegment(path), VideoTs, StringComparison.OrdinalIgnoreCase);

        /// <summary>Points at the folder above VIDEO_TS when given the VIDEO_TS folder itself.</summary>
        private static string DiscRoot(string path)
        {
            if (!IsVideoTsFolder(path)) return path;

            return PathText.Parent(path) ?? path;
        }

        private static string DescribeDisc(string root, IFileProbe probe)
        {
            if (!PathText.IsDriveRoot(root)) return PathText.LastSegment(root);

            var letter = PathText.TrimTrailingSeparators(root);
            var label = probe.GetVolumeLabel(root);
            return string.IsNullOrWhiteSpace(label) ? letter : $"{label} ({letter})";
        }
    }
}
