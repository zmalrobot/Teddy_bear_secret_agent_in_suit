using System.Collections.Generic;
using System;
using System.IO;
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
    private readonly Dictionary<string, Song> _fileSongs = new();
    private string? _currentSongKey;
    private string? _currentFileSongPath;
    private SoundEffectInstance? _fileMusicInstance;
    private SoundEffect? _fileMusicEffect;

    private bool _enabled = true;
    private float _masterVolume = 1f;
    private float _musicVolume = 1f;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            if (!_enabled)
            {
                StopSong();
            }
            else
            {
                ApplyMusicVolume();
            }
        }
    }

    public float MasterVolume
    {
        get => _masterVolume;
        set
        {
            _masterVolume = Clamp01(value);
            ApplyMusicVolume();
        }
    }

    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            _musicVolume = Clamp01(value);
            ApplyMusicVolume();
        }
    }

    public void SetVolumes(float masterVolume, float musicVolume)
    {
        _masterVolume = Clamp01(masterVolume);
        _musicVolume = Clamp01(musicVolume);
        ApplyMusicVolume();
    }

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
            effect.Play(Clamp01(volume) * _masterVolume, 0f, 0f);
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
            ApplyMusicVolume();
            MediaPlayer.Play(song);
            _currentSongKey = key;
            _currentFileSongPath = null;
        }
    }

    public void PlaySongFromFile(string filePath, bool loop = true)
    {
        if (!Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var fullPath = Path.GetFullPath(filePath);
        if (_currentFileSongPath != null && string.Equals(_currentFileSongPath, fullPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!File.Exists(fullPath))
        {
            return;
        }

        // DesktopGL commonly supports OGG for Song. MP3 may throw (e.g., "Could not determine container type!").
        try
        {
            if (!_fileSongs.TryGetValue(fullPath, out var song))
            {
                song = Song.FromUri(Path.GetFileNameWithoutExtension(fullPath) ?? "song", new Uri(fullPath));
                _fileSongs[fullPath] = song;
            }

            StopFileMusicInstance();
            MediaPlayer.IsRepeating = loop;
            ApplyMusicVolume();
            MediaPlayer.Play(song);
            _currentFileSongPath = fullPath;
            _currentSongKey = null;
            return;
        }
        catch
        {
            // Fall through to SoundEffect-based playback.
        }

        try
        {
            StopFileMusicInstance();
            using var stream = File.OpenRead(fullPath);
            _fileMusicEffect = SoundEffect.FromStream(stream);
            _fileMusicInstance = _fileMusicEffect.CreateInstance();
            _fileMusicInstance.IsLooped = loop;
            _fileMusicInstance.Volume = _enabled ? _masterVolume * _musicVolume : 0f;
            _fileMusicInstance.Play();
            _currentFileSongPath = fullPath;
            _currentSongKey = null;
        }
        catch
        {
            // Unsupported format or platform limitation. Fail silently (music off) instead of crashing.
        }
    }

    public void StopSong()
    {
        MediaPlayer.Stop();
        _currentSongKey = null;
        _currentFileSongPath = null;
        StopFileMusicInstance();
    }

    private void StopFileMusicInstance()
    {
        if (_fileMusicInstance != null)
        {
            try
            {
                _fileMusicInstance.Stop();
            }
            catch
            {
                // Ignore.
            }

            _fileMusicInstance.Dispose();
            _fileMusicInstance = null;
        }

        if (_fileMusicEffect != null)
        {
            _fileMusicEffect.Dispose();
            _fileMusicEffect = null;
        }
    }

    private void ApplyMusicVolume()
    {
        var volume = _enabled ? _masterVolume * _musicVolume : 0f;
        MediaPlayer.Volume = volume;

        if (_fileMusicInstance != null)
        {
            try
            {
                _fileMusicInstance.Volume = volume;
            }
            catch
            {
                // Ignore.
            }
        }
    }

    private static float Clamp01(float value)
    {
        if (value < 0f) return 0f;
        if (value > 1f) return 1f;
        return value;
    }
}
