using BbsPlayer.Core.Playback;
using BbsPlayer.Core.ViewModels;
using Windows.System;

namespace BbsPlayer.Shell
{
    /// <summary>The keyboard map. One place to read or change what every key does.</summary>
    public static class KeyboardShortcuts
    {
        private const long SeekStepMs = 10_000;
        private const int VolumeStep = 5;

        /// <returns>True if the key was used.</returns>
        public static bool Handle(VirtualKey key, bool ctrl, PlayerViewModel vm, IShell shell)
        {
            switch (key)
            {
                case VirtualKey.Space:
                    vm.TogglePlayPause();
                    return true;

                case VirtualKey.F:
                case VirtualKey.F11:
                    shell.ToggleFullscreen();
                    return true;

                case VirtualKey.Escape:
                    if (!shell.IsFullscreen) return false;
                    shell.ToggleFullscreen();
                    return true;

                case VirtualKey.M:
                    vm.IsMuted = !vm.IsMuted;
                    return true;

                case VirtualKey.O:
                    if (!ctrl) return false;
                    vm.OpenFileCommand.Execute(null);
                    return true;

                case VirtualKey.S:
                    if (!ctrl) return false;
                    vm.TakeSnapshot();
                    return true;

                case VirtualKey.Home:
                    vm.SeekTo(0);
                    return true;

                case VirtualKey.Enter:
                    // Only meaningful on a disc menu; otherwise leave Enter to the focused control.
                    return !ctrl && vm.NavigateMenu(MenuDirection.Activate);

                // On a disc, plain arrows drive the menu. Ctrl+arrows always seek or change volume.
                case VirtualKey.Left:
                    if (ctrl || !vm.NavigateMenu(MenuDirection.Left)) vm.SeekBy(-SeekStepMs);
                    return true;

                case VirtualKey.Right:
                    if (ctrl || !vm.NavigateMenu(MenuDirection.Right)) vm.SeekBy(SeekStepMs);
                    return true;

                case VirtualKey.Up:
                    if (ctrl || !vm.NavigateMenu(MenuDirection.Up)) vm.ChangeVolume(VolumeStep);
                    return true;

                case VirtualKey.Down:
                    if (ctrl || !vm.NavigateMenu(MenuDirection.Down)) vm.ChangeVolume(-VolumeStep);
                    return true;

                default:
                    return false;
            }
        }
    }
}
