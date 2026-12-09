using System;
using System.ComponentModel;
using BbsPlayer.Core.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace BbsPlayer.Skins.Common
{
    /// <summary>
    /// Connects any Slider to the view model as a seek bar: playback moves the thumb, dragging previews
    /// the time, and releasing seeks. Skins call <see cref="Attach"/> on whichever slider they use.
    /// </summary>
    public sealed class SeekSliderBinder : IDisposable
    {
        private readonly Slider _slider;
        private readonly PlayerViewModel _viewModel;
        private readonly PointerEventHandler _pressed;
        private readonly PointerEventHandler _released;
        private bool _updatingFromPlayback;

        private SeekSliderBinder(Slider slider, PlayerViewModel viewModel)
        {
            _slider = slider;
            _viewModel = viewModel;
            _pressed = (s, e) => _viewModel.BeginSeek();
            _released = (s, e) => _viewModel.EndSeek((long)_slider.Value);

            // The slider's thumb marks pointer events as handled, so listen for handled events too.
            _slider.AddHandler(UIElement.PointerPressedEvent, _pressed, true);
            _slider.AddHandler(UIElement.PointerReleasedEvent, _released, true);
            _slider.AddHandler(UIElement.PointerCaptureLostEvent, _released, true);
            _slider.ValueChanged += OnSliderValueChanged;
            _viewModel.PropertyChanged += OnViewModelChanged;

            PushFromPlayback();
        }

        public static SeekSliderBinder Attach(Slider slider, PlayerViewModel viewModel) =>
            new SeekSliderBinder(slider, viewModel);

        public void Dispose()
        {
            _slider.RemoveHandler(UIElement.PointerPressedEvent, _pressed);
            _slider.RemoveHandler(UIElement.PointerReleasedEvent, _released);
            _slider.RemoveHandler(UIElement.PointerCaptureLostEvent, _released);
            _slider.ValueChanged -= OnSliderValueChanged;
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PlayerViewModel.PositionMs) || e.PropertyName == nameof(PlayerViewModel.LengthMs))
            {
                PushFromPlayback();
            }
        }

        private void PushFromPlayback()
        {
            _updatingFromPlayback = true;
            _slider.Maximum = _viewModel.LengthMs;
            if (!_viewModel.IsSeeking) _slider.Value = _viewModel.PositionMs;
            _updatingFromPlayback = false;
        }

        private void OnSliderValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_updatingFromPlayback) return;

            // While dragging, only the time label updates; the seek happens on release.
            if (_viewModel.IsSeeking) _viewModel.PreviewSeek((long)e.NewValue);
            else _viewModel.SeekTo((long)e.NewValue);
        }
    }
}
