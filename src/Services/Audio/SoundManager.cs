using System.Collections.Generic;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;

namespace BlipBlopClone.Services.Audio;

/// <summary>
/// Central sound facade. Allows states and systems to trigger SFX without knowing about content pipeline internals.
/// </summary>
public sealed class SoundManager
{
    private readonly Dictionary<string, SoundEffect> _soundEffects = new();
    private readonly Dictionary<string, Song> _songs = new();
    private string? _currentSongKey;

    public bool Enabled { get; set; } = true;

    public void RegisterSoundEffect(string key, SoundEffect soundEffect)
    {
        _soundEffects[key] = soundEffect;
    }

    public void RegisterSong(string key, Song song)
    {
        _songs[key] = song;
    }

    public void PlaySoundEffect(string key, float volume = 1f)
    {
        if (!Enabled)
        {
            return;
        }

        if (_soundEffects.TryGetValue(key, out var effect))
        {
            effect.Play(volume, 0f, 0f);
        }
    }

    public void PlaySong(string key, bool loop = true)
    {
        if (!Enabled)
        {
            return;
        }

        if (_currentSongKey == key)
        {
            return;
        }

        if (_songs.TryGetValue(key, out var song))
        {
            MediaPlayer.IsRepeating = loop;
            MediaPlayer.Play(song);
            _currentSongKey = key;
        }
    }

    public void StopSong()
    {
        MediaPlayer.Stop();
        _currentSongKey = null;
    }
}
