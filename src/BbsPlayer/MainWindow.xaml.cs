using System;
using System.ComponentModel;
using System.IO;
using BbsPlayer.Core.Services;
using BbsPlayer.Core.ViewModels;
using BbsPlayer.Playback;
using BbsPlayer.Services;
using BbsPlayer.Shell;
using BbsPlayer.Skins;
using LibVLCSharp.Platforms.Windows;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using VirtualKey = Windows.System.VirtualKey;

namespace BbsPlayer
{
    /// <summary>
    /// The window shell. It owns the window (title bar, fullscreen, drag and drop, keyboard, messages),
    /// creates the engine and view model, and hosts one skin. It contains no playback logic of its own.
    /// </summary>
    public sealed partial class MainWindow : Window, IShell
    {
        private const int WheelVolumeStep = 5;

        private readonly ISettingsStore _settings;
        private readonly VlcPlayerEngine _engine;
        private readonly PlayerViewModel _viewModel;
        private readonly DispatcherTimer _messageTimer;

        private ISkin? _skin;
        private string? _hostedSkinId;       // differs from the chosen skin while fullscreen borrows the default one
        private bool _shapedWindow;          // a skin's own window layout is applied right now
        private double _shapedScale;
        private Windows.Graphics.SizeInt32? _normalSize; // size to return to when a shaped skin is left
        private bool _isFullscreen;
        private bool _dialogOpen;

        public MainWindow(ISettingsStore settings, string[] startupArgs)
        {
            _settings = settings;

            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.Title = "BBS Player";

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);

            // Composition: engine -> view model -> skin. Each layer only knows the one before it.
            var probe = new SystemFileProbe();
            _engine = new VlcPlayerEngine(action => DispatcherQueue.TryEnqueue(() => action()));
            _viewModel = new PlayerViewModel(
                _engine,
                new MediaLibrary(settings),
                settings,
                new WindowFilePicker(() => WinRT.Interop.WindowNative.GetWindowHandle(this)),
                new SystemDiscDrives(probe),
                probe,
                snapshotFolder: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "BBS Player"));

            _viewModel.SetStartupArguments(startupArgs);
            _viewModel.MessageRaised += ViewModel_MessageRaised;
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;

            _messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _messageTimer.Tick += (s, e) =>
            {
                _messageTimer.Stop();
                MessageBar.IsOpen = false;
            };

            ApplyAlwaysOnTop();
            HostSkin(SkinCatalog.Find(_settings.Settings.Skin));

            // Moving to a monitor with different scaling changes the pixel size a shaped window needs.
            RootGrid.Loaded += (s, e) => RootGrid.XamlRoot.Changed += (r, a) =>
            {
                if (_shapedWindow && Math.Abs(WindowShaper.GetScale(Hwnd) - _shapedScale) > 0.001) ApplySkinLayout();
            };

            // LibVLC can only be created once the VideoView has built its swap chain.
            VideoView.Initialized += VideoView_Initialized;
            Closed += MainWindow_Closed;
        }

        // ---------------------------------------------------------------- IShell

        public event EventHandler? FullscreenChanged;

        public bool IsFullscreen => _isFullscreen;

        public bool IsAlwaysOnTop
        {
            get => _settings.Settings.AlwaysOnTop;
            set
            {
                _settings.Settings.AlwaysOnTop = value;
                _settings.Save();
                ApplyAlwaysOnTop();
            }
        }

        public void ToggleFullscreen()
        {
            _isFullscreen = !_isFullscreen;

            // A shaped skin has no fullscreen form, so the default skin stands in until fullscreen ends.
            if (_isFullscreen && _skin?.WindowLayout != null) HostSkin(SkinCatalog.Default);

            AppWindow.SetPresenter(_isFullscreen ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Default);

            if (!_isFullscreen)
            {
                // Leaving fullscreen creates a fresh window presenter, so re-apply this.
                ApplyAlwaysOnTop();

                var chosen = SkinCatalog.Find(_settings.Settings.Skin);
                if (chosen.Id != _hostedSkinId) HostSkin(chosen);
            }

            ApplySkinLayout();
            FullscreenChanged?.Invoke(this, EventArgs.Empty);
        }

        public string SkinId => SkinCatalog.Find(_settings.Settings.Skin).Id;

        public void SelectSkin(string skinId)
        {
            var skin = SkinCatalog.Find(skinId);
            if (skin.Id == SkinId) return;

            _settings.Settings.Skin = skin.Id;
            _settings.Save();

            // While fullscreen the choice is picked up when fullscreen ends. Otherwise swap once the menu
            // click that asked for this has finished, since it came from the skin being replaced.
            if (!_isFullscreen) DispatcherQueue.TryEnqueue(() => HostSkin(skin));
        }

        public void MinimizeWindow()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Minimize();
        }

        public void CloseWindow() => Close();

        public void MoveWindowBy(int deltaX, int deltaY)
        {
            var position = AppWindow.Position;
            AppWindow.Move(new Windows.Graphics.PointInt32(position.X + deltaX, position.Y + deltaY));
        }

        public async void ShowAbout()
        {
            if (_dialogOpen) return;

            _dialogOpen = true;
            try
            {
                await AboutDialog.ShowAsync(Content.XamlRoot);
            }
            finally
            {
                _dialogOpen = false;
            }
        }

        public void OpenDefaultAppsSettings()
        {
            _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:defaultapps"));
        }

        private void ApplyAlwaysOnTop()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = _settings.Settings.AlwaysOnTop;
            }
        }

        // ---------------------------------------------------------------- skin hosting

        private IntPtr Hwnd => WinRT.Interop.WindowNative.GetWindowHandle(this);

        /// <summary>Replaces the active skin. The outgoing skin is detached first.</summary>
        private void HostSkin(SkinInfo info)
        {
            if (_skin != null)
            {
                _skin.WindowLayoutChanged -= Skin_WindowLayoutChanged;
                _skin.Detach();
            }

            SkinHost.Children.Clear();
            BackdropHost.Children.Clear();

            _skin = info.Create(new SkinContext(_viewModel, this, _settings));
            _hostedSkinId = info.Id;
            _skin.WindowLayoutChanged += Skin_WindowLayoutChanged;

            if (_skin.Backdrop != null) BackdropHost.Children.Add(_skin.Backdrop);
            SkinHost.Children.Add(_skin.View);

            ApplySkinLayout();
            _skin.FocusDefault();
        }

        private void Skin_WindowLayoutChanged(object? sender, EventArgs e) => ApplySkinLayout();

        /// <summary>
        /// Gives the active skin the window it asks for: either the ordinary resizable window with the video
        /// filling it, or a borderless fixed-size (optionally round) window with the video in one part of it.
        /// </summary>
        private void ApplySkinLayout()
        {
            var layout = _isFullscreen ? null : _skin?.WindowLayout;
            var shaped = layout != null;

            AppTitleBar.Visibility = shaped || _isFullscreen ? Visibility.Collapsed : Visibility.Visible;
            BackdropHost.Visibility = shaped ? Visibility.Visible : Visibility.Collapsed;

            Grid.SetRow(VideoHost, shaped ? 0 : 1);
            Grid.SetRowSpan(VideoHost, shaped ? 2 : 1);
            Grid.SetRow(SkinHost, shaped ? 0 : 1);
            Grid.SetRowSpan(SkinHost, shaped ? 2 : 1);

            if (layout == null)
            {
                VideoHost.Width = double.NaN;
                VideoHost.Height = double.NaN;
                VideoHost.Margin = new Thickness(0);
                VideoHost.HorizontalAlignment = HorizontalAlignment.Stretch;
                VideoHost.VerticalAlignment = VerticalAlignment.Stretch;

                if (!_shapedWindow) return;

                _shapedWindow = false;
                WindowShaper.Clear(Hwnd);

                if (AppWindow.Presenter is OverlappedPresenter normal)
                {
                    normal.SetBorderAndTitleBar(true, true);
                    normal.IsResizable = true;
                    normal.IsMaximizable = true;
                }

                if (_normalSize is Windows.Graphics.SizeInt32 size) AppWindow.Resize(size);
                return;
            }

            VideoHost.Width = layout.VideoArea.Width;
            VideoHost.Height = layout.VideoArea.Height;
            VideoHost.Margin = new Thickness(layout.VideoArea.X, layout.VideoArea.Y, 0, 0);
            VideoHost.HorizontalAlignment = HorizontalAlignment.Left;
            VideoHost.VerticalAlignment = VerticalAlignment.Top;

            if (!_shapedWindow) _normalSize = AppWindow.Size;
            _shapedWindow = true;

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                if (presenter.State == OverlappedPresenterState.Maximized) presenter.Restore();
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
            }

            _shapedScale = WindowShaper.GetScale(Hwnd);
            AppWindow.ResizeClient(new Windows.Graphics.SizeInt32(
                (int)Math.Round(layout.Width * _shapedScale),
                (int)Math.Round(layout.Height * _shapedScale)));
            WindowShaper.Apply(Hwnd, layout.Elliptical);
        }

        // ---------------------------------------------------------------- lifetime

        private void VideoView_Initialized(object? sender, InitializedEventArgs e)
        {
            _engine.Initialize(e.SwapChainOptions);
            _skin?.FocusDefault();
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            _messageTimer.Stop();
            if (_skin != null) _skin.WindowLayoutChanged -= Skin_WindowLayoutChanged;
            _skin?.Detach();

            _viewModel.Shutdown();
            _engine.Dispose();
        }

        // ---------------------------------------------------------------- view model -> window

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PlayerViewModel.NowPlaying))
            {
                NowPlayingText.Text = string.IsNullOrEmpty(_viewModel.NowPlaying)
                    ? string.Empty
                    : "—  " + _viewModel.NowPlaying;
            }
        }

        private void ViewModel_MessageRaised(object? sender, UserMessage message)
        {
            _messageTimer.Stop();

            MessageBar.Severity = message.IsError ? InfoBarSeverity.Error : InfoBarSeverity.Informational;
            MessageBar.Title = message.IsError ? "Playback problem" : string.Empty;
            MessageBar.Message = message.Text;
            MessageBar.IsOpen = true;

            // Errors stay until dismissed; notices clear themselves.
            if (!message.IsError) _messageTimer.Start();
        }

        // ---------------------------------------------------------------- pointer and drop

        private void Root_PointerMoved(object sender, PointerRoutedEventArgs e) => _skin?.NotifyActivity();

        private void InputLayer_Tapped(object sender, TappedRoutedEventArgs e) => _skin?.FocusDefault();

        private void InputLayer_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => ToggleFullscreen();

        private void InputLayer_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
        {
            var delta = e.GetCurrentPoint(InputLayer).Properties.MouseWheelDelta;
            if (delta == 0) return;

            _viewModel.ChangeVolume(delta > 0 ? WheelVolumeStep : -WheelVolumeStep);
            _skin?.NotifyActivity();
            e.Handled = true;
        }

        private void VideoHost_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
            }
        }

        private async void VideoHost_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;

            var items = await e.DataView.GetStorageItemsAsync();
            if (items.Count > 0) _viewModel.OpenDropped(items[0].Path);
        }

        // ---------------------------------------------------------------- keyboard

        private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            // Let open menus and dialogs handle their own keys.
            if (_dialogOpen || _skin?.IsMenuOpen == true) return;

            var ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(CoreVirtualKeyStates.Down);

            if (KeyboardShortcuts.Handle(e.Key, ctrl, _viewModel, this))
            {
                e.Handled = true;
                _skin?.NotifyActivity();
            }
        }
    }
}
