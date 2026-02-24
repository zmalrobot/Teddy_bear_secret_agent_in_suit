using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlipBlopClone.Core.Levels;
using Microsoft.Xna.Framework;
using BlipBlopClone.Core;
using BlipBlopClone.Services.Diagnostics;
using Common.Player;

namespace BlipBlopClone.Core.Player;

public static class PlayerProgressCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    public static PlayerProgress Current { get; private set; } = new();

    private static bool _loadedAtLeastOnce;

    public static void EnsureLoadedFromDisk()
    {
        if (_loadedAtLeastOnce)
        {
            return;
        }

        _loadedAtLeastOnce = true;
        Current = TryLoadFromDisk() ?? new PlayerProgress();
    }

    public static bool TryLoadSettingsInto(GameSettings settings)
    {
        try
        {
            var loaded = TryLoadFromDisk();
            if (loaded?.Settings == null)
            {
                StructuredLog.Debug("Persistence", nameof(PlayerProgressCatalog), nameof(TryLoadSettingsInto), "No settings found in progress file");
                return false;
            }

            CopySettings(loaded.Settings, settings);
            StructuredLog.Info("Persistence", nameof(PlayerProgressCatalog), nameof(TryLoadSettingsInto), "Settings loaded", new
            {
                renderer = settings.Renderer.ToString(),
                vsync = settings.VSync,
                maxFramerate = settings.MaxFramerate,
                locale = settings.Locale,
                windowMode = settings.WindowMode.ToString(),
                preferredAdapterIndex = settings.PreferredAdapterIndex,
                audioEnabled = settings.AudioEnabled
            });
            return true;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(PlayerProgressCatalog), nameof(TryLoadSettingsInto), "Failed to load settings", ex);
            return false;
        }
    }

    public static bool TrySaveSettings(GameSettings settings)
    {
        try
        {
            // Ensure Current is populated so we don't wipe out existing progress.
            var loaded = TryLoadFromDisk();
            if (loaded != null)
            {
                Current = loaded;
            }

            Current.Settings ??= new GameSettings();
            CopySettings(settings, Current.Settings);
            var ok = SaveCurrent();
            StructuredLog.Info("Persistence", nameof(PlayerProgressCatalog), nameof(TrySaveSettings), "Settings saved", new { success = ok });
            return ok;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(PlayerProgressCatalog), nameof(TrySaveSettings), "Failed to save settings", ex);
            return false;
        }
    }

    public static bool SaveCurrent()
    {
        return TrySaveToDisk(Current);
    }

    public static void EnsureLoaded(IReadOnlyList<LevelConfig> levels)
    {
        _loadedAtLeastOnce = true;
        var loaded = TryLoadFromDisk();
        if (loaded == null)
        {
            loaded = CreateDefault(levels);
        }

        loaded = Normalize(loaded, levels);
        Current = loaded;
        TrySaveToDisk(Current);
    }

    public static void ApplyToLevels(IReadOnlyList<LevelConfig> levels)
    {
        EnsureLoaded(levels);

        var map = Current.Levels
            .GroupBy(l => l.LevelOrder)
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var level in levels)
        {
            if (map.TryGetValue(level.LevelOrder, out var p))
            {
                level.LevelAvaiable = p.LevelAvaiable;
                level.LevelCurrent = p.LevelCurrent;
            }
            else
            {
                level.LevelAvaiable = false;
                level.LevelCurrent = false;
            }
        }

        // First level is always available.
        if (levels.Count > 0)
        {
            levels[0].LevelAvaiable = true;
        }
    }

    public static bool TrySetCurrentLevel(LevelConfig? currentLevel)
    {
        if (currentLevel == null)
        {
            return false;
        }

        // Caller is responsible for calling EnsureLoaded(levels) before invoking this.

        foreach (var l in Current.Levels)
        {
            l.LevelCurrent = false;
        }

        var entry = Current.Levels.FirstOrDefault(l => l.LevelOrder == currentLevel.LevelOrder);
        if (entry == null)
        {
            entry = new PlayerLevelProgress { LevelOrder = currentLevel.LevelOrder };
            Current.Levels.Add(entry);
        }

        entry.LevelCurrent = true;
        entry.LevelAvaiable = true;

        // Mirror to the passed-in level instance.
        currentLevel.LevelCurrent = true;
        currentLevel.LevelAvaiable = true;

        return SaveCurrent();
    }

    public static bool TryClearCurrentLevel()
    {
        // Caller is responsible for calling EnsureLoaded(levels) before invoking this.
        foreach (var l in Current.Levels)
        {
            l.LevelCurrent = false;
        }

        return SaveCurrent();
    }

    public static bool TrySetLives(int lives)
    {
        // Keep within sane bounds.
        lives = Math.Clamp(lives, 0, 99);
        Current.Lives = lives;
        return SaveCurrent();
    }

    public static bool ResetAllProgress(IReadOnlyList<LevelConfig> levels)
    {
        Current = CreateDefault(levels);
        return SaveCurrent();
    }

    private static PlayerProgress CreateDefault(IReadOnlyList<LevelConfig> levels)
    {
        var ordered = levels.OrderBy(l => l.LevelOrder).ToArray();
        var firstOrder = ordered.Length > 0 ? ordered[0].LevelOrder : 1;

        var p = new PlayerProgress
        {
            LifePoints = 5,
            Lives = 5,
            Levels = new List<PlayerLevelProgress>()
        };

        foreach (var level in ordered)
        {
            p.Levels.Add(new PlayerLevelProgress
            {
                LevelOrder = level.LevelOrder,
                LevelAvaiable = level.LevelOrder == firstOrder,
                LevelCurrent = false
            });
        }

        return p;
    }

    private static PlayerProgress Normalize(PlayerProgress progress, IReadOnlyList<LevelConfig> levels)
    {
        progress.LifePoints = progress.LifePoints <= 0 ? 5 : progress.LifePoints;
        progress.Lives = progress.Lives < 0 ? 0 : progress.Lives;

        progress.Guns ??= new List<PlayerGunConfig>();

        progress.Settings ??= new GameSettings();
        NormalizeSettings(progress.Settings);

        var orderedLevels = levels.OrderBy(l => l.LevelOrder).ToArray();
        if (orderedLevels.Length == 0)
        {
            progress.Levels ??= new List<PlayerLevelProgress>();
            return progress;
        }

        progress.Levels ??= new List<PlayerLevelProgress>();

        // Ensure every known level exists in the progress file.
        var known = new HashSet<int>(orderedLevels.Select(l => l.LevelOrder));
        foreach (var lvl in orderedLevels)
        {
            if (progress.Levels.All(p => p.LevelOrder != lvl.LevelOrder))
            {
                progress.Levels.Add(new PlayerLevelProgress
                {
                    LevelOrder = lvl.LevelOrder,
                    LevelAvaiable = false,
                    LevelCurrent = false
                });
            }
        }

        // Drop unknown levels.
        progress.Levels.RemoveAll(l => !known.Contains(l.LevelOrder));

        // First level always available.
        var firstOrder = orderedLevels[0].LevelOrder;
        var first = progress.Levels.First(l => l.LevelOrder == firstOrder);
        first.LevelAvaiable = true;

        // Any "current" level must be available.
        foreach (var l in progress.Levels)
        {
            if (l.LevelCurrent)
            {
                l.LevelAvaiable = true;
            }
        }

        // Ensure at most one current. If none, that's allowed.
        var currents = progress.Levels.Where(l => l.LevelCurrent).OrderBy(l => l.LevelOrder).ToList();
        if (currents.Count > 0)
        {
            var keep = currents[0].LevelOrder;
            foreach (var l in progress.Levels)
            {
                l.LevelCurrent = l.LevelOrder == keep;
            }
        }

        return progress;
    }

    private static void NormalizeSettings(GameSettings settings)
    {
        if (!Enum.IsDefined(typeof(RendererBackend), settings.Renderer))
        {
            settings.Renderer = RendererBackend.OpenGL;
        }

        // 0 = uncapped, otherwise clamp to a sane range.
        if (settings.MaxFramerate < 0)
        {
            settings.MaxFramerate = 0;
        }
        else if (settings.MaxFramerate > 1000)
        {
            settings.MaxFramerate = 1000;
        }

        settings.MasterVolume = Clamp01(settings.MasterVolume);
        settings.MusicVolume = Clamp01(settings.MusicVolume);
        if (settings.PreferredAdapterIndex < 0)
        {
            settings.PreferredAdapterIndex = 0;
        }

        // Basic resolution sanity.
        if (settings.Resolution.X < 640 || settings.Resolution.Y < 360)
        {
            settings.Resolution = new Point(1280, 720);
        }

        if (string.IsNullOrWhiteSpace(settings.Locale))
        {
            settings.Locale = "en_EN";
        }

        settings.PlayerGun ??= string.Empty;
    }

    private static float Clamp01(float v)
    {
        if (v < 0f) return 0f;
        if (v > 1f) return 1f;
        return v;
    }

    private static void CopySettings(GameSettings source, GameSettings dest)
    {
        dest.Renderer = source.Renderer;
        dest.VSync = source.VSync;
        dest.MaxFramerate = source.MaxFramerate;
        dest.PlayerCharacter = source.PlayerCharacter;
        dest.PlayerGun = source.PlayerGun;
        dest.Locale = source.Locale;
        dest.Resolution = source.Resolution;
        dest.WindowMode = source.WindowMode;
        dest.PreferredAdapterIndex = source.PreferredAdapterIndex;
        dest.AudioEnabled = source.AudioEnabled;
        dest.MasterVolume = source.MasterVolume;
        dest.MusicVolume = source.MusicVolume;
        dest.ShowFps = source.ShowFps;

        NormalizeSettings(dest);
    }

    private static PlayerProgress? TryLoadFromDisk()
    {
        try
        {
            var path = TryEnsurePlayerSaveExists();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<PlayerProgress>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(PlayerProgressCatalog), nameof(TryLoadFromDisk), "Failed to load player progress", ex);
            return null;
        }
    }

    private static bool TrySaveToDisk(PlayerProgress progress)
    {
        try
        {
            var path = FileContentLocator.TryGetPlayerProgressPath(createDirectories: true);
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var json = JsonSerializer.Serialize(progress, JsonOptions);
            File.WriteAllText(path, json);
            return true;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(PlayerProgressCatalog), nameof(TrySaveToDisk), "Failed to save player progress", ex);
            return false;
        }
    }

    public static bool TrySetGunEnabled(string gunName, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(gunName))
        {
            return false;
        }

        // Ensure Current is populated so we don't wipe out existing progress.
        var loaded = TryLoadFromDisk();
        if (loaded != null)
        {
            Current = loaded;
        }

        Current.Guns ??= new List<PlayerGunConfig>();
        var entry = Current.Guns.FirstOrDefault(g => string.Equals(g.Name, gunName, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
        {
            entry = new PlayerGunConfig { Name = gunName };
            Current.Guns.Add(entry);
        }

        entry.Enabled = enabled;
        return SaveCurrent();
    }

    public static bool TryUnlockGun(string gunName)
    {
        return TrySetGunEnabled(gunName, enabled: true);
    }

    private static string? TryEnsurePlayerSaveExists()
    {
        var playerPath = FileContentLocator.TryGetPlayerProgressPath(createDirectories: true);
        if (string.IsNullOrWhiteSpace(playerPath))
        {
            return null;
        }

        if (File.Exists(playerPath))
        {
            return playerPath;
        }

        try
        {
            // Required behavior: if player save doesn't exist, clone the default.
            var def = FileContentLocator.TryGetDefaultPlayerProgressPath();
            if (!string.IsNullOrWhiteSpace(def) && File.Exists(def))
            {
                File.Copy(def, playerPath, overwrite: true);
                return playerPath;
            }
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(PlayerProgressCatalog), nameof(TryEnsurePlayerSaveExists), "Failed to ensure player save exists", ex);
        }

        return playerPath;
    }
}
