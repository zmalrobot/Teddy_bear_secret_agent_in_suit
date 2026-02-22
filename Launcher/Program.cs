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
        var preferred = TryLoadPreferredRenderer() ?? RendererBackend.OpenGL;
        if (preferred == RendererBackend.Software)
        {
            preferred = RendererBackend.OpenGL;
        }

        if (preferred == RendererBackend.DirectX && !OperatingSystem.IsWindows())
        {
            preferred = RendererBackend.OpenGL;
        }

        var baseDir = AppContext.BaseDirectory;
        var exeExt = OperatingSystem.IsWindows() ? ".exe" : string.Empty;

        var (subdir, exeName) = preferred switch
        {
            RendererBackend.DirectX => ("DirectX", "TeddyBearSecretAgentInSuit.DX" + exeExt),
            _ => ("OpenGL", "TeddyBearSecretAgentInSuit" + exeExt)
        };

        var targetDir = Path.Combine(baseDir, subdir);
        var targetExe = Path.Combine(targetDir, exeName);

        if (!File.Exists(targetExe))
        {
            // Fallback to OpenGL if the chosen build isn't present.
            targetDir = Path.Combine(baseDir, "OpenGL");
            targetExe = Path.Combine(targetDir, "TeddyBearSecretAgentInSuit" + exeExt);
        }

        // Backward-compat: older builds used KillTheBrainrot*.exe.
        if (!File.Exists(targetExe))
        {
            var legacyExe = preferred == RendererBackend.DirectX ? ("KillTheBrainrot.DX" + exeExt) : ("KillTheBrainrot" + exeExt);
            var legacyDir = Path.Combine(baseDir, subdir);
            var legacyPath = Path.Combine(legacyDir, legacyExe);
            if (File.Exists(legacyPath))
            {
                targetDir = legacyDir;
                targetExe = legacyPath;
            }
            else
            {
                var legacyGlDir = Path.Combine(baseDir, "OpenGL");
                var legacyGlPath = Path.Combine(legacyGlDir, "KillTheBrainrot" + exeExt);
                if (File.Exists(legacyGlPath))
                {
                    targetDir = legacyGlDir;
                    targetExe = legacyGlPath;
                }
            }
        }

        if (!File.Exists(targetExe))
        {
            // Nothing to launch.
            return 1;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = targetExe,
                WorkingDirectory = targetDir,
                UseShellExecute = true
            });

            return 0;
        }
        catch
        {
            return 2;
        }
    }

    private static RendererBackend? TryLoadPreferredRenderer()
    {
        try
        {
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
        catch
        {
            return null;
        }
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
