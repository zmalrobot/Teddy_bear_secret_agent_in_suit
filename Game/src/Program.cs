using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Player;
using BlipBlopClone.Services.Diagnostics;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var safeArgs = args ?? Array.Empty<string>();

        StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Process start", new
        {
            os = Environment.OSVersion.ToString(),
            isWindows = OperatingSystem.IsWindows(),
            processPath = Environment.ProcessPath,
            baseDir = AppContext.BaseDirectory,
            rendererBackend = GetCurrentRendererBackend().ToString(),
            args = safeArgs.Length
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

        // Linux/macOS: "Software" means "force software OpenGL" (Mesa llvmpipe / similar).
        // Must be set before creating the graphics device.
        if (!OperatingSystem.IsWindows() && settings.Renderer == RendererBackend.Software)
        {
            Environment.SetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE", "1");
            Environment.SetEnvironmentVariable("MESA_LOADER_DRIVER_OVERRIDE", "llvmpipe");
        }

        if (TryRelaunchForPreferredRenderer(settings.Renderer))
        {
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Relaunching for preferred renderer", new
            {
                preferred = settings.Renderer.ToString(),
                current = GetCurrentRendererBackend().ToString()
            });
            return 0;
        }

        try
        {
            using var game = new Game1();
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Game.Run start");
            game.Run();
            StructuredLog.Info("Lifecycle", nameof(Program), nameof(Main), "Game.Run end");
            return 0;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Lifecycle", nameof(Program), nameof(Main), "Unhandled exception from game loop", ex);

            if (TryRelaunchWithSoftwareOpenGlFallback(ex, safeArgs))
            {
                StructuredLog.Warn("Lifecycle", nameof(Program), nameof(Main), "Relaunched with software OpenGL fallback");
                return 0;
            }

            if (Debugger.IsAttached)
            {
                throw;
            }

            return 1;
        }
        finally
        {
            StructuredLog.Shutdown();
        }
    }

    private static bool TryRelaunchWithSoftwareOpenGlFallback(Exception ex, string[] args)
    {
        // DesktopGL on Linux/macOS can sometimes fail to create a hardware-accelerated OpenGL context.
        // If this happens, try one relaunch with Mesa software rendering forced.
        if (OperatingSystem.IsWindows())
        {
            return false;
        }

        // Avoid loops.
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TBSAAS_SOFTWARE_GL_RELAUNCH")))
        {
            return false;
        }

        if (!IsGraphicsInitializationFailure(ex))
        {
            return false;
        }

        if (!TryGetSelfLaunchCommand(args, out var fileName, out var argumentList))
        {
            return false;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory
            };

            foreach (var a in argumentList)
            {
                psi.ArgumentList.Add(a);
            }

            psi.Environment["TBSAAS_SOFTWARE_GL_RELAUNCH"] = "1";
            psi.Environment["LIBGL_ALWAYS_SOFTWARE"] = "1";
            psi.Environment.TryAdd("MESA_LOADER_DRIVER_OVERRIDE", "llvmpipe");

            Process.Start(psi);
            return true;
        }
        catch (Exception startEx)
        {
            StructuredLog.Error("Lifecycle", nameof(Program), nameof(TryRelaunchWithSoftwareOpenGlFallback), "Failed to relaunch with software OpenGL fallback", startEx);
            return false;
        }
    }

    private static bool TryGetSelfLaunchCommand(string[] args, out string fileName, out string[] argumentList)
    {
        fileName = string.Empty;
        argumentList = Array.Empty<string>();

        var processPath = Environment.ProcessPath;
        var processName = string.Empty;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            processName = Path.GetFileNameWithoutExtension(processPath) ?? string.Empty;
        }

        // Framework-dependent launches (including `dotnet run`) look like: dotnet <app>.dll
        if (string.Equals(processName, "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            var entry = Assembly.GetEntryAssembly()?.Location;
            if (string.IsNullOrWhiteSpace(entry))
            {
                entry = typeof(Program).Assembly.Location;
            }

            if (string.IsNullOrWhiteSpace(entry) || !File.Exists(entry))
            {
                return false;
            }

            fileName = "dotnet";
            var list = new string[1 + (args?.Length ?? 0)];
            list[0] = entry;
            if (args is { Length: > 0 })
            {
                Array.Copy(args, 0, list, 1, args.Length);
            }
            argumentList = list;
            return true;
        }

        // Apphost publish (Windows .exe, Linux/macOS no extension).
        if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
        {
            fileName = processPath;
            argumentList = args ?? Array.Empty<string>();
            return true;
        }

        return false;
    }

    private static bool IsGraphicsInitializationFailure(Exception ex)
    {
        if (ex is NoSuitableGraphicsDeviceException)
        {
            return true;
        }

        var msg = ex.ToString();
        if (msg.Contains("NoSuitableGraphicsDevice", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("No suitable graphics device", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("OpenGL", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("GLX", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("EGL", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("SDL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return ex.InnerException != null && IsGraphicsInitializationFailure(ex.InnerException);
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
        // - Windows apphost: ".exe"
        // - Linux/macOS apphost: "" (no extension)
        // - Framework-dependent launch: ".dll" (don't relaunch)
        if (!string.IsNullOrEmpty(ext) && !string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var exeExt = ext;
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
