using System;
using System.Runtime.InteropServices;
using BbsPlayer.Shell;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace BbsPlayer.Skins.Common
{
    /// <summary>
    /// Makes an element drag the window, for skins whose window has no title bar. Attach it to artwork or
    /// any other surface that is not a control.
    /// </summary>
    public sealed class WindowDragBinder : IDisposable
    {
        private readonly UIElement _surface;
        private readonly IShell _shell;
        private bool _dragging;
        private POINT _last;

        private WindowDragBinder(UIElement surface, IShell shell)
        {
            _surface = surface;
            _shell = shell;

            _surface.PointerPressed += OnPressed;
            _surface.PointerMoved += OnMoved;
            _surface.PointerReleased += OnReleased;
            _surface.PointerCaptureLost += OnReleased;
        }

        public static WindowDragBinder Attach(UIElement surface, IShell shell) => new WindowDragBinder(surface, shell);

        public void Dispose()
        {
            _surface.PointerPressed -= OnPressed;
            _surface.PointerMoved -= OnMoved;
            _surface.PointerReleased -= OnReleased;
            _surface.PointerCaptureLost -= OnReleased;
        }

        private void OnPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
            if (!GetCursorPos(out _last)) return;

            _dragging = _surface.CapturePointer(e.Pointer);
        }

        private void OnMoved(object sender, PointerRoutedEventArgs e)
        {
            // The cursor's screen position is used rather than the pointer's, which is relative to a
            // window that is itself moving.
            if (!_dragging || !GetCursorPos(out var now)) return;

            _shell.MoveWindowBy(now.X - _last.X, now.Y - _last.Y);
            _last = now;
        }

        private void OnReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_dragging) return;

            _dragging = false;
            _surface.ReleasePointerCapture(e.Pointer);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT point);
    }
}
