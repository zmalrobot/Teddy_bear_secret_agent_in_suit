using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlipBlopClone.Core.Levels;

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

    public static bool SaveCurrent()
    {
        return TrySaveToDisk(Current);
    }

    public static void EnsureLoaded(IReadOnlyList<LevelConfig> levels)
    {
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

    private static PlayerProgress? TryLoadFromDisk()
    {
        try
        {
            var path = FileContentLocator.TryGetPlayerProgressPath();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<PlayerProgress>(json, JsonOptions);
        }
        catch
        {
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
        catch
        {
            return false;
        }
    }
}
