using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace BbsPlayer.Shell
{
    public static class AboutDialog
    {
        private const string SourceUrl = "https://github.com/NBacon659/bbs-player";
        private const string StudioUrl = "https://baconbitsstudio.com";

        public static async Task ShowAsync(XamlRoot xamlRoot)
        {
            var version = typeof(AboutDialog).Assembly.GetName().Version;
            var versionText = version == null ? string.Empty : $"Version {version.Major}.{version.Minor}.{version.Build}";

            var panel = new StackPanel { Spacing = 10, MaxWidth = 420 };

            var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
            if (File.Exists(logoPath))
            {
                panel.Children.Add(new Image
                {
                    Source = new BitmapImage(new Uri(logoPath)),
                    Width = 112,
                    Height = 112,
                    HorizontalAlignment = HorizontalAlignment.Center,
                });
            }

            panel.Children.Add(new TextBlock { Text = versionText, HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(new TextBlock
            {
                Text = "Copyright © 2026 BaconBitsStudio LLC",
                HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = 0.8,
            });
            panel.Children.Add(new TextBlock
            {
                Text = "BBS Player is free software, licensed under the GNU General Public License, version 3 or later. " +
                       "It comes with no warranty. Playback is powered by LibVLC and LibVLCSharp from the VideoLAN project; " +
                       "see THIRD-PARTY-NOTICES in the install folder. " +
                       "The BBS Player name and logo are trademarks of BaconBitsStudio LLC and are not covered by that license.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.8,
            });

            var links = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            links.Children.Add(new HyperlinkButton { Content = "baconbitsstudio.com", NavigateUri = new Uri(StudioUrl) });
            links.Children.Add(new HyperlinkButton { Content = "Source code", NavigateUri = new Uri(SourceUrl) });
            panel.Children.Add(links);

            var dialog = new ContentDialog
            {
                Title = "BBS Player",
                Content = panel,
                CloseButtonText = "Close",
                XamlRoot = xamlRoot,
            };

            await dialog.ShowAsync();
        }
    }
}
