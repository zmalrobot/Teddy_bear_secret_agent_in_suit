using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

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

        var ordered = levels
            .OrderBy(l => l.LevelOrder)
            .ThenBy(l => l.LevelName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // The first level is always available.
        if (ordered.Length > 0)
        {
            ordered[0].LevelAvaiable = true;
        }

        return ordered;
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

        var path = level.SourceFilePath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return false;
        }

        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (node == null)
            {
                return false;
            }

            node["LevelAvaiable"] = value;

            var output = node.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(path, output);
            level.LevelAvaiable = value;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TrySetCurrentLevel(LevelConfig? currentLevel)
    {
        if (currentLevel == null)
        {
            return false;
        }

        var levelsRoot = FileContentLocator.TryGetLevelsRoot();
        if (levelsRoot == null)
        {
            return false;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(levelsRoot, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return false;
        }

        var currentPath = currentLevel.SourceFilePath;
        if (string.IsNullOrWhiteSpace(currentPath))
        {
            return false;
        }

        var allOk = true;
        foreach (var path in files)
        {
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                if (node == null)
                {
                    allOk = false;
                    continue;
                }

                var isCurrent = string.Equals(Path.GetFullPath(path), Path.GetFullPath(currentPath), StringComparison.OrdinalIgnoreCase);
                node["LevelCurrent"] = isCurrent;

                if (isCurrent)
                {
                    node["LevelAvaiable"] = true;
                }

                var output = node.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true
                });

                File.WriteAllText(path, output);
            }
            catch
            {
                allOk = false;
            }
        }

        // Update in-memory flags for the provided level.
        currentLevel.LevelCurrent = true;
        currentLevel.LevelAvaiable = true;
        return allOk;
    }

    public static bool TryClearCurrentLevel()
    {
        var levelsRoot = FileContentLocator.TryGetLevelsRoot();
        if (levelsRoot == null)
        {
            return false;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(levelsRoot, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return false;
        }

        var allOk = true;
        foreach (var path in files)
        {
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                if (node == null)
                {
                    allOk = false;
                    continue;
                }

                node["LevelCurrent"] = false;

                var output = node.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true
                });

                File.WriteAllText(path, output);
            }
            catch
            {
                allOk = false;
            }
        }

        return allOk;
    }
}
