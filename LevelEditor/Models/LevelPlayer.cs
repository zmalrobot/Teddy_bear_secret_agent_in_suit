using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class LevelPlayer
{
    public Vector2 Position { get; set; }

    // For future-proofing; the game defaults to Idle anyway.
    public string Movement { get; set; } = "Idle";
}
