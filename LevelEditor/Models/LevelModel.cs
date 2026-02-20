using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class LevelModel
{
    public int LevelOrder { get; set; }
    public string LevelName { get; set; } = string.Empty;

    // Paths are relative to Content/ (must match the game JSON schema).
    public string LevelBackground { get; set; } = string.Empty;
    public string LevelMusic { get; set; } = string.Empty;

    public LevelPlayer? Player { get; set; }

    public List<EnemyToKill> EnemiesToKill { get; } = new();
    public List<PlacedTile> Tiles { get; } = new();
    public List<PlacedObject> Objects { get; } = new();
}
