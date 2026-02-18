using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;

namespace BlipBlopClone.Content;

public static class PlayerEquipmentCatalog
{
    public static IReadOnlyList<string> GetAvailableGunFiles()
    {
        try
        {
            var dir = FileContentLocator.TryResolveContentPath("Player/Guns");
            if (dir == null || !Directory.Exists(dir))
            {
                return Array.Empty<string>();
            }

            var files = Directory.GetFiles(dir, "*.png", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Cast<string>()
                .OrderBy(ExtractGunSortKey)
                .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return files;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static string? TryGetDefaultGunFile()
    {
        var guns = GetAvailableGunFiles();
        return guns.Count > 0 ? guns[0] : null;
    }

    public static bool TryLoadGunTexture(GraphicsDevice graphicsDevice, string gunFileName, out Texture2D? texture)
    {
        texture = null;

        if (graphicsDevice == null || string.IsNullOrWhiteSpace(gunFileName))
        {
            return false;
        }

        try
        {
            var dir = FileContentLocator.TryResolveContentPath("Player/Guns");
            if (dir == null)
            {
                return false;
            }

            var path = Path.Combine(dir, gunFileName);
            if (!File.Exists(path))
            {
                return false;
            }

            using var stream = File.OpenRead(path);
            texture = Texture2D.FromStream(graphicsDevice, stream);
            return texture != null;
        }
        catch
        {
            texture?.Dispose();
            texture = null;
            return false;
        }
    }

    public static bool TryLoadHandTexture(GraphicsDevice graphicsDevice, PlayerCharacter character, int handIndex, out Texture2D? texture)
    {
        texture = null;

        if (graphicsDevice == null || handIndex <= 0)
        {
            return false;
        }

        try
        {
            var handFolder = character switch
            {
                PlayerCharacter.Biker => "1 Biker",
                PlayerCharacter.Punk => "2 Punk",
                PlayerCharacter.Cyborg => "3 Cyborg",
                _ => "1 Biker"
            };

            var dir = FileContentLocator.TryResolveContentPath($"Player/Hands/{handFolder}");
            if (dir == null)
            {
                return false;
            }

            var path = Path.Combine(dir, $"{handIndex}.png");
            if (!File.Exists(path))
            {
                return false;
            }

            using var stream = File.OpenRead(path);
            texture = Texture2D.FromStream(graphicsDevice, stream);
            return texture != null;
        }
        catch
        {
            texture?.Dispose();
            texture = null;
            return false;
        }
    }

    public static bool TryGetHandIndexFromGunFile(string gunFileName, out int handIndex)
    {
        handIndex = 0;
        if (string.IsNullOrWhiteSpace(gunFileName))
        {
            return false;
        }

        var name = Path.GetFileNameWithoutExtension(gunFileName);
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        return int.TryParse(parts[0], out handIndex) && handIndex > 0;
    }

    private static (int primary, string rest) ExtractGunSortKey(string fileName)
    {
        // Prefer numeric prefix ordering for names like 10_1.png, 2_1.png, etc.
        if (TryGetHandIndexFromGunFile(fileName, out var n))
        {
            return (n, fileName);
        }

        return (int.MaxValue, fileName);
    }
}
