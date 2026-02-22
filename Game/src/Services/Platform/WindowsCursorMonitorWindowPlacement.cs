using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Services.Platform;

public static class WindowsCursorMonitorWindowPlacement
{
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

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

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    public static void TryCenterWindowOnCursorMonitor(GameWindow window, GraphicsDeviceManager graphics)
    {
        if (window is null || graphics is null)
        {
            return;
        }

        TryCenterWindowOnCursorMonitor(window, graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight);
    }

    public static void TryCenterWindowOnCursorMonitor(GameWindow window, int desiredClientWidth, int desiredClientHeight)
    {
        if (window is null)
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            if (!GetCursorPos(out var cursor))
            {
                return;
            }

            var monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero)
            {
                return;
            }

            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                return;
            }

            var area = info.rcWork;
            var width = Math.Max(1, desiredClientWidth);
            var height = Math.Max(1, desiredClientHeight);

            var x = area.Left + (area.Width - width) / 2;
            var y = area.Top + (area.Height - height) / 2;

            // Clamp within working area. (Same behavior as LevelEditorGame.)
            if (x < area.Left) x = area.Left;
            if (y < area.Top) y = area.Top;
            if (x > area.Right - 50) x = area.Right - 50;
            if (y > area.Bottom - 50) y = area.Bottom - 50;

            window.Position = new Point(x, y);
        }
        catch
        {
            // Ignore and keep default placement.
        }
    }
}
