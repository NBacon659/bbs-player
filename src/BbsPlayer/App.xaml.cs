using System;
using System.Linq;
using BbsPlayer.Core.Services;
using Microsoft.UI.Xaml;

namespace BbsPlayer
{
    public partial class App : Application
    {
        private Window? _window;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            // Unpackaged apps get their arguments from the process command line.
            // Usage:  BbsPlayer.exe "C:\path\movie.mkv"   or   BbsPlayer.exe --disc E:\
            var startupArgs = Environment.GetCommandLineArgs().Skip(1).ToArray();

            var settings = new JsonSettingsStore(JsonSettingsStore.DefaultPath);

            _window = new MainWindow(settings, startupArgs);
            _window.Activate();
        }
    }
}
