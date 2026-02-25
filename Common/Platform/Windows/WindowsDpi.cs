using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace Common.Platform.Windows;

public static class WindowsDpi
{
    // Windows default DPI is 96.
    private const float DefaultDpi = 96f;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    public static bool TryGetScaleForWindow(GameWindow window, out float scale)
    {
        scale = 1f;

        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            var hwnd = WindowsNativeWindowIcon.TryGetHwnd(window);
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            var dpi = GetDpiForWindow(hwnd);
            if (dpi == 0)
            {
                return false;
            }

            scale = dpi / DefaultDpi;
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f)
            {
                scale = 1f;
                return false;
            }

            return true;
        }
        catch (EntryPointNotFoundException)
        {
            // Older Windows versions.
            return false;
        }
        catch
        {
            return false;
        }
    }
}
