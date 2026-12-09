using System;
using System.Collections.Generic;
using BbsPlayer.Core.Common;
using BbsPlayer.Core.Playback;
using BbsPlayer.Core.ViewModels;
using BbsPlayer.Shell;
using Microsoft.UI.Xaml.Controls;

namespace BbsPlayer.Skins.Common
{
    /// <summary>
    /// Fills the player's menus from the view model. Skins call these from a flyout's Opening event, so
    /// every skin offers the same menu content without repeating it.
    /// </summary>
    public static class PlayerMenus
    {
        private static readonly (string Label, string? Value)[] AspectOptions =
        {
            ("Default", null), ("16:9", "16:9"), ("4:3", "4:3"), ("21:9", "21:9"),
        };

        public static void FillDiscs(MenuFlyout flyout, PlayerViewModel vm)
        {
            flyout.Items.Clear();

            var drives = vm.GetDiscDrives();
            if (drives.Count == 0)
            {
                flyout.Items.Add(Disabled("No optical drives found"));
                return;
            }

            foreach (var drive in drives)
            {
                var root = drive.Root;
                var item = new MenuFlyoutItem { Text = drive.DisplayName, IsEnabled = drive.IsReady };
                item.Click += (s, e) => vm.OpenPath(root, forceDisc: true);
                flyout.Items.Add(item);
            }
        }

        public static void FillTitles(MenuFlyout flyout, PlayerViewModel vm)
        {
            flyout.Items.Clear();

            if (!vm.HasMedia)
            {
                flyout.Items.Add(Disabled("Nothing is playing"));
                return;
            }

            if (vm.IsDisc)
            {
                var menuItem = new MenuFlyoutItem { Text = "Disc menu" };
                menuItem.Click += (s, e) => vm.ShowDiscMenu();
                flyout.Items.Add(menuItem);
                flyout.Items.Add(new MenuFlyoutSeparator());
            }

            AddTracks(flyout.Items, vm.GetTitles(), vm.CurrentTitle, vm.SelectTitle, "No titles");
        }

        public static void FillAudioTracks(MenuFlyout flyout, PlayerViewModel vm)
        {
            flyout.Items.Clear();
            AddTracks(flyout.Items, vm.GetAudioTracks(), vm.CurrentAudioTrack, vm.SelectAudioTrack, "No audio tracks");
        }

        public static void FillSubtitles(MenuFlyout flyout, PlayerViewModel vm)
        {
            flyout.Items.Clear();
            AddTracks(flyout.Items, vm.GetSubtitleTracks(), vm.CurrentSubtitleTrack, vm.SelectSubtitleTrack, "No subtitles");

            flyout.Items.Add(new MenuFlyoutSeparator());
            var addItem = new MenuFlyoutItem { Text = "Add subtitle file…", IsEnabled = vm.HasMedia };
            addItem.Click += (s, e) => vm.AddSubtitleCommand.Execute(null);
            flyout.Items.Add(addItem);
        }

        /// <param name="skinOptions">Lets the calling skin add its own options under the skin chooser.</param>
        public static void FillMore(MenuFlyout flyout, PlayerViewModel vm, IShell shell,
            Action<IList<MenuFlyoutItemBase>>? skinOptions = null)
        {
            flyout.Items.Clear();

            var speedMenu = new MenuFlyoutSubItem { Text = "Playback speed", IsEnabled = vm.HasMedia };
            var currentSpeed = vm.Speed;
            foreach (var option in PlayerViewModel.SpeedOptions)
            {
                var speed = option;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = speed == 1f ? "Normal" : $"{speed:0.##}x",
                    IsChecked = Math.Abs(currentSpeed - speed) < 0.01f,
                };
                item.Click += (s, e) => vm.Speed = speed;
                speedMenu.Items.Add(item);
            }
            flyout.Items.Add(speedMenu);

            var aspectMenu = new MenuFlyoutSubItem { Text = "Aspect ratio", IsEnabled = vm.HasMedia };
            var currentAspect = vm.AspectRatio;
            foreach (var (label, value) in AspectOptions)
            {
                var aspect = value;
                var item = new ToggleMenuFlyoutItem
                {
                    Text = label,
                    IsChecked = string.IsNullOrEmpty(aspect) ? string.IsNullOrEmpty(currentAspect) : aspect == currentAspect,
                };
                item.Click += (s, e) => vm.AspectRatio = aspect;
                aspectMenu.Items.Add(item);
            }
            flyout.Items.Add(aspectMenu);

            var snapshotItem = new MenuFlyoutItem { Text = "Take snapshot", IsEnabled = vm.HasMedia };
            snapshotItem.Click += (s, e) => vm.TakeSnapshot();
            flyout.Items.Add(snapshotItem);

            flyout.Items.Add(new MenuFlyoutSeparator());

            var recentFiles = vm.RecentFiles;
            var recentMenu = new MenuFlyoutSubItem { Text = "Recent files", IsEnabled = recentFiles.Count > 0 };
            foreach (var recent in recentFiles)
            {
                var path = recent;
                var item = new MenuFlyoutItem { Text = PathText.LastSegment(path) };
                ToolTipService.SetToolTip(item, path);
                item.Click += (s, e) => vm.OpenPath(path);
                recentMenu.Items.Add(item);
            }
            if (recentFiles.Count > 0)
            {
                recentMenu.Items.Add(new MenuFlyoutSeparator());
                var clearItem = new MenuFlyoutItem { Text = "Clear recent files" };
                clearItem.Click += (s, e) => vm.ClearRecentFiles();
                recentMenu.Items.Add(clearItem);
            }
            flyout.Items.Add(recentMenu);

            var onTopItem = new ToggleMenuFlyoutItem { Text = "Always on top", IsChecked = shell.IsAlwaysOnTop };
            onTopItem.Click += (s, e) => shell.IsAlwaysOnTop = !shell.IsAlwaysOnTop;
            flyout.Items.Add(onTopItem);

            var skinMenu = new MenuFlyoutSubItem { Text = "Skin" };
            foreach (var skin in SkinCatalog.All)
            {
                var id = skin.Id;
                var item = new ToggleMenuFlyoutItem { Text = skin.Name, IsChecked = id == shell.SkinId };
                item.Click += (s, e) => shell.SelectSkin(id);
                skinMenu.Items.Add(item);
            }
            if (skinOptions != null)
            {
                skinMenu.Items.Add(new MenuFlyoutSeparator());
                skinOptions(skinMenu.Items);
            }
            flyout.Items.Add(skinMenu);

            var defaultItem = new MenuFlyoutItem { Text = "Set as default player…" };
            defaultItem.Click += (s, e) => shell.OpenDefaultAppsSettings();
            flyout.Items.Add(defaultItem);

            flyout.Items.Add(new MenuFlyoutSeparator());

            var aboutItem = new MenuFlyoutItem { Text = "About BBS Player" };
            aboutItem.Click += (s, e) => shell.ShowAbout();
            flyout.Items.Add(aboutItem);
        }

        private static void AddTracks(IList<MenuFlyoutItemBase> items, IReadOnlyList<TrackInfo> tracks, int currentId,
            Action<int> select, string emptyText)
        {
            if (tracks.Count == 0)
            {
                items.Add(Disabled(emptyText));
                return;
            }

            foreach (var track in tracks)
            {
                var id = track.Id;
                var item = new ToggleMenuFlyoutItem { Text = track.Name, IsChecked = id == currentId };
                item.Click += (s, e) => select(id);
                items.Add(item);
            }
        }

        private static MenuFlyoutItem Disabled(string text) => new MenuFlyoutItem { Text = text, IsEnabled = false };
    }
}
