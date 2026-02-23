using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common.Player;

public sealed class PlayerConfigFile
{
    public int LifePoints { get; set; } = 5;

    public int Lives { get; set; } = 5;

    public string LogLevel { get; set; } = "Info";

    public bool DisableLog { get; set; } = false;

    public PlayerTuningConfig Tuning { get; set; } = new();

    public List<PlayerGunConfig> Guns { get; set; } = new();

    public List<PlayerLevelProgress> Levels { get; set; } = new();

    // Preserve any fields we don't explicitly model.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
