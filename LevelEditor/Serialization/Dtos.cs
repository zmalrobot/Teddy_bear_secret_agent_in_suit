using System.Text.Json.Serialization;

namespace KillTheBrainrot.LevelEditor.Serialization;

public sealed class LevelFileDto
{
    [JsonPropertyName("LevelOrder")] public int LevelOrder { get; set; }
    [JsonPropertyName("LevelName")] public string LevelName { get; set; } = string.Empty;
    [JsonPropertyName("LevelBackground")] public string LevelBackground { get; set; } = string.Empty;
    [JsonPropertyName("LevelMusic")] public string LevelMusic { get; set; } = string.Empty;

    [JsonPropertyName("Player")] public PlayerDto? Player { get; set; }
    [JsonPropertyName("Tiles")] public List<PlacedEntityDto> Tiles { get; set; } = new();
    [JsonPropertyName("Objects")] public List<PlacedEntityDto> Objects { get; set; } = new();
}

public sealed class PlayerDto
{
    [JsonPropertyName("Position")] public PositionDto Position { get; set; } = new();
    [JsonPropertyName("Movement")] public string Movement { get; set; } = "Idle";
}

public sealed class PlacedEntityDto
{
    [JsonPropertyName("TexturePath")] public string TexturePath { get; set; } = string.Empty;
    [JsonPropertyName("Position")] public PositionDto Position { get; set; } = new();
    [JsonPropertyName("Collider")] public ColliderDto Collider { get; set; } = new();
    [JsonPropertyName("IsTrigger")] public bool IsTrigger { get; set; }

    // Interaction metadata (optional for older level files).
    [JsonPropertyName("Interaction")] public string? Interaction { get; set; }
    [JsonPropertyName("WeaponToUnlock")] public string? WeaponToUnlock { get; set; }
}

public sealed class PositionDto
{
    [JsonPropertyName("X")] public float X { get; set; }
    [JsonPropertyName("Y")] public float Y { get; set; }
}

public sealed class ColliderDto
{
    [JsonPropertyName("X")] public int X { get; set; }
    [JsonPropertyName("Y")] public int Y { get; set; }
    [JsonPropertyName("Width")] public int Width { get; set; }
    [JsonPropertyName("Height")] public int Height { get; set; }
}
