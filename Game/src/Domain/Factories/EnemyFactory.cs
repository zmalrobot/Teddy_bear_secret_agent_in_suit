using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Factories;

public sealed class EnemyFactory
{
    private readonly Func<Vector2> _playerPositionProvider;
    private readonly IBulletFactory _bulletFactory;
    private readonly IReadOnlyDictionary<int, EnemyVisualDefinition> _enemyVisualsById;
    private readonly EnemyVisualDefinition _fallbackVisual;
    public float DefaultFloorY { get; set; } = 652f;

    public EnemyFactory(
        Func<Vector2> playerPositionProvider,
        IBulletFactory bulletFactory,
        IReadOnlyDictionary<int, EnemyVisualDefinition> enemyVisualsById,
        EnemyVisualDefinition fallbackVisual)
    {
        _playerPositionProvider = playerPositionProvider;
        _bulletFactory = bulletFactory;
        _enemyVisualsById = enemyVisualsById;
        _fallbackVisual = fallbackVisual;
    }

    public Enemy Create(int enemyId, Vector2 position)
    {
        return Create(enemyId, position, typeOverride: null, displayName: null, isBoss: false, fireRate: 0f, health: 0, lives: 0);
    }

    public Enemy Create(int enemyId, Vector2 position, string? typeOverride, string? displayName, bool isBoss, float fireRate, int health, int lives)
    {
        var type = TryParseEnemyType(typeOverride, out var parsed) ? parsed : MapEnemyType(enemyId);
        var visual = TryGetVisual(enemyId) ?? _fallbackVisual;

        Enemy enemy = type switch
        {
            EnemyType.Patrol => new PatrolEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Charger => new ChargerEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Turret => new TurretEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            _ => new PatrolEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory)
        };

        enemy.ApplyVisual(visual);
        enemy.SetContentTypeFolderName(enemyId.ToString());
        enemy.FloorY = DefaultFloorY;

        enemy.IsBoss = isBoss;
        enemy.DisplayName = displayName ?? string.Empty;

        // Per-instance overrides authored by the editor.
        if (health > 0)
            enemy.SetHealth(health);
        if (lives > 0)
            enemy.SetLives(lives);
        if (fireRate > 0f)
            enemy.SetFireIntervalSeconds(fireRate);

        StructuredLog.Info("AI", nameof(EnemyFactory), nameof(Create), "Enemy created", new
        {
            enemyId,
            enemyType = type.ToString(),
            concreteType = enemy.GetType().Name,
            position = new { x = position.X, y = position.Y },
            floorY = enemy.FloorY,
            isBoss,
            displayName = enemy.DisplayName,
            overrides = new { fireRate, health, lives },
            effective = new { enemy.Health, enemy.MaxHealth, enemy.LivesRemaining }
        }, enemy.Id.ToString());

        return enemy;
    }

    private static bool TryParseEnemyType(string? type, out EnemyType enemyType)
    {
        enemyType = EnemyType.Patrol;
        if (string.IsNullOrWhiteSpace(type))
        {
            return false;
        }

        return Enum.TryParse(type.Trim(), ignoreCase: true, out enemyType);
    }

    private EnemyVisualDefinition? TryGetVisual(int enemyId)
    {
        if (enemyId > 0 && _enemyVisualsById.TryGetValue(enemyId, out var visual))
        {
            return visual;
        }

        return null;
    }

    private static EnemyType MapEnemyType(int enemyId)
    {
        // Simple deterministic mapping from Content/Enemies folders to behaviors.
        // Adjust later if you add explicit archetypes to JSON.
        return enemyId switch
        {
            1 or 2 => EnemyType.Patrol,
            3 or 4 => EnemyType.Charger,
            5 or 6 => EnemyType.Turret,
            _ => EnemyType.Patrol
        };
    }
}
