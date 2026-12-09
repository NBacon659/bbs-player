using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace BbsPlayer.Skins
{
    /// <summary>
    /// The Logo skin's artwork (Assets/logo-skin.svg, the logo with its colours written inline because the
    /// SVG renderer ignores style sheets). <see cref="LogoSkin"/> decides where everything goes.
    /// </summary>
    public sealed partial class LogoBackdrop : UserControl
    {
        private const double ScreenFrameWidth = 4;

        private readonly SvgImageSource _svg;
        private Size _artSize;

        public LogoBackdrop()
        {
            InitializeComponent();

            _svg = new SvgImageSource(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "logo-skin.svg")));
            Art.Source = _svg;

            // The scaling is only known once the control is in a window, and changes between monitors.
            Loaded += (s, e) =>
            {
                Rasterize();
                XamlRoot.Changed += (r, a) => Rasterize();
            };
        }

        /// <summary>The part of the artwork that drags the window.</summary>
        public UIElement DragSurface => Disc;

        /// <param name="artBounds">Where the whole artwork goes; it may extend past the window.</param>
        /// <param name="video">Where the video is, so it can be outlined.</param>
        public void Arrange(Rect artBounds, Rect video, double ringWidth)
        {
            _artSize = new Size(artBounds.Width, artBounds.Height);
            Art.Width = artBounds.Width;
            Art.Height = artBounds.Height;
            Canvas.SetLeft(Art, artBounds.X);
            Canvas.SetTop(Art, artBounds.Y);

            Ring.StrokeThickness = ringWidth;

            ScreenFrame.Width = video.Width + 2 * ScreenFrameWidth;
            ScreenFrame.Height = video.Height + 2 * ScreenFrameWidth;
            ScreenFrame.Margin = new Thickness(video.X - ScreenFrameWidth, video.Y - ScreenFrameWidth, 0, 0);

            Rasterize();
        }

        /// <summary>Renders the vector artwork at the size it is shown, so it stays sharp at every size and scaling.</summary>
        private void Rasterize()
        {
            var scale = XamlRoot?.RasterizationScale ?? 1;
            _svg.RasterizePixelWidth = _artSize.Width * scale;
            _svg.RasterizePixelHeight = _artSize.Height * scale;
        }
    }
}
