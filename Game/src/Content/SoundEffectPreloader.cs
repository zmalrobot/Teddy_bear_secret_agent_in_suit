using System;
using System.Collections.Generic;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Services.Audio;
using BlipBlopClone.Services.Diagnostics;
using Microsoft.Xna.Framework.Audio;

namespace BlipBlopClone.Content;

public readonly record struct SoundEffectCatalogEntry(string Key, string RelativePath);

public readonly record struct PendingSoundEffect(string Key, byte[] WavBytes);

public static class SoundEffectPreloader
{
    public static List<PendingSoundEffect> LoadAllSoundEffectBytesFromDisk()
    {
        var pending = new List<PendingSoundEffect>();
        IReadOnlyList<SoundEffectCatalogEntry> entries;

        try
        {
            entries = BuildAllEntries();
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "Failed to build SFX load plan", ex);
            return pending;
        }

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.RelativePath))
            {
                continue;
            }

            var abs = FileContentLocator.TryResolveContentPath(entry.RelativePath);
            if (abs == null)
            {
                StructuredLog.Warn("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "Content root not found; cannot preload SFX", new { entry.Key, entry.RelativePath });
                continue;
            }

            if (!File.Exists(abs))
            {
                StructuredLog.Warn("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "SFX file missing", new { entry.Key, entry.RelativePath, abs });
                continue;
            }

            try
            {
                // Reading bytes is safe off-thread; SoundEffect creation is done on the main thread.
                var bytes = File.ReadAllBytes(abs);
                if (bytes.Length == 0)
                {
                    StructuredLog.Warn("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "SFX file empty", new { entry.Key, entry.RelativePath, abs });
                    continue;
                }

                pending.Add(new PendingSoundEffect(entry.Key, bytes));
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "Failed to read SFX bytes", ex, new { entry.Key, entry.RelativePath, abs });
            }
        }

        StructuredLog.Info("Audio", nameof(SoundEffectPreloader), nameof(LoadAllSoundEffectBytesFromDisk), "SFX bytes preloaded", new { count = pending.Count });
        return pending;
    }

    public static int ApplyToSoundManager(SoundManager soundManager, IReadOnlyList<PendingSoundEffect> pending)
    {
        if (soundManager == null)
        {
            throw new ArgumentNullException(nameof(soundManager));
        }

        if (pending == null || pending.Count == 0)
        {
            return 0;
        }

        var applied = 0;
        foreach (var item in pending)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || item.WavBytes == null || item.WavBytes.Length == 0)
            {
                continue;
            }

            try
            {
                using var ms = new MemoryStream(item.WavBytes, writable: false);
                var effect = SoundEffect.FromStream(ms);
                soundManager.RegisterSoundEffect(item.Key, effect);
                applied++;
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Audio", nameof(SoundEffectPreloader), nameof(ApplyToSoundManager), "Failed to create/register SoundEffect", ex, new { item.Key });
            }
        }

        StructuredLog.Info("Audio", nameof(SoundEffectPreloader), nameof(ApplyToSoundManager), "SFX applied", new { applied });
        return applied;
    }

    private static IReadOnlyList<SoundEffectCatalogEntry> BuildAllEntries()
    {
        var list = new List<SoundEffectCatalogEntry>();
        list.AddRange(PlayerSoundEffectCatalog.GetAllEntries());
        list.AddRange(EnemySoundEffectCatalog.GetAllEntries());
        return list;
    }
}
