using System.Collections.Generic;
using BbsPlayer.Core.Playback;
using BbsPlayer.Core.Services;
using BbsPlayer.Core.ViewModels;
using Xunit;

namespace BbsPlayer.Core.Tests
{
    public class PlayerViewModelTests
    {
        private const string Movie = @"C:\Videos\movie.mkv";
        private const long Hour = 3_600_000;

        private readonly FakeEngine _engine = new FakeEngine();
        private readonly FakeSettingsStore _settings = new FakeSettingsStore();
        private readonly FakeFilePicker _picker = new FakeFilePicker();
        private readonly FakeDiscDrives _drives = new FakeDiscDrives();
        private readonly FakeFileProbe _probe = new FakeFileProbe()
            .File(Movie)
            .File(@"C:\Videos\other.mkv")
            .Folder(@"E:\").Folder(@"E:\VIDEO_TS");
        private readonly List<UserMessage> _messages = new List<UserMessage>();

        private PlayerViewModel Create()
        {
            var vm = new PlayerViewModel(_engine, new MediaLibrary(_settings), _settings, _picker, _drives, _probe,
                snapshotFolder: System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbs-player-tests", "snapshots"));
            vm.MessageRaised += (s, m) => _messages.Add(m);
            return vm;
        }

        [Fact]
        public void Opening_a_file_hands_it_to_the_engine_and_records_it_as_recent()
        {
            var vm = Create();

            vm.OpenPath(Movie);

            Assert.Equal(Movie, _engine.Opened!.Path);
            Assert.True(vm.HasMedia);
            Assert.False(vm.IsDisc);
            Assert.Equal("movie.mkv", vm.NowPlaying);
            Assert.Equal(new[] { Movie }, vm.RecentFiles);
        }

        [Fact]
        public void Opening_a_disc_is_not_added_to_recent_files()
        {
            var vm = Create();

            vm.OpenPath(@"E:\");

            Assert.True(vm.IsDisc);
            Assert.Empty(vm.RecentFiles);
        }

        [Fact]
        public void A_bad_path_raises_an_error_and_opens_nothing()
        {
            var vm = Create();

            vm.OpenPath(@"C:\nope.mkv");

            Assert.Null(_engine.Opened);
            Assert.False(vm.HasMedia);
            Assert.True(Assert.Single(_messages).IsError);
        }

        [Fact]
        public void Nothing_opens_before_the_engine_is_ready()
        {
            _engine.IsReady = false;
            var vm = Create();

            vm.OpenPath(Movie);

            Assert.Null(_engine.Opened);
        }

        [Fact]
        public void Startup_file_argument_opens_once_the_engine_is_ready()
        {
            _engine.IsReady = false;
            var vm = Create();
            vm.SetStartupArguments(new[] { Movie });
            Assert.Null(_engine.Opened);

            _engine.IsReady = true;
            _engine.RaiseReady();

            Assert.Equal(Movie, _engine.Opened!.Path);
        }

        [Fact]
        public void Startup_disc_argument_opens_a_disc_without_checking_the_folder()
        {
            var vm = Create();

            vm.SetStartupArguments(new[] { "--disc", @"F:\" });

            Assert.Equal(MediaKind.Disc, _engine.Opened!.Kind);
            Assert.Equal(@"F:\", _engine.Opened.Path);
        }

        [Fact]
        public void State_changes_flow_to_bindable_properties()
        {
            var vm = Create();
            var changed = new List<string?>();
            vm.PropertyChanged += (s, e) => changed.Add(e.PropertyName);

            _engine.RaiseState(PlaybackState.Playing);

            Assert.True(vm.IsPlaying);
            Assert.False(vm.IsStopped);
            Assert.Contains(nameof(PlayerViewModel.IsPlaying), changed);
            Assert.Contains(nameof(PlayerViewModel.IsStopped), changed);
        }

        [Fact]
        public void Time_and_length_update_position_and_text()
        {
            var vm = Create();

            _engine.RaiseLength(Hour);
            _engine.RaiseTime(61_000);

            Assert.Equal(Hour, vm.LengthMs);
            Assert.Equal("1:00:00", vm.LengthText);
            Assert.Equal(61_000, vm.PositionMs);
            Assert.Equal("1:01", vm.PositionText);
        }

        [Fact]
        public void Length_is_never_below_one()
        {
            var vm = Create();

            _engine.RaiseLength(0);

            Assert.Equal(1, vm.LengthMs);
        }

        [Fact]
        public void Dragging_the_seek_bar_holds_the_position_until_release()
        {
            var vm = Create();
            _engine.RaiseTime(10_000);

            vm.BeginSeek();
            _engine.RaiseTime(11_000);          // playback keeps going underneath
            vm.PreviewSeek(120_000);

            Assert.Equal(10_000, vm.PositionMs);
            Assert.Equal("2:00", vm.PositionText);
            Assert.Null(_engine.LastSeek);

            vm.EndSeek(120_000);

            Assert.Equal(120_000, _engine.LastSeek);
            Assert.False(vm.IsSeeking);
        }

        [Fact]
        public void Seeking_is_ignored_when_the_media_is_not_seekable()
        {
            var vm = Create();
            _engine.IsSeekable = false;

            vm.SeekTo(5_000);

            Assert.Null(_engine.LastSeek);
        }

        [Fact]
        public void SeekBy_is_relative_and_never_negative()
        {
            var vm = Create();
            _engine.TimeMs = 4_000;

            vm.SeekBy(-10_000);

            Assert.Equal(0, _engine.LastSeek);
        }

        [Fact]
        public void Volume_is_clamped_and_sent_to_the_engine()
        {
            var vm = Create();

            vm.Volume = 150;
            Assert.Equal(100, vm.Volume);
            Assert.Equal(100, _engine.Volume);

            vm.ChangeVolume(-130);
            Assert.Equal(0, vm.Volume);
            Assert.Equal(0, _engine.Volume);
        }

        [Fact]
        public void Volume_starts_from_settings_and_is_applied_when_playback_starts()
        {
            _settings.Settings.Volume = 42;
            var vm = Create();
            _engine.Volume = 0;

            _engine.RaiseState(PlaybackState.Playing);

            Assert.Equal(42, vm.Volume);
            Assert.Equal(42, _engine.Volume);
        }

        [Fact]
        public void Mute_toggles_through_the_command()
        {
            var vm = Create();

            vm.ToggleMuteCommand.Execute(null);

            Assert.True(vm.IsMuted);
            Assert.True(_engine.IsMuted);
        }

        [Fact]
        public void PlayPause_does_nothing_without_media_then_toggles()
        {
            var vm = Create();
            vm.PlayPauseCommand.Execute(null);
            Assert.Empty(_engine.Calls);

            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);
            vm.PlayPauseCommand.Execute(null);
            _engine.RaiseState(PlaybackState.Paused);
            vm.PlayPauseCommand.Execute(null);

            Assert.Equal(new[] { "Open", "Pause", "Play" }, _engine.Calls);
        }

        [Fact]
        public void Stopping_mid_file_remembers_the_position_and_reopening_resumes_there()
        {
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);
            _engine.RaiseLength(Hour);
            _engine.RaiseTime(600_000);

            vm.StopCommand.Execute(null);

            Assert.Equal(600_000, _settings.Settings.ResumePositions[Movie]);
            Assert.True(vm.IsStopped);
            Assert.Equal(0, vm.PositionMs);

            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);

            Assert.Equal(600_000, _engine.LastSeek);
            Assert.Contains(_messages, m => !m.IsError && m.Text.Contains("10:00"));
        }

        [Fact]
        public void Resume_seek_happens_only_once()
        {
            _settings.Settings.ResumePositions[Movie] = 600_000;
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);
            _engine.Calls.Clear();

            _engine.RaiseState(PlaybackState.Paused);
            _engine.RaiseState(PlaybackState.Playing);

            Assert.DoesNotContain("Seek", _engine.Calls);
        }

        [Fact]
        public void Switching_files_remembers_where_the_first_one_was()
        {
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);
            _engine.RaiseLength(Hour);
            _engine.RaiseTime(900_000);

            vm.OpenPath(@"C:\Videos\other.mkv");

            Assert.Equal(900_000, _settings.Settings.ResumePositions[Movie]);
        }

        [Fact]
        public void Reaching_the_end_forgets_the_position_and_stops()
        {
            _settings.Settings.ResumePositions[Movie] = 600_000;
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);

            _engine.RaiseEnd();

            Assert.False(_settings.Settings.ResumePositions.ContainsKey(Movie));
            Assert.Contains("Stop", _engine.Calls);
            Assert.True(vm.IsStopped);
        }

        [Fact]
        public void Discs_are_never_given_a_resume_position()
        {
            var vm = Create();
            vm.OpenPath(@"E:\");
            _engine.RaiseState(PlaybackState.Playing);
            _engine.RaiseLength(Hour);
            _engine.RaiseTime(600_000);

            vm.StopCommand.Execute(null);

            Assert.Empty(_settings.Settings.ResumePositions);
        }

        [Fact]
        public void Menu_navigation_only_applies_to_discs()
        {
            var vm = Create();
            vm.OpenPath(Movie);
            Assert.False(vm.NavigateMenu(MenuDirection.Up));

            vm.OpenPath(@"E:\");
            Assert.True(vm.NavigateMenu(MenuDirection.Activate));
            Assert.Contains("Navigate:Activate", _engine.Calls);
        }

        [Fact]
        public void PlayFirstDisc_uses_the_first_ready_drive_or_reports_none()
        {
            var vm = Create();

            vm.PlayFirstDiscCommand.Execute(null);
            Assert.True(Assert.Single(_messages).IsError);

            _drives.Drives.Add(new DiscDrive(@"D:\", "D: (no disc)", false));
            _drives.Drives.Add(new DiscDrive(@"E:\", "E:", true));
            vm.PlayFirstDiscCommand.Execute(null);

            Assert.Equal(@"E:\", _engine.Opened!.Path);
        }

        [Fact]
        public void OpenFile_command_opens_what_the_picker_returns()
        {
            var vm = Create();
            _picker.Result = Movie;

            vm.OpenFileCommand.Execute(null);

            Assert.Equal(Movie, _engine.Opened!.Path);
        }

        [Fact]
        public void OpenFile_command_does_nothing_when_cancelled()
        {
            var vm = Create();
            _picker.Result = null;

            vm.OpenFileCommand.Execute(null);

            Assert.Null(_engine.Opened);
            Assert.Empty(_messages);
        }

        [Fact]
        public void A_subtitle_dropped_on_playing_media_is_attached_not_opened()
        {
            var vm = Create();
            vm.OpenPath(Movie);

            vm.OpenDropped(@"C:\Videos\movie.en.SRT");

            Assert.Contains("AddSubtitle", _engine.Calls);
            Assert.Equal(Movie, _engine.Opened!.Path);
        }

        [Fact]
        public void A_failed_subtitle_load_is_reported()
        {
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.SubtitleResult = false;

            vm.AddSubtitleFile(@"C:\Videos\bad.srt");

            Assert.True(Assert.Single(_messages).IsError);
        }

        [Fact]
        public void Engine_errors_become_user_messages()
        {
            Create();

            _engine.RaiseError();

            Assert.True(Assert.Single(_messages).IsError);
        }

        [Fact]
        public void Shutdown_saves_volume_and_position()
        {
            var vm = Create();
            vm.OpenPath(Movie);
            _engine.RaiseState(PlaybackState.Playing);
            _engine.RaiseLength(Hour);
            _engine.RaiseTime(700_000);
            vm.Volume = 55;
            var savesBefore = _settings.SaveCount;

            vm.Shutdown();

            Assert.Equal(55, _settings.Settings.Volume);
            Assert.Equal(700_000, _settings.Settings.ResumePositions[Movie]);
            Assert.True(_settings.SaveCount > savesBefore);
        }

        [Fact]
        public void Clearing_recent_files_empties_the_list()
        {
            var vm = Create();
            vm.OpenPath(Movie);

            vm.ClearRecentFiles();

            Assert.Empty(vm.RecentFiles);
        }
    }
}
