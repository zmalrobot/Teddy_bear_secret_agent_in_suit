using System.Collections.Generic;
using System;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;
using BlipBlopClone.Services.Diagnostics;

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
            StructuredLog.Info("Audio", nameof(SoundManager), nameof(Enabled), "Audio enabled changed", new { enabled = _enabled });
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
            StructuredLog.Info("Audio", nameof(SoundManager), nameof(MasterVolume), "Master volume changed", new { masterVolume = _masterVolume });
            ApplyMusicVolume();
        }
    }

    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            _musicVolume = Clamp01(value);
            StructuredLog.Info("Audio", nameof(SoundManager), nameof(MusicVolume), "Music volume changed", new { musicVolume = _musicVolume });
            ApplyMusicVolume();
        }
    }

    public void SetVolumes(float masterVolume, float musicVolume)
    {
        _masterVolume = Clamp01(masterVolume);
        _musicVolume = Clamp01(musicVolume);
        StructuredLog.Info("Audio", nameof(SoundManager), nameof(SetVolumes), "Volumes set", new { masterVolume = _masterVolume, musicVolume = _musicVolume });
        ApplyMusicVolume();
    }

    public void RegisterSoundEffect(string key, SoundEffect soundEffect)
    {
        _soundEffects[key] = soundEffect;
        StructuredLog.Debug("Audio", nameof(SoundManager), nameof(RegisterSoundEffect), "SFX registered", new { key });
    }

    public void RegisterSong(string key, Song song)
    {
        _songs[key] = song;
        StructuredLog.Debug("Audio", nameof(SoundManager), nameof(RegisterSong), "Song registered", new { key });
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

            if (StructuredLog.ShouldLogEveryNFrames($"Audio.SFX.{key}", 10))
            {
                StructuredLog.Debug("Audio", nameof(SoundManager), nameof(PlaySoundEffect), "Play SFX", new
                {
                    key,
                    requestedVolume = volume,
                    appliedVolume = Clamp01(volume) * _masterVolume
                });
            }
        }
        else
        {
            if (StructuredLog.ShouldLogEveryNFrames("Audio.SFX.Missing", 120))
            {
                StructuredLog.Warn("Audio", nameof(SoundManager), nameof(PlaySoundEffect), "SFX key not registered", new { key });
            }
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

            StructuredLog.Info("Audio", nameof(SoundManager), nameof(PlaySong), "Play song", new
            {
                key,
                loop
            });
        }
        else
        {
            StructuredLog.Warn("Audio", nameof(SoundManager), nameof(PlaySong), "Song key not registered", new { key });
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
            StructuredLog.Warn("Audio", nameof(SoundManager), nameof(PlaySongFromFile), "Song file does not exist", new { filePath = fullPath, loop });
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

            StructuredLog.Info("Audio", nameof(SoundManager), nameof(PlaySongFromFile), "Play song from file via MediaPlayer", new
            {
                filePath = fullPath,
                loop
            });
            return;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Audio", nameof(SoundManager), nameof(PlaySongFromFile), "Song.FromUri/MediaPlayer playback failed; falling back to SoundEffect instance", ex, new
            {
                filePath = fullPath,
                loop
            });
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

            StructuredLog.Info("Audio", nameof(SoundManager), nameof(PlaySongFromFile), "Play song from file via SoundEffect instance", new
            {
                filePath = fullPath,
                loop
            });
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Audio", nameof(SoundManager), nameof(PlaySongFromFile), "Unsupported music format or platform limitation; music disabled for this file", ex, new
            {
                filePath = fullPath,
                loop
            });
            // Unsupported format or platform limitation. Fail silently (music off) instead of crashing.
        }
    }

    public void StopSong()
    {
        MediaPlayer.Stop();
        _currentSongKey = null;
        _currentFileSongPath = null;
        StopFileMusicInstance();

        StructuredLog.Info("Audio", nameof(SoundManager), nameof(StopSong), "Stop song");
    }

    private void StopFileMusicInstance()
    {
        if (_fileMusicInstance != null)
        {
            try
            {
                _fileMusicInstance.Stop();
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Audio", nameof(SoundManager), nameof(StopFileMusicInstance), "Failed to stop file music instance", ex);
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
            catch (Exception ex)
            {
                StructuredLog.Error("Audio", nameof(SoundManager), nameof(ApplyMusicVolume), "Failed to apply volume to file music instance", ex, new { volume });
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
