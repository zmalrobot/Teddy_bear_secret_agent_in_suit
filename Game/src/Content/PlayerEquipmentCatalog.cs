using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Player;
using Common.Player;

namespace BlipBlopClone.Content;

public static class PlayerEquipmentCatalog
{
    public static IReadOnlyList<PlayerGunConfig> GetConfiguredGuns(bool enabledOnly = true)
    {
        PlayerProgressCatalog.EnsureLoadedFromDisk();

        var guns = PlayerConfigCatalog.Guns ?? new List<PlayerGunConfig>();

        var enabledMap = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var progressGuns = PlayerProgressCatalog.Current?.Guns;
        if (progressGuns != null)
        {
            foreach (var g in progressGuns)
            {
                if (!string.IsNullOrWhiteSpace(g.Name))
                {
                    enabledMap[g.Name] = g.Enabled;
                }
            }
        }

        IEnumerable<PlayerGunConfig> query = guns;
        if (enabledOnly)
        {
            query = query.Where(g => !string.IsNullOrWhiteSpace(g.Name) && enabledMap.TryGetValue(g.Name, out var e) && e);
        }

        return query
            .Where(g => !string.IsNullOrWhiteSpace(g.Path))
            .Select(NormalizeGun)
            .OrderBy(g => ExtractGunSortKeyFromPath(g.Path).primary)
            .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool TryGetDefaultGun(out PlayerGunConfig? gun)
    {
        var guns = GetConfiguredGuns(enabledOnly: true);
        if (guns.Count == 0)
        {
            // Safety fallback: if progress data disables everything, still return a deterministic gun.
            var any = GetConfiguredGuns(enabledOnly: false);
            if (any.Count == 0)
            {
                gun = null;
                return false;
            }

            gun = any[0];
            return true;
        }

        gun = guns[0];
        return true;
    }

    public static bool TryGetGunByPath(string? path, out PlayerGunConfig? gun)
    {
        gun = null;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var guns = GetConfiguredGuns(enabledOnly: true);
        foreach (var g in guns)
        {
            if (string.Equals(g.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                gun = g;
                return true;
            }
        }

        return false;
    }

    public static bool TryLoadGunTexture(GraphicsDevice graphicsDevice, string gunPath, out Texture2D? texture)
    {
        texture = null;

        if (graphicsDevice == null || string.IsNullOrWhiteSpace(gunPath))
        {
            return false;
        }

        try
        {
            var path = ResolveGunContentPath(gunPath);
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

    public static bool TryGetHandIndexFromGunFile(string gunPath, out int handIndex)
    {
        handIndex = 0;
        if (string.IsNullOrWhiteSpace(gunPath))
        {
            return false;
        }

        var name = Path.GetFileNameWithoutExtension(gunPath);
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

    private static (int primary, string rest) ExtractGunSortKeyFromPath(string path)
    {
        // Prefer numeric prefix ordering for names like 10_1.png, 2_1.png, etc.
        if (TryGetHandIndexFromGunFile(path, out var n))
        {
            return (n, path);
        }

        return (int.MaxValue, path);
    }

    private static PlayerGunConfig NormalizeGun(PlayerGunConfig gun)
    {
        gun.Name = string.IsNullOrWhiteSpace(gun.Name)
            ? (Path.GetFileNameWithoutExtension(gun.Path) ?? gun.Path)
            : gun.Name;

        if (gun.FireRate <= 0.01f)
        {
            gun.FireRate = 0.2f;
        }

        return gun;
    }

    private static string ResolveGunContentPath(string configuredPath)
    {
        // Prefer paths relative to Content root, e.g. "Player/Guns/1_1.png".
        var resolved = FileContentLocator.TryResolveContentPath(configuredPath);
        if (!string.IsNullOrWhiteSpace(resolved))
        {
            return resolved;
        }

        // Back-compat: if a bare filename is provided, assume Player/Guns/<file>.
        var fallback = FileContentLocator.TryResolveContentPath(Path.Combine("Player", "Guns", configuredPath));
        return fallback ?? configuredPath;
    }
}
