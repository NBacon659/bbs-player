using System;
using System.ComponentModel;
using BbsPlayer.Core.ViewModels;
using Microsoft.UI.Xaml;

namespace BbsPlayer.Skins.Common
{
    /// <summary>
    /// Hides an element after a few seconds of playback without user activity, and shows it again on
    /// activity or when playback pauses or stops. Reusable by any skin with overlay controls.
    /// </summary>
    public sealed class AutoHideController : IDisposable
    {
        private readonly FrameworkElement _target;
        private readonly PlayerViewModel _viewModel;
        private readonly Func<bool> _keepVisible;
        private readonly DispatcherTimer _timer;

        /// <param name="keepVisible">Returns true while hiding would be wrong (pointer over the controls, a menu open).</param>
        public AutoHideController(FrameworkElement target, PlayerViewModel viewModel, Func<bool> keepVisible, double seconds = 3)
        {
            _target = target;
            _viewModel = viewModel;
            _keepVisible = keepVisible;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            _timer.Tick += OnTick;
            _viewModel.PropertyChanged += OnViewModelChanged;
        }

        public void Show()
        {
            _target.Visibility = Visibility.Visible;
            _timer.Stop();
            _timer.Start();
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PlayerViewModel.IsPlaying)) Show();
        }

        private void OnTick(object? sender, object e)
        {
            _timer.Stop();

            if (_viewModel.IsPlaying && !_keepVisible())
            {
                _target.Visibility = Visibility.Collapsed;
            }
        }
    }
}
