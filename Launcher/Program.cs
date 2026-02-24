using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace KillTheBrainrot.Launcher;

public enum RendererBackend
{
    Software = 0,
    OpenGL = 1,
    DirectX = 2
}

public static class Program
{
    public static int Main(string[] args)
    {
        var baseDir = AppContext.BaseDirectory;
        var preferred = TryLoadPreferredRenderer(baseDir) ?? RendererBackend.OpenGL;
        var forceSoftwareGl = preferred == RendererBackend.Software && !OperatingSystem.IsWindows();
        if (preferred == RendererBackend.Software)
        {
            preferred = RendererBackend.OpenGL;
        }

        if (preferred == RendererBackend.DirectX && !OperatingSystem.IsWindows())
        {
            preferred = RendererBackend.OpenGL;
        }

        var target = ResolveGameExecutable(baseDir, preferred);
        if (target == null)
        {
            // Nothing to launch.
            return 1;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = target.Value.exePath,
                WorkingDirectory = target.Value.workingDir,
                UseShellExecute = OperatingSystem.IsWindows()
            };

            if (forceSoftwareGl)
            {
                // Best-effort Mesa software OpenGL forcing.
                psi.Environment["LIBGL_ALWAYS_SOFTWARE"] = "1";
                psi.Environment.TryAdd("MESA_LOADER_DRIVER_OVERRIDE", "llvmpipe");
            }

            Process.Start(psi);

            return 0;
        }
        catch
        {
            return 2;
        }
    }

    private static (string exePath, string workingDir)? ResolveGameExecutable(string baseDir, RendererBackend preferred)
    {
        if (string.IsNullOrWhiteSpace(baseDir) || !Directory.Exists(baseDir))
        {
            return null;
        }

        var exeExt = OperatingSystem.IsWindows() ? ".exe" : string.Empty;

        // Required behavior:
        // - Windows: launch Game.exe
        // - Linux: launch ./Game
        // We keep fallbacks for existing names and folder layouts.
        var baseNames = new[]
        {
            "Game",
            "TeddyBearSecretAgentInSuit",
            "KillTheBrainrot"
        };

        // Try preferred build layout first (publish layout typically uses <base>/OpenGL and <base>/DirectX).
        // Linux builds should be DesktopGL only, but we don't assume folder layout.
        var preferredDirs = preferred switch
        {
            RendererBackend.DirectX => new[] { Path.Combine(baseDir, "DirectX"), baseDir },
            _ => new[] { Path.Combine(baseDir, "OpenGL"), baseDir }
        };

        // DirectX-only base name variants.
        var dxSuffixes = new[] { ".DX" };

        foreach (var dir in preferredDirs)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (var name in baseNames)
            {
                if (preferred == RendererBackend.DirectX)
                {
                    foreach (var suffix in dxSuffixes)
                    {
                        var candidate = Path.Combine(dir, name + suffix + exeExt);
                        if (File.Exists(candidate))
                        {
                            return (candidate, dir);
                        }
                    }
                }

                var glCandidate = Path.Combine(dir, name + exeExt);
                if (File.Exists(glCandidate))
                {
                    return (glCandidate, dir);
                }
            }
        }

        // Fallback to OpenGL if DirectX requested but missing.
        if (preferred == RendererBackend.DirectX)
        {
            return ResolveGameExecutable(baseDir, RendererBackend.OpenGL);
        }

        return null;
    }

    private static RendererBackend? TryLoadPreferredRenderer(string baseDir)
    {
        try
        {
            // New location: <install>/Content/Saves/player.json
            if (!string.IsNullOrWhiteSpace(baseDir))
            {
                var inContent = Path.Combine(baseDir, "Content", "Saves", "player.json");
                if (File.Exists(inContent))
                {
                    return TryParseRendererFromPlayerSave(inContent);
                }
            }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local))
            {
                return null;
            }

            var path = Path.Combine(local, "TeddyBearSecretAgentInSuit", "player.json");
            if (!File.Exists(path))
            {
                path = Path.Combine(local, "KillTheBrainrot", "player.json");
                if (!File.Exists(path))
                {
                    return null;
                }
            }

            return TryParseRendererFromPlayerSave(path);
        }
        catch
        {
            return null;
        }
    }

    private static RendererBackend? TryParseRendererFromPlayerSave(string path)
    {
        using var stream = File.OpenRead(path);
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });

        if (!doc.RootElement.TryGetProperty("Settings", out var settings))
        {
            return null;
        }

        if (!TryGetPropertyCaseInsensitive(settings, "Renderer", out var rendererProp))
        {
            return null;
        }

        if (rendererProp.ValueKind == JsonValueKind.Number && rendererProp.TryGetInt32(out var n))
        {
            return Enum.IsDefined(typeof(RendererBackend), n) ? (RendererBackend)n : null;
        }

        if (rendererProp.ValueKind == JsonValueKind.String)
        {
            var s = rendererProp.GetString();
            if (Enum.TryParse<RendererBackend>(s, ignoreCase: true, out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
