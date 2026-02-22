using System;
using System.IO;
using System.Text.Json;
using KillTheBrainrot.LevelEditor.Models;

namespace KillTheBrainrot.LevelEditor.Services;

public static class PlayerConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    public static bool TryLoad(string path, out PlayerConfigFile config, out string? error)
    {
        error = null;
        config = new PlayerConfigFile();

        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "Path is empty";
                return false;
            }

            if (!File.Exists(path))
            {
                // Not an error: editor can create it on save.
                config = new PlayerConfigFile();
                return true;
            }

            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<PlayerConfigFile>(json, JsonOptions);
            config = loaded ?? new PlayerConfigFile();
            config.Tuning ??= new PlayerTuningConfig();
            config.Guns ??= new();
            config.Levels ??= new();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            config = new PlayerConfigFile();
            return false;
        }
    }

    public static bool TrySave(string path, PlayerConfigFile config, out string? error)
    {
        error = null;

        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "Path is empty";
                return false;
            }

            config ??= new PlayerConfigFile();
            config.Tuning ??= new PlayerTuningConfig();
            config.Guns ??= new();
            config.Levels ??= new();

            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(path, json);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
