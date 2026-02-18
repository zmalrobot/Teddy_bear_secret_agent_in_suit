using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;

namespace BlipBlopClone.Presentation.UI;

public static class RandomBackgroundAssembler
{
    public static bool TryBuild(GraphicsDevice graphicsDevice, out ParallaxBackground background)
    {
        background = new ParallaxBackground();

        var root = FileContentLocator.TryGetBackgroundsRoot();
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
        return TryBuildFromBattlegroundDir(graphicsDevice, battlegroundDir, out background);
    }

    public static bool TryBuildFromBackgroundPath(GraphicsDevice graphicsDevice, string backgroundFolderPath, out ParallaxBackground background)
    {
        background = new ParallaxBackground();

        if (string.IsNullOrWhiteSpace(backgroundFolderPath))
        {
            background.Dispose();
            background = null!;
            return false;
        }

        var battlegroundDir = FileContentLocator.TryResolveContentPath(backgroundFolderPath);
        if (battlegroundDir == null)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        if (!Directory.Exists(battlegroundDir))
        {
            background.Dispose();
            background = null!;
            return false;
        }

        return TryBuildFromBattlegroundDir(graphicsDevice, battlegroundDir, out background);
    }

    private static bool TryBuildFromBattlegroundDir(GraphicsDevice graphicsDevice, string battlegroundDir, out ParallaxBackground background)
    {
        background = new ParallaxBackground();

        // Background layers (parallax) live under "Background".
        var backgroundDir = TryGetBackgroundDir(battlegroundDir);
        if (backgroundDir == null)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        var variantDir = PickLeafDirectoryWithPngs(backgroundDir) ?? backgroundDir;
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
        var layersAdded = 0;
        for (var i = 0; i < count; i++)
        {
            var path = ordered[i];
            var texture = LoadTexture(graphicsDevice, path);
            if (texture == null)
            {
                continue;
            }

            var t = count == 1 ? 0f : i / (float)(count - 1);
            var scroll = MathHelper.Lerp(0.02f, 0.26f, t);
            background.AddLayer(texture, scrollFactor: scroll, baseOffset: Vector2.Zero, tint: Color.White);
            layersAdded++;
        }

        if (layersAdded == 0)
        {
            background.Dispose();
            background = null!;
            return false;
        }

        return true;
    }

    private static string? TryGetBackgroundDir(string battlegroundDir)
    {
        // Support the desired "Background" folder and a common misspelling found in some packs.
        var desired = Path.Combine(battlegroundDir, "Background");
        if (Directory.Exists(desired))
        {
            return desired;
        }

        var misspelled = Path.Combine(battlegroundDir, "Backgound");
        return Directory.Exists(misspelled) ? misspelled : null;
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

        // Prefer explicit numeric ordering if the user renamed layers like "00_sky", "10_mountains", "90_fg".
        // Lower number = further back.
        var match = Regex.Match(name, "^(?<n>\\d{1,3})[ _-]");
        if (match.Success && int.TryParse(match.Groups["n"].Value, out var n))
        {
            return n;
        }

        // Lower number = drawn first (furthest back).
        if (name.Contains("sky")) return 0;
        if (name == "bg" || name.EndsWith("_bg") || name.Contains("background") || name.Contains("back")) return 1;
        if (name.Contains("mount") || name.Contains("mountain")) return 2;
        if (name.Contains("hill") || name.Contains("tree") || name.Contains("cloud")) return 3;
        if (name.Contains("ruins_bg")) return 4;
        if (name.Contains("ruins")) return 5;
        if (name.Contains("city") || name.Contains("build")) return 6;
        if (name.Contains("wall") || name.Contains("column")) return 7;
        if (name.Contains("floor") || name.Contains("stone") || name.Contains("grass") || name.Contains("ground")) return 8;
        if (name.Contains("fg") || name.Contains("front")) return 90;
        return 50;
    }
}
