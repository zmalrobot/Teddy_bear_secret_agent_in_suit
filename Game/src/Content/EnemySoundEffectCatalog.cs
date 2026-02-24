using System;
using System.Collections.Generic;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Services.Audio;
using BlipBlopClone.Services.Diagnostics;
using Microsoft.Xna.Framework.Audio;

namespace BlipBlopClone.Content;

public static class EnemySoundEffectCatalog
{
    private const string EnemyContentFolder = "Enemies";
    private const string SfxFolder = "SounEffects/Enemies";

    public static IReadOnlyList<SoundEffectCatalogEntry> GetAllEntries()
    {
        var list = new List<SoundEffectCatalogEntry>();

        var enemiesRoot = FileContentLocator.TryResolveContentPath(EnemyContentFolder);
        if (enemiesRoot == null || !Directory.Exists(enemiesRoot))
        {
            StructuredLog.Warn("Audio", nameof(EnemySoundEffectCatalog), nameof(GetAllEntries), "Enemies content root not found; cannot enumerate enemy SFX", new { enemiesRoot });
            return list;
        }

        foreach (var dir in Directory.GetDirectories(enemiesRoot))
        {
            var typeFolder = Path.GetFileName(dir);
            if (string.IsNullOrWhiteSpace(typeFolder))
            {
                continue;
            }

            list.AddRange(GetTypeEntries(typeFolder));
        }

        return list;
    }

    public static void RegisterAll(SoundManager soundManager)
    {
        if (soundManager == null)
        {
            throw new ArgumentNullException(nameof(soundManager));
        }

        foreach (var entry in GetAllEntries())
        {
            Register(soundManager, entry.Key, entry.RelativePath);
        }
    }

    public static void RegisterType(SoundManager soundManager, string enemyTypeFolder)
    {
        if (soundManager == null)
        {
            throw new ArgumentNullException(nameof(soundManager));
        }

        if (string.IsNullOrWhiteSpace(enemyTypeFolder))
        {
            return;
        }

        foreach (var entry in GetTypeEntries(enemyTypeFolder))
        {
            Register(soundManager, entry.Key, entry.RelativePath);
        }
    }

    private static IReadOnlyList<SoundEffectCatalogEntry> GetTypeEntries(string enemyTypeFolder)
    {
        if (string.IsNullOrWhiteSpace(enemyTypeFolder))
        {
            return Array.Empty<SoundEffectCatalogEntry>();
        }

        return new[]
        {
            new SoundEffectCatalogEntry(KeyJump(enemyTypeFolder), Path.Combine(SfxFolder, enemyTypeFolder, "Jump.wav")),
            new SoundEffectCatalogEntry(KeyShoot(enemyTypeFolder), Path.Combine(SfxFolder, enemyTypeFolder, "Shoot.wav")),
            new SoundEffectCatalogEntry(KeyHit(enemyTypeFolder), Path.Combine(SfxFolder, enemyTypeFolder, "Hit.wav")),
            new SoundEffectCatalogEntry(KeyDead(enemyTypeFolder), Path.Combine(SfxFolder, enemyTypeFolder, "Dead.wav")),
        };
    }

    public static string KeyJump(string enemyTypeFolder) => BuildKey(enemyTypeFolder, "jump");
    public static string KeyShoot(string enemyTypeFolder) => BuildKey(enemyTypeFolder, "shoot");
    public static string KeyHit(string enemyTypeFolder) => BuildKey(enemyTypeFolder, "hit");
    public static string KeyDead(string enemyTypeFolder) => BuildKey(enemyTypeFolder, "dead");

    public static string KeyJump(Enemy enemy) => KeyJump(ResolveFolder(enemy));
    public static string KeyShoot(Enemy enemy) => KeyShoot(ResolveFolder(enemy));
    public static string KeyHit(Enemy enemy) => KeyHit(ResolveFolder(enemy));
    public static string KeyDead(Enemy enemy) => KeyDead(ResolveFolder(enemy));

    private static string ResolveFolder(Enemy enemy)
    {
        if (enemy == null)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(enemy.ContentTypeFolderName)
            ? enemy.GetType().Name
            : enemy.ContentTypeFolderName;
    }

    private static string BuildKey(string enemyTypeFolder, string action)
    {
        // Avoid spaces/separators bleeding into the key.
        var safeType = SanitizeKeyToken(enemyTypeFolder);
        var safeAction = SanitizeKeyToken(action);
        return $"enemy_{safeType}_{safeAction}";
    }

    private static string SanitizeKeyToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        Span<char> buffer = stackalloc char[value.Length];
        var len = 0;
        foreach (var ch in value.Trim())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
            {
                buffer[len++] = char.ToLowerInvariant(ch);
            }
            else
            {
                buffer[len++] = '_';
            }
        }

        return new string(buffer[..len]);
    }

    private static void Register(SoundManager soundManager, string key, string relativePath)
    {
        var abs = FileContentLocator.TryResolveContentPath(relativePath);
        if (abs == null)
        {
            StructuredLog.Warn("Audio", nameof(EnemySoundEffectCatalog), nameof(Register), "Content root not found; cannot register enemy SFX", new { key, relativePath });
            return;
        }

        if (!File.Exists(abs))
        {
            StructuredLog.Warn("Audio", nameof(EnemySoundEffectCatalog), nameof(Register), "Enemy SFX file missing", new { key, relativePath, abs });
            return;
        }

        try
        {
            using var stream = File.OpenRead(abs);
            var effect = SoundEffect.FromStream(stream);
            soundManager.RegisterSoundEffect(key, effect);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Audio", nameof(EnemySoundEffectCatalog), nameof(Register), "Failed to load/register enemy SFX", ex, new { key, relativePath, abs });
        }
    }
}
