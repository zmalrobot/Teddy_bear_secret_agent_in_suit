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

    private const string SavesFolderName = "Saves";
    private const string PlayerSaveFileName = "player.json";
    private const string DefaultSaveFileName = "default.json";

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

    public static string? TryGetSavesRoot(bool createIfMissing = false)
    {
        var root = TryGetContentRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, SavesFolderName);
        if (Directory.Exists(path))
        {
            return path;
        }

        if (!createIfMissing)
        {
            return path;
        }

        try
        {
            Directory.CreateDirectory(path);
            return path;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(FileContentLocator), nameof(TryGetSavesRoot), "Failed to create saves root directory", ex, new { path });
            return null;
        }
    }

    public static string? TryGetDefaultPlayerProgressPath()
    {
        var root = TryGetSavesRoot(createIfMissing: false);
        if (root == null)
        {
            return null;
        }

        return Path.Combine(root, DefaultSaveFileName);
    }

    public static string? TryGetPlayerProgressPath(bool createDirectories = false)
    {
        var root = TryGetSavesRoot(createIfMissing: createDirectories);
        if (root == null)
        {
            return null;
        }

        return Path.Combine(root, PlayerSaveFileName);
    }

    public static string? TryGetLegacyPlayerProgressPath()
    {
        try
        {
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseDir))
            {
                return null;
            }

            var primary = Path.Combine(baseDir, AppDataFolderName, "player.json");
            if (File.Exists(primary))
            {
                return primary;
            }

            var legacy = Path.Combine(baseDir, LegacyAppDataFolderName, "player.json");
            return File.Exists(legacy) ? legacy : null;
        }
        catch
        {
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
