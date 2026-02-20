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

    /// <summary>
    /// Editor-authored environment tiles. TexturePath is relative to the level folder under Content/Backgrounds,
    /// e.g. "Tiles/Grass01".
    /// </summary>
    public List<PlacedEntityConfig> Tiles { get; set; } = new();

    /// <summary>
    /// Editor-authored environment objects. TexturePath is relative to the level folder under Content/Backgrounds,
    /// e.g. "Objects/Crate01".
    /// </summary>
    public List<PlacedEntityConfig> Objects { get; set; } = new();

    /// <summary>
    /// Player spawn for the level. Authored in pixel-art units (same coordinate space as Tiles/Objects).
    /// </summary>
    public LevelPlayerConfig? Player { get; set; }

    // NOTE: The name is intentionally spelled to match the requested JSON schema.
    [JsonIgnore]
    public bool LevelAvaiable { get; set; } = false;

    [JsonIgnore]
    public bool LevelCurrent { get; set; } = false;

    [JsonIgnore]
    public string? SourceFilePath { get; set; }
}

public sealed class LevelPlayerConfig
{
    public LevelPositionConfig Position { get; set; } = new();

    // Optional; runtime defaults to idle state.
    public string Movement { get; set; } = "Idle";
}

public sealed class LevelEnemyRequirement
{
    public int EnemyId { get; set; }
    public int Count { get; set; }
}

public sealed class PlacedEntityConfig
{
    public string TexturePath { get; set; } = string.Empty;
    public LevelPositionConfig Position { get; set; } = new();
    public LevelColliderConfig Collider { get; set; } = new();
    public bool IsTrigger { get; set; }
}

public sealed class LevelPositionConfig
{
    public float X { get; set; }
    public float Y { get; set; }
}

public sealed class LevelColliderConfig
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
