using System.Text.Json.Serialization;

namespace BlipBlopClone.Core.Levels;

public sealed class LevelConfig
{
    public int LevelOrder { get; set; }

    public string LevelName { get; set; } = string.Empty;

    /// <summary>
    /// Background folder path (relative to Content root), e.g. "Backgrounds/Battleground01/Background".
    /// </summary>
    public string LevelBackground { get; set; } = string.Empty;

    /// <summary>
    /// Music file path (relative to Content root), e.g. "Music/Battleground01.wav".
    /// </summary>
    public string LevelMusic { get; set; } = string.Empty;

    /// <summary>
    /// Per-level enemy requirements. Each entry points at a folder under Content/Enemies (e.g. 1..6)
    /// and a count of how many must be defeated to complete the level.
    /// </summary>
    public List<LevelEnemyRequirement> EnemiesToKill { get; set; } = new();

    // NOTE: The name is intentionally spelled to match the requested JSON schema.
    [JsonIgnore]
    public bool LevelAvaiable { get; set; } = false;

    [JsonIgnore]
    public bool LevelCurrent { get; set; } = false;

    [JsonIgnore]
    public string? SourceFilePath { get; set; }
}

public sealed class LevelEnemyRequirement
{
    public int EnemyId { get; set; }
    public int Count { get; set; }
}
