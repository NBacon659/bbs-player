using System;
using System.Linq;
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

            _window = new MainWindow(startupArgs);
            _window.Activate();
        }
    }
}
