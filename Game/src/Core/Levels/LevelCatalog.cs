using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlipBlopClone.Core.Player;

namespace BlipBlopClone.Core.Levels;

public static class LevelCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<LevelConfig> LoadAllLevels()
    {
        var ordered = LoadAllLevelsInternal();
        PlayerProgressCatalog.ApplyToLevels(ordered);
        return ordered;
    }

    private static LevelConfig[] LoadAllLevelsInternal()
    {
        var levelsRoot = FileContentLocator.TryGetLevelsRoot();
        if (levelsRoot == null)
        {
            return Array.Empty<LevelConfig>();
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(levelsRoot, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return Array.Empty<LevelConfig>();
        }

        var levels = new List<LevelConfig>();
        foreach (var file in files)
        {
            var config = TryLoad(file);
            if (config != null)
            {
                levels.Add(config);
            }
        }

        return levels
            .OrderBy(l => l.LevelOrder)
            .ThenBy(l => l.LevelName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static LevelConfig? GetFirstLevelOrNull()
    {
        var levels = LoadAllLevels();
        return levels.Count > 0 ? levels[0] : null;
    }

    public static LevelConfig? GetCurrentLevelOrNull()
    {
        var levels = LoadAllLevels();
        return levels.FirstOrDefault(l => l.LevelCurrent);
    }

    private static LevelConfig? TryLoad(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath);
            var config = JsonSerializer.Deserialize<LevelConfig>(json, JsonOptions);
            if (config == null)
            {
                return null;
            }

            config.SourceFilePath = filePath;

            // Minimal validation
            if (config.LevelOrder <= 0)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(config.LevelName))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(config.LevelBackground))
            {
                return null;
            }

            return config;
        }
        catch
        {
            return null;
        }
    }

    public static bool TrySetLevelAvaiable(LevelConfig? level, bool value)
    {
        if (level == null)
        {
            return false;
        }

        // First level is always available.
        if (level.LevelOrder <= 1)
        {
            level.LevelAvaiable = true;
            return true;
        }

        var levels = LoadAllLevelsInternal();
        PlayerProgressCatalog.EnsureLoaded(levels);

        var entry = PlayerProgressCatalog.Current.Levels.FirstOrDefault(l => l.LevelOrder == level.LevelOrder);
        if (entry == null)
        {
            entry = new PlayerLevelProgress { LevelOrder = level.LevelOrder };
            PlayerProgressCatalog.Current.Levels.Add(entry);
        }

        entry.LevelAvaiable = value;
        level.LevelAvaiable = value;

        // Persist.
        return PlayerProgressCatalog.SaveCurrent();
    }

    public static bool TrySetCurrentLevel(LevelConfig? currentLevel)
    {
        var levels = LoadAllLevelsInternal();
        PlayerProgressCatalog.EnsureLoaded(levels);
        return PlayerProgressCatalog.TrySetCurrentLevel(currentLevel);
    }

    public static bool TryClearCurrentLevel()
    {
        var levels = LoadAllLevelsInternal();
        PlayerProgressCatalog.EnsureLoaded(levels);
        return PlayerProgressCatalog.TryClearCurrentLevel();
    }

    public static bool ResetAllProgress()
    {
        var levels = LoadAllLevelsInternal();
        PlayerProgressCatalog.EnsureLoaded(levels);
        return PlayerProgressCatalog.ResetAllProgress(levels);
    }
}
