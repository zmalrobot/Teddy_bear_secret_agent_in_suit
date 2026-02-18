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
}
