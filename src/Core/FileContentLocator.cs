using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BlipBlopClone.Core;

public static class FileContentLocator
{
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

    public static IReadOnlyList<string> GetLevelNames()
    {
        var backgroundsRoot = TryGetBackgroundsRoot();
        if (backgroundsRoot == null)
        {
            return Array.Empty<string>();
        }

        try
        {
            return Directory.GetDirectories(backgroundsRoot)
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray()!;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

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
