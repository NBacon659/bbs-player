using System;

namespace BbsPlayer.Core.Common
{
    /// <summary>
    /// Path string helpers that treat both '\' and '/' as separators, so the same rules hold
    /// wherever the code runs.
    /// </summary>
    public static class PathText
    {
        private static readonly char[] Separators = { '\\', '/' };

        public static string TrimTrailingSeparators(string path) => path.TrimEnd(Separators);

        /// <summary>The last segment of a path: "C:\Videos\a.mkv" gives "a.mkv", "D:\Rips\Movie\" gives "Movie".</summary>
        public static string LastSegment(string path)
        {
            var trimmed = TrimTrailingSeparators(path);
            var index = trimmed.LastIndexOfAny(Separators);
            return index < 0 ? trimmed : trimmed.Substring(index + 1);
        }

        /// <summary>Everything before the last segment, or null when there is no parent.</summary>
        public static string? Parent(string path)
        {
            var trimmed = TrimTrailingSeparators(path);
            var index = trimmed.LastIndexOfAny(Separators);
            if (index < 0) return null;

            var parent = trimmed.Substring(0, index);
            return IsDriveLetter(parent) ? parent + "\\" : parent;
        }

        /// <summary>True for "E:", "E:\" and "E:/".</summary>
        public static bool IsDriveRoot(string path) => IsDriveLetter(TrimTrailingSeparators(path));

        public static string Join(string folder, string name)
        {
            var separator = folder.Contains('/') && !folder.Contains('\\') ? '/' : '\\';
            return TrimTrailingSeparators(folder) + separator + name;
        }

        public static string Extension(string path)
        {
            var name = LastSegment(path);
            var index = name.LastIndexOf('.');
            return index <= 0 ? string.Empty : name.Substring(index);
        }

        private static bool IsDriveLetter(string text) =>
            text.Length == 2 && char.IsLetter(text[0]) && text[1] == ':';
    }
}
