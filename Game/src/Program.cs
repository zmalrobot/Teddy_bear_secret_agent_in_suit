using System;
using System.Diagnostics;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Player;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Process start", new
        {
            os = Environment.OSVersion.ToString(),
            isWindows = OperatingSystem.IsWindows(),
            processPath = Environment.ProcessPath,
            baseDir = AppContext.BaseDirectory,
            rendererBackend = GetCurrentRendererBackend().ToString()
        });

        // Load settings early so we can honor renderer selection before creating the graphics device.
        var settings = new GameSettings();
        var loadedSettings = false;
        try
        {
            loadedSettings = PlayerProgressCatalog.TryLoadSettingsInto(settings);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(Program), nameof(Main), "Failed to load persisted settings", ex);
        }

        StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Settings loaded", new
        {
            success = loadedSettings,
            preferredRenderer = settings.Renderer.ToString(),
            preferredAdapterIndex = settings.PreferredAdapterIndex,
            locale = settings.Locale,
            vsync = settings.VSync,
            maxFramerate = settings.MaxFramerate,
            audioEnabled = settings.AudioEnabled
        });

        if (TryRelaunchForPreferredRenderer(settings.Renderer))
        {
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Relaunching for preferred renderer", new
            {
                preferred = settings.Renderer.ToString(),
                current = GetCurrentRendererBackend().ToString()
            });
            return;
        }

        try
        {
            using var game = new Game1();
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Game.Run start");
            game.Run();
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Game.Run end");
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Lifecycle", nameof(Program), nameof(Main), "Unhandled exception from game loop", ex);
            throw;
        }
        finally
        {
            StructuredLog.Shutdown();
        }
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
            StructuredLog.Warn("Lifecycle", nameof(Program), nameof(TryRelaunchForPreferredRenderer), "Preferred renderer unsupported on current OS", new
            {
                preferred = preferred.ToString(),
                current = current.ToString(),
                isWindows = OperatingSystem.IsWindows()
            });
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
        var exeName = preferred == RendererBackend.DirectX ? "TeddyBearSecretAgentInSuit.DX" : "TeddyBearSecretAgentInSuit";
        var preferredSubfolder = preferred == RendererBackend.DirectX ? "DirectX" : "OpenGL";

        // First try the current directory (dev/debug layouts), then try sibling folders under the parent
        // (publish layout: <root>/OpenGL and <root>/DirectX).
        var candidate = Path.Combine(baseDir, exeName + exeExt);
        if (!File.Exists(candidate) && !string.IsNullOrWhiteSpace(parentDir))
        {
            candidate = Path.Combine(parentDir, preferredSubfolder, exeName + exeExt);
        }

        // Backward-compat: older builds used KillTheBrainrot*.exe.
        if (!File.Exists(candidate))
        {
            var legacyExeName = preferred == RendererBackend.DirectX ? "KillTheBrainrot.DX" : "KillTheBrainrot";
            var legacy = Path.Combine(baseDir, legacyExeName + exeExt);
            if (!File.Exists(legacy) && !string.IsNullOrWhiteSpace(parentDir))
            {
                legacy = Path.Combine(parentDir, preferredSubfolder, legacyExeName + exeExt);
            }

            if (File.Exists(legacy))
            {
                candidate = legacy;
            }
        }

        if (!File.Exists(candidate))
        {
            StructuredLog.Warn("Lifecycle", nameof(Program), nameof(TryRelaunchForPreferredRenderer), "Preferred renderer executable not found", new
            {
                preferred = preferred.ToString(),
                current = current.ToString(),
                candidate
            });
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
        catch (Exception ex)
        {
            StructuredLog.Error("Lifecycle", nameof(Program), nameof(TryRelaunchForPreferredRenderer), "Failed to relaunch for preferred renderer", ex, new
            {
                preferred = preferred.ToString(),
                current = current.ToString(),
                candidate
            });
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
