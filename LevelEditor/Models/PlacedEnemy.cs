using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class PlacedEnemy
{
    public PlacedEnemy(
        int enemyId,
        Vector2 position,
        Rectangle collider,
        string name = "",
        string type = "Patrol",
        bool isBoss = false,
        float fireRate = 0f,
        int health = 0,
        int lives = 0)
    {
        EnemyId = enemyId;
        Position = position;
        Collider = collider;
        Name = name ?? string.Empty;
        Type = string.IsNullOrWhiteSpace(type) ? "Patrol" : type;
        IsBoss = isBoss;

        // 0 (or less) means "use runtime default" for back-compat.
        FireRate = fireRate;
        Health = health;
        Lives = lives;
    }

    public int EnemyId { get; set; }

    // For bosses, this name is rendered in-game above the enemy.
    public string Name { get; set; } = string.Empty;

    // Authored as a string for stable JSON and easy back-compat.
    // Runtime maps it to EnemyType.
    public string Type { get; set; } = "Patrol";

    public bool IsBoss { get; set; }

    // Optional overrides (0 => runtime default).
    // FireRate is interpreted as seconds between attacks/shots.
    public float FireRate { get; set; }
    public int Health { get; set; }
    public int Lives { get; set; }

    public Vector2 Position { get; set; }
    public Rectangle Collider { get; set; }
}
