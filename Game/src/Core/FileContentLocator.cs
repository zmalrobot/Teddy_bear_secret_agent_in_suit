using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Core;

public static class FileContentLocator
{
    private const string AppDataFolderName = "TeddyBearSecretAgentInSuit";
    private const string LegacyAppDataFolderName = "KillTheBrainrot";
    private static readonly string[] MusicExtensions = { ".wav", ".ogg", ".mp3" };

    public static string? TryGetContentRoot()
    {
        var baseDir = AppContext.BaseDirectory;
        var inBin = Path.Combine(baseDir, "Content");
        if (Directory.Exists(inBin))
        {
            return inBin;
        }

        var cwd = Directory.GetCurrentDirectory();
        var inCwd = Path.Combine(cwd, "Content");
        if (Directory.Exists(inCwd))
        {
            return inCwd;
        }

        return null;
    }

    public static string? TryGetBackgroundsRoot()
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "Backgrounds");
        return Directory.Exists(path) ? path : null;
    }

    public static string? TryGetMusicRoot()
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "Music");
        return Directory.Exists(path) ? path : null;
    }

    public static string? TryGetLevelsRoot()
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "Levels");
        return Directory.Exists(path) ? path : null;
    }

    public static string? TryGetTranslationsRoot()
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "Translations");
        return Directory.Exists(path) ? path : null;
    }

    public static string? TryGetPlayerRoot(bool createIfMissing = false)
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "Player");
        if (Directory.Exists(path))
        {
            return path;
        }

        if (!createIfMissing)
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory(path);
            return path;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(FileContentLocator), nameof(TryGetPlayerRoot), "Failed to create player root directory", ex, new { path });
            return null;
        }
    }

    public static string? TryGetPlayerProgressPath(bool createDirectories = false)
    {
        try
        {
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseDir))
            {
                StructuredLog.Warn("Persistence", nameof(FileContentLocator), nameof(TryGetPlayerProgressPath), "LocalApplicationData path unavailable");
                return null;
            }

            var dir = Path.Combine(baseDir, AppDataFolderName);
            var path = Path.Combine(dir, "player.json");
            if (File.Exists(path))
            {
                return path;
            }

            // Backward-compat: read existing saves from the legacy folder.
            var legacyPath = Path.Combine(baseDir, LegacyAppDataFolderName, "player.json");
            if (!createDirectories && File.Exists(legacyPath))
            {
                return legacyPath;
            }

            if (createDirectories)
            {
                Directory.CreateDirectory(dir);
                return path;
            }

            return File.Exists(legacyPath) ? legacyPath : path;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(FileContentLocator), nameof(TryGetPlayerProgressPath), "Failed to get player progress path", ex, new { createDirectories });
            return null;
        }
    }

    public static string? TryResolveContentPath(string relativeOrAbsolutePath)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsolutePath))
        {
            return null;
        }

        if (Path.IsPathRooted(relativeOrAbsolutePath))
        {
            return relativeOrAbsolutePath;
        }

        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        return Path.Combine(root, relativeOrAbsolutePath);
    }

    // Levels are now driven by JSON configs in Content/Levels.

    public static string? TryFindMusicPath(string baseName)
    {
        if (string.IsNullOrWhiteSpace(baseName))
        {
            return null;
        }

        var musicRoot = TryGetMusicRoot();
        if (musicRoot == null)
        {
            return null;
        }

        foreach (var ext in MusicExtensions)
        {
            var candidate = Path.Combine(musicRoot, baseName + ext);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
