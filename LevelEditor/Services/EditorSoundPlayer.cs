using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Audio;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorSoundPlayer : IDisposable
{
    private readonly Dictionary<string, SoundEffect> _cache = new(StringComparer.OrdinalIgnoreCase);

    public bool TryPlay(string filePath, float volume, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(filePath))
        {
            error = "Sound path is empty";
            return false;
        }

        var full = Path.GetFullPath(filePath);
        if (!File.Exists(full))
        {
            error = $"Sound file not found: {full}";
            return false;
        }

        try
        {
            if (!_cache.TryGetValue(full, out var sfx))
            {
                using var stream = File.OpenRead(full);
                sfx = SoundEffect.FromStream(stream);
                _cache[full] = sfx;
            }

            sfx.Play(volume: Math.Clamp(volume, 0f, 1f), pitch: 0f, pan: 0f);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public void Dispose()
    {
        foreach (var kvp in _cache)
        {
            kvp.Value.Dispose();
        }

        _cache.Clear();
    }
}
