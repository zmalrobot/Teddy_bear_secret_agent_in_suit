using System;
using System.Collections.Generic;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Services.Audio;
using BlipBlopClone.Services.Diagnostics;
using Microsoft.Xna.Framework.Audio;

namespace BlipBlopClone.Content;

public static class PlayerSoundEffectCatalog
{
    public const string KeyJump = "player_jump";
    public const string KeyShoot = "player_shoot";
    public const string KeyHit = "player_hit";
    public const string KeyDead = "player_dead";

    private const string Folder = "SounEffects/Player";

    public static IReadOnlyList<SoundEffectCatalogEntry> GetAllEntries() => new[]
    {
        new SoundEffectCatalogEntry(KeyJump, Path.Combine(Folder, "Jump.wav")),
        new SoundEffectCatalogEntry(KeyShoot, Path.Combine(Folder, "Shoot.wav")),
        new SoundEffectCatalogEntry(KeyHit, Path.Combine(Folder, "Hit.wav")),
        new SoundEffectCatalogEntry(KeyDead, Path.Combine(Folder, "Dead.wav")),
    };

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

    private static void Register(SoundManager soundManager, string key, string relativePath)
    {
        var abs = FileContentLocator.TryResolveContentPath(relativePath);
        if (abs == null)
        {
            StructuredLog.Warn("Audio", nameof(PlayerSoundEffectCatalog), nameof(Register), "Content root not found; cannot register player SFX", new { key, relativePath });
            return;
        }

        if (!File.Exists(abs))
        {
            StructuredLog.Warn("Audio", nameof(PlayerSoundEffectCatalog), nameof(Register), "Player SFX file missing", new { key, relativePath, abs });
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
            StructuredLog.Error("Audio", nameof(PlayerSoundEffectCatalog), nameof(Register), "Failed to load/register player SFX", ex, new { key, relativePath, abs });
        }
    }
}
