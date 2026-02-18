using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Presentation.UI;

public static class RandomBackgroundAssembler
{
    public static bool TryBuild(GraphicsDevice graphicsDevice, out ParallaxBackground background)
    {
        background = new ParallaxBackground();

        var root = ResolveBackgroundRoot();
        if (root == null)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        var battlegrounds = SafeGetDirectories(root).ToArray();
        if (battlegrounds.Length == 0)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        var battlegroundDir = battlegrounds[Random.Shared.Next(battlegrounds.Length)];
        var variantDir = PickLeafDirectoryWithPngs(battlegroundDir) ?? battlegroundDir;

        var pngs = SafeGetFiles(variantDir, "*.png").ToArray();
        if (pngs.Length == 0)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        var ordered = pngs
            .OrderBy(GetLayerPriority)
            .ThenBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var count = ordered.Length;
        for (var i = 0; i < count; i++)
        {
            var path = ordered[i];
            var texture = LoadTexture(graphicsDevice, path);
            if (texture == null)
            {
                continue;
            }

            var t = count == 1 ? 0f : i / (float)(count - 1);
            var scroll = MathHelper.Lerp(0.02f, 0.30f, t);
            background.AddLayer(texture, scrollFactor: scroll, baseOffset: Vector2.Zero, tint: Color.White);
        }

        return true;
    }

    private static string? ResolveBackgroundRoot()
    {
        // Prefer the app base directory (bin output); fall back to repo-relative current directory.
        var baseDir = AppContext.BaseDirectory;
        var inBin = Path.Combine(baseDir, "Content", "Backgrounds");
        if (Directory.Exists(inBin))
        {
            return inBin;
        }

        var cwd = Directory.GetCurrentDirectory();
        var inCwd = Path.Combine(cwd, "Content", "Backgrounds");
        if (Directory.Exists(inCwd))
        {
            return inCwd;
        }

        return null;
    }

    private static IEnumerable<string> SafeGetDirectories(string path)
    {
        try
        {
            return Directory.GetDirectories(path);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static IEnumerable<string> SafeGetFiles(string path, string pattern)
    {
        try
        {
            return Directory.GetFiles(path, pattern, SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string? PickLeafDirectoryWithPngs(string root)
    {
        // Choose a random leaf directory under root that contains PNGs.
        var leafs = new List<string>();
        CollectLeafsWithPngs(root, leafs);
        if (leafs.Count == 0)
        {
            return null;
        }

        return leafs[Random.Shared.Next(leafs.Count)];
    }

    private static void CollectLeafsWithPngs(string dir, List<string> leafs)
    {
        var subDirs = SafeGetDirectories(dir).ToArray();
        if (subDirs.Length == 0)
        {
            if (SafeGetFiles(dir, "*.png").Any())
            {
                leafs.Add(dir);
            }
            return;
        }

        foreach (var sub in subDirs)
        {
            CollectLeafsWithPngs(sub, leafs);
        }
    }

    private static Texture2D? LoadTexture(GraphicsDevice graphicsDevice, string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Texture2D.FromStream(graphicsDevice, stream);
        }
        catch
        {
            return null;
        }
    }

    private static int GetLayerPriority(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path) ?? string.Empty;
        name = name.ToLowerInvariant();

        // Lower number = drawn first (furthest back).
        if (name.Contains("sky")) return 0;
        if (name == "bg" || name.EndsWith("_bg") || name.Contains("background")) return 1;
        if (name.Contains("mount")) return 2;
        if (name.Contains("hill") || name.Contains("tree")) return 3;
        if (name.Contains("ruins_bg")) return 4;
        if (name.Contains("ruins")) return 5;
        if (name.Contains("city")) return 6;
        if (name.Contains("wall")) return 7;
        if (name.Contains("floor") || name.Contains("stones") || name.Contains("grass")) return 8;
        return 9;
    }
}
