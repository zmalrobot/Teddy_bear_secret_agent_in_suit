using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class PlacedEnemy
{
    public PlacedEnemy(int enemyId, Vector2 position, Rectangle collider, string name = "", string type = "Patrol", bool isBoss = false)
    {
        EnemyId = enemyId;
        Position = position;
        Collider = collider;
        Name = name ?? string.Empty;
        Type = string.IsNullOrWhiteSpace(type) ? "Patrol" : type;
        IsBoss = isBoss;
    }

    public int EnemyId { get; set; }

    // For bosses, this name is rendered in-game above the enemy.
    public string Name { get; set; } = string.Empty;

    // Authored as a string for stable JSON and easy back-compat.
    // Runtime maps it to EnemyType.
    public string Type { get; set; } = "Patrol";

    public bool IsBoss { get; set; }

    public Vector2 Position { get; set; }
    public Rectangle Collider { get; set; }
}
