using System;
using System.Runtime.InteropServices;

namespace BbsPlayer.Shell
{
    /// <summary>Native window work for shaped skins: clipping the window to an ellipse and hiding its border.</summary>
    internal static class WindowShaper
    {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const uint DWMWA_COLOR_DEFAULT = 0xFFFFFFFF;
        private const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;
        private const uint DWMWCP_DEFAULT = 0;
        private const uint DWMWCP_DONOTROUND = 1;

        /// <summary>Screen pixels per device-independent pixel on the monitor the window is on.</summary>
        public static double GetScale(IntPtr hwnd) => GetDpiForWindow(hwnd) / 96.0;

        /// <summary>Hides the thin rounded border Windows 11 draws, and optionally clips to the client area's ellipse.</summary>
        public static void Apply(IntPtr hwnd, bool elliptical)
        {
            // Both fail harmlessly on Windows 10, which has neither attribute (and no border to hide).
            SetAttribute(hwnd, DWMWA_BORDER_COLOR, DWMWA_COLOR_NONE);
            SetAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_DONOTROUND);

            if (!elliptical)
            {
                SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }

            // Even without a border the window keeps a thin frame around the client area, so the ellipse is
            // placed over the client area rather than the whole window. Region coordinates are window-relative.
            var origin = default(POINT);
            if (GetClientRect(hwnd, out var client) && ClientToScreen(hwnd, ref origin) && GetWindowRect(hwnd, out var window))
            {
                var left = origin.X - window.Left;
                var top = origin.Y - window.Top;

                // The system owns the region after this call, so it is not deleted here.
                SetWindowRgn(hwnd, CreateEllipticRgn(left, top, left + client.Right + 1, top + client.Bottom + 1), true);
            }
        }

        public static void Clear(IntPtr hwnd)
        {
            SetWindowRgn(hwnd, IntPtr.Zero, true);
            SetAttribute(hwnd, DWMWA_BORDER_COLOR, DWMWA_COLOR_DEFAULT);
            SetAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_DEFAULT);
        }

        private static void SetAttribute(IntPtr hwnd, int attribute, uint value) =>
            DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(uint));

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateEllipticRgn(int left, int top, int right, int bottom);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref uint value, int size);
    }
}
