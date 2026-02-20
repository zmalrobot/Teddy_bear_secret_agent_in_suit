using System;
using System.Diagnostics;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Player;

namespace BlipBlopClone;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Load settings early so we can honor renderer selection before creating the graphics device.
        var settings = new GameSettings();
        _ = PlayerProgressCatalog.TryLoadSettingsInto(settings);

        if (TryRelaunchForPreferredRenderer(settings.Renderer))
        {
            return;
        }

        using var game = new Game1();
        game.Run();
    }

    private static bool TryRelaunchForPreferredRenderer(RendererBackend preferred)
    {
        // Software maps to the OpenGL build for now.
        if (preferred == RendererBackend.Software)
        {
            preferred = RendererBackend.OpenGL;
        }

        var current = GetCurrentRendererBackend();
        if (preferred == current)
        {
            return false;
        }

        // DirectX build is only supported on Windows.
        if (preferred == RendererBackend.DirectX && !OperatingSystem.IsWindows())
        {
            return false;
        }

        var baseDir = AppContext.BaseDirectory;
        if (string.IsNullOrWhiteSpace(baseDir) || !Directory.Exists(baseDir))
        {
            return false;
        }

        var parentDir = string.Empty;
        try
        {
            parentDir = Directory.GetParent(baseDir)?.FullName ?? string.Empty;
        }
        catch
        {
            parentDir = string.Empty;
        }

        var currentProcessPath = Environment.ProcessPath;
        var ext = string.Empty;
        if (!string.IsNullOrWhiteSpace(currentProcessPath))
        {
            ext = Path.GetExtension(currentProcessPath);
        }

        // Only attempt relaunch when we're running from an apphost executable.
        if (!string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ext))
        {
            return false;
        }

        var exeExt = string.IsNullOrEmpty(ext) ? string.Empty : ext;
        var exeName = preferred == RendererBackend.DirectX ? "KillTheBrainrot.DX" : "KillTheBrainrot";
        var preferredSubfolder = preferred == RendererBackend.DirectX ? "DirectX" : "OpenGL";

        // First try the current directory (dev/debug layouts), then try sibling folders under the parent
        // (publish layout: <root>/OpenGL and <root>/DirectX).
        var candidate = Path.Combine(baseDir, exeName + exeExt);
        if (!File.Exists(candidate) && !string.IsNullOrWhiteSpace(parentDir))
        {
            candidate = Path.Combine(parentDir, preferredSubfolder, exeName + exeExt);
        }

        if (!File.Exists(candidate))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = candidate,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(candidate) ?? baseDir
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static RendererBackend GetCurrentRendererBackend()
    {
#if RENDERER_DIRECTX
        return RendererBackend.DirectX;
#else
        return RendererBackend.OpenGL;
#endif
    }
}
