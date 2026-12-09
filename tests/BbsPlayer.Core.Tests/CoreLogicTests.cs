using System;
using System.IO;
using BbsPlayer.Core.Common;
using BbsPlayer.Core.Playback;
using BbsPlayer.Core.Services;
using Xunit;

namespace BbsPlayer.Core.Tests
{
    public class TimeFormatTests
    {
        [Theory]
        [InlineData(0, "0:00")]
        [InlineData(-500, "0:00")]
        [InlineData(59_999, "0:59")]
        [InlineData(61_000, "1:01")]
        [InlineData(3_600_000, "1:00:00")]
        [InlineData(5_025_000, "1:23:45")]
        public void Clock_formats_milliseconds(long ms, string expected)
        {
            Assert.Equal(expected, TimeFormat.Clock(ms));
        }
    }

    public class PathTextTests
    {
        [Theory]
        [InlineData(@"C:\Videos\movie.mkv", "movie.mkv")]
        [InlineData(@"D:\Rips\Movie\", "Movie")]
        [InlineData("C:/Videos/movie.mkv", "movie.mkv")]
        [InlineData("movie.mkv", "movie.mkv")]
        public void LastSegment_handles_both_separators(string path, string expected)
        {
            Assert.Equal(expected, PathText.LastSegment(path));
        }

        [Theory]
        [InlineData("E:", true)]
        [InlineData(@"E:\", true)]
        [InlineData("E:/", true)]
        [InlineData(@"E:\VIDEO_TS", false)]
        [InlineData("", false)]
        public void IsDriveRoot(string path, bool expected)
        {
            Assert.Equal(expected, PathText.IsDriveRoot(path));
        }

        [Fact]
        public void Parent_of_a_folder_on_a_drive_keeps_the_root_slash()
        {
            Assert.Equal(@"E:\", PathText.Parent(@"E:\VIDEO_TS"));
            Assert.Equal(@"D:\Rips\Movie", PathText.Parent(@"D:\Rips\Movie\VIDEO_TS\"));
            Assert.Null(PathText.Parent("movie.mkv"));
        }

        [Theory]
        [InlineData(@"C:\a\movie.MKV", ".MKV")]
        [InlineData(@"C:\a.b\movie", "")]
        [InlineData("subs.en.srt", ".srt")]
        public void Extension(string path, string expected)
        {
            Assert.Equal(expected, PathText.Extension(path));
        }
    }

    public class MediaSourceTests
    {
        [Fact]
        public void A_file_is_a_file()
        {
            var probe = new FakeFileProbe().File(@"C:\Videos\movie.mkv");

            var source = MediaSource.FromPath(@"C:\Videos\movie.mkv", probe);

            Assert.NotNull(source);
            Assert.Equal(MediaKind.File, source!.Kind);
            Assert.Equal("movie.mkv", source.DisplayName);
        }

        [Fact]
        public void Quotes_and_whitespace_are_stripped()
        {
            var probe = new FakeFileProbe().File(@"C:\Videos\my movie.mkv");

            var source = MediaSource.FromPath("  \"C:\\Videos\\my movie.mkv\" ", probe);

            Assert.Equal(@"C:\Videos\my movie.mkv", source!.Path);
        }

        [Fact]
        public void A_drive_with_VIDEO_TS_is_a_disc_named_by_its_label()
        {
            var probe = new FakeFileProbe().Folder(@"E:\").Folder(@"E:\VIDEO_TS").Label(@"E:\", "TWILIGHT_ZONE");

            var source = MediaSource.FromPath(@"E:\", probe);

            Assert.Equal(MediaKind.Disc, source!.Kind);
            Assert.Equal(@"E:\", source.Path);
            Assert.Equal("TWILIGHT_ZONE (E:)", source.DisplayName);
        }

        [Fact]
        public void A_bare_drive_letter_is_completed()
        {
            var probe = new FakeFileProbe().Folder(@"E:\").Folder(@"E:\VIDEO_TS");

            var source = MediaSource.FromPath("E:", probe);

            Assert.Equal(@"E:\", source!.Path);
            Assert.Equal("E:", source.DisplayName);
        }

        [Fact]
        public void The_VIDEO_TS_folder_itself_resolves_to_its_parent()
        {
            var probe = new FakeFileProbe().Folder(@"D:\Rips\Movie").Folder(@"D:\Rips\Movie\VIDEO_TS");

            var source = MediaSource.FromPath(@"D:\Rips\Movie\VIDEO_TS", probe);

            Assert.Equal(MediaKind.Disc, source!.Kind);
            Assert.Equal(@"D:\Rips\Movie", source.Path);
            Assert.Equal("Movie", source.DisplayName);
        }

        [Fact]
        public void ForceDisc_skips_the_checks()
        {
            var source = MediaSource.FromPath(@"E:\", new FakeFileProbe(), forceDisc: true);

            Assert.Equal(MediaKind.Disc, source!.Kind);
        }

        [Fact]
        public void An_ordinary_folder_or_a_missing_path_is_nothing()
        {
            var probe = new FakeFileProbe().Folder(@"C:\Videos");

            Assert.Null(MediaSource.FromPath(@"C:\Videos", probe));
            Assert.Null(MediaSource.FromPath(@"C:\nope.mkv", probe));
            Assert.Null(MediaSource.FromPath("   ", probe));
        }
    }

    public class MediaLibraryTests
    {
        private const long Hour = 3_600_000;

        [Fact]
        public void Recent_files_are_most_recent_first_without_duplicates()
        {
            var library = new MediaLibrary(new FakeSettingsStore());

            library.AddRecent(@"C:\a.mkv");
            library.AddRecent(@"C:\b.mkv");
            library.AddRecent(@"c:\A.MKV");

            Assert.Equal(new[] { @"c:\A.MKV", @"C:\b.mkv" }, library.RecentFiles);
        }

        [Fact]
        public void Recent_files_are_capped()
        {
            var library = new MediaLibrary(new FakeSettingsStore());

            for (var i = 0; i < MediaLibrary.MaxRecentFiles + 5; i++) library.AddRecent($@"C:\{i}.mkv");

            Assert.Equal(MediaLibrary.MaxRecentFiles, library.RecentFiles.Count);
            Assert.Equal($@"C:\{MediaLibrary.MaxRecentFiles + 4}.mkv", library.RecentFiles[0]);
        }

        [Fact]
        public void A_position_in_the_middle_is_remembered()
        {
            var library = new MediaLibrary(new FakeSettingsStore());

            library.RecordPosition(@"C:\a.mkv", 600_000, Hour);

            Assert.Equal(600_000, library.GetResumePosition(@"C:\a.mkv"));
        }

        [Theory]
        [InlineData(10_000)]            // barely started
        [InlineData(Hour - 10_000)]     // nearly finished
        public void Positions_near_either_end_are_forgotten(long timeMs)
        {
            var library = new MediaLibrary(new FakeSettingsStore());
            library.RecordPosition(@"C:\a.mkv", 600_000, Hour);

            library.RecordPosition(@"C:\a.mkv", timeMs, Hour);

            Assert.Equal(0, library.GetResumePosition(@"C:\a.mkv"));
        }

        [Fact]
        public void An_unknown_length_is_not_remembered()
        {
            var library = new MediaLibrary(new FakeSettingsStore());

            library.RecordPosition(@"C:\a.mkv", 600_000, 0);

            Assert.Equal(0, library.GetResumePosition(@"C:\a.mkv"));
        }

        [Fact]
        public void Resume_entries_are_capped_and_keep_the_newest()
        {
            var library = new MediaLibrary(new FakeSettingsStore());

            for (var i = 0; i <= MediaLibrary.MaxResumeEntries; i++) library.RecordPosition($@"C:\{i}.mkv", 600_000, Hour);

            Assert.Equal(600_000, library.GetResumePosition($@"C:\{MediaLibrary.MaxResumeEntries}.mkv"));
        }
    }

    public class JsonSettingsStoreTests
    {
        [Fact]
        public void Settings_survive_a_save_and_reload()
        {
            var path = Path.Combine(Path.GetTempPath(), "bbs-player-tests", Guid.NewGuid().ToString("N"), "settings.json");
            try
            {
                var store = new JsonSettingsStore(path);
                store.Settings.Volume = 35;
                store.Settings.AlwaysOnTop = true;
                store.Settings.RecentFiles.Add(@"C:\a.mkv");
                store.Settings.ResumePositions[@"C:\a.mkv"] = 1234;
                store.Settings.Skin = "logo";
                store.Settings.SkinOptions["logo.size"] = "840";
                store.Save();

                var reloaded = new JsonSettingsStore(path).Settings;

                Assert.Equal(35, reloaded.Volume);
                Assert.True(reloaded.AlwaysOnTop);
                Assert.Equal(new[] { @"C:\a.mkv" }, reloaded.RecentFiles);
                Assert.Equal(1234, reloaded.ResumePositions[@"C:\a.mkv"]);
                Assert.Equal("logo", reloaded.Skin);
                Assert.Equal("840", reloaded.SkinOptions["logo.size"]);
            }
            finally
            {
                var folder = Path.GetDirectoryName(path)!;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void A_corrupt_file_falls_back_to_defaults()
        {
            var path = Path.Combine(Path.GetTempPath(), "bbs-player-tests", Guid.NewGuid().ToString("N"), "settings.json");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "{ not json");

                var settings = new JsonSettingsStore(path).Settings;

                Assert.Equal(80, settings.Volume);
                Assert.Empty(settings.RecentFiles);
            }
            finally
            {
                var folder = Path.GetDirectoryName(path)!;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void An_out_of_range_volume_is_clamped()
        {
            var path = Path.Combine(Path.GetTempPath(), "bbs-player-tests", Guid.NewGuid().ToString("N"), "settings.json");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "{ \"Volume\": 250 }");

                Assert.Equal(100, new JsonSettingsStore(path).Settings.Volume);
            }
            finally
            {
                var folder = Path.GetDirectoryName(path)!;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
