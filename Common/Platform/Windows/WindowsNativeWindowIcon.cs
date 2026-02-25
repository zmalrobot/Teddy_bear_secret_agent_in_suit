using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Xna.Framework;

namespace Common.Platform.Windows;

public static class WindowsNativeWindowIcon
{
    private const int WM_SETICON = 0x0080;
    private const int ICON_SMALL = 0;
    private const int ICON_BIG = 1;

    private static int _processExitHooked;
    private static IntPtr _largeIcon;
    private static IntPtr _smallIcon;

    [DllImport("shell32.dll", EntryPoint = "ExtractIconExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [StructLayout(LayoutKind.Sequential)]
    private struct SDL_version
    {
        public byte major;
        public byte minor;
        public byte patch;
    }

    private enum SDL_SYSWM_TYPE : int
    {
        SDL_SYSWM_UNKNOWN,
        SDL_SYSWM_WINDOWS,
        SDL_SYSWM_X11,
        SDL_SYSWM_DIRECTFB,
        SDL_SYSWM_COCOA,
        SDL_SYSWM_UIKIT,
        SDL_SYSWM_WAYLAND,
        SDL_SYSWM_MIR,
        SDL_SYSWM_WINRT,
        SDL_SYSWM_ANDROID,
        SDL_SYSWM_VIVANTE,
        SDL_SYSWM_OS2,
        SDL_SYSWM_HAIKU,
        SDL_SYSWM_KMSDRM,
        SDL_SYSWM_RISCOS,
        SDL_SYSWM_UNIX,
        SDL_SYSWM_APPKIT,
        SDL_SYSWM_EGL,
        SDL_SYSWM_VITA
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SDL_SysWMinfo_win
    {
        public IntPtr window;
        public IntPtr hdc;
        public IntPtr hinstance;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SDL_SysWMinfo_union
    {
        public SDL_SysWMinfo_win win;

        // Ensure the union is large enough for SDL2 across platforms.
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
        public byte[] padding;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SDL_SysWMinfo
    {
        public SDL_version version;
        public SDL_SYSWM_TYPE subsystem;
        public SDL_SysWMinfo_union info;
    }

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_GetVersion(out SDL_version ver);

    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int SDL_GetWindowWMInfo(IntPtr window, ref SDL_SysWMinfo info);

    public static void TryApplyFromExe(GameWindow window)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var hwnd = TryGetHwndInternal(window);
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        EnsureIconsExtracted();

        if (_smallIcon != IntPtr.Zero)
        {
            var old = SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, _smallIcon);
            if (old != IntPtr.Zero)
            {
                _ = DestroyIcon(old);
            }
        }

        if (_largeIcon != IntPtr.Zero)
        {
            var old = SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_BIG, _largeIcon);
            if (old != IntPtr.Zero)
            {
                _ = DestroyIcon(old);
            }
        }

        HookProcessExit();
    }

    public static IntPtr TryGetHwnd(GameWindow window)
    {
        if (!OperatingSystem.IsWindows())
        {
            return IntPtr.Zero;
        }

        return TryGetHwndInternal(window);
    }

    private static void EnsureIconsExtracted()
    {
        if (_largeIcon != IntPtr.Zero || _smallIcon != IntPtr.Zero)
        {
            return;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            exePath = Process.GetCurrentProcess().MainModule?.FileName;
        }

        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        var large = new IntPtr[1];
        var small = new IntPtr[1];
        _ = ExtractIconEx(exePath, 0, large, small, 1);

        _largeIcon = large[0];
        _smallIcon = small[0];
    }

    private static void HookProcessExit()
    {
        if (Interlocked.Exchange(ref _processExitHooked, 1) == 1)
        {
            return;
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) => Cleanup();
    }

    private static void Cleanup()
    {
        if (_smallIcon != IntPtr.Zero)
        {
            _ = DestroyIcon(_smallIcon);
            _smallIcon = IntPtr.Zero;
        }

        if (_largeIcon != IntPtr.Zero)
        {
            _ = DestroyIcon(_largeIcon);
            _largeIcon = IntPtr.Zero;
        }
    }

    private static IntPtr TryGetHwndInternal(GameWindow window)
    {
        // MonoGame exposes platform handles differently per backend.
        // - WindowsDX: Handle is the Win32 HWND.
        // - DesktopGL (Windows): Handle is typically an SDL_Window*.
        var candidate = TryGetIntPtrProperty(window, "Handle")
                        ?? TryGetIntPtrProperty(window, "WindowHandle")
                        ?? TryGetIntPtrProperty(window, "Hwnd");

        if (candidate is not IntPtr ptr || ptr == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        if (IsWindow(ptr))
        {
            return ptr;
        }

        // Not a Win32 HWND—try interpreting it as an SDL_Window*.
        return TryGetHwndFromSdlWindow(ptr);
    }

    private static object? TryGetIntPtrProperty(GameWindow window, string propertyName)
    {
        var type = window.GetType();
        var prop = type.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop?.PropertyType != typeof(IntPtr))
        {
            return null;
        }

        return prop.GetValue(window);
    }

    private static IntPtr TryGetHwndFromSdlWindow(IntPtr sdlWindow)
    {
        try
        {
            var info = new SDL_SysWMinfo
            {
                info = new SDL_SysWMinfo_union { padding = new byte[256] }
            };

            SDL_GetVersion(out info.version);

            var ok = SDL_GetWindowWMInfo(sdlWindow, ref info);
            if (ok == 0)
            {
                return IntPtr.Zero;
            }

            if (info.subsystem != SDL_SYSWM_TYPE.SDL_SYSWM_WINDOWS)
            {
                return IntPtr.Zero;
            }

            var hwnd = info.info.win.window;
            if (hwnd == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            return IsWindow(hwnd) ? hwnd : IntPtr.Zero;
        }
        catch
        {
            // SDL2.dll might not be present (non-DesktopGL) or call might fail.
            return IntPtr.Zero;
        }
    }
}
