using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Player;

namespace BlipBlopClone.Content;

/// <summary>
/// Loads the read-only player configuration from Content/Player/player.json.
/// This is distinct from the save/progress file.
/// </summary>
public static class PlayerConfigCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static bool _loaded;
    private static List<PlayerGunConfig> _guns = new();
    private static PlayerTuningConfig _tuning = new();

    public static IReadOnlyList<PlayerGunConfig> Guns
    {
        get
        {
            EnsureLoaded();
            return _guns;
        }
    }

    public static PlayerTuningConfig Tuning
    {
        get
        {
            EnsureLoaded();
            return _tuning;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        _guns = new List<PlayerGunConfig>();
        _tuning = new PlayerTuningConfig();

        try
        {
            var path = FileContentLocator.TryResolveContentPath("Player/player.json");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return;
            }

            var json = File.ReadAllText(path);
            var cfg = JsonSerializer.Deserialize<PlayerConfigFile>(json, JsonOptions);
            if (cfg == null)
            {
                return;
            }

            if (cfg.Guns != null)
            {
                _guns.AddRange(cfg.Guns);
            }

            _tuning = cfg.Tuning ?? new PlayerTuningConfig();
            _tuning.Sanitize();
        }
        catch
        {
            _guns = new List<PlayerGunConfig>();
            _tuning = new PlayerTuningConfig();
        }
    }

    private sealed class PlayerConfigFile
    {
        public List<PlayerGunConfig> Guns { get; set; } = new();

        public PlayerTuningConfig? Tuning { get; set; }
    }
}
