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
        var type = MapEnemyType(enemyId);
        var visual = TryGetVisual(enemyId) ?? _fallbackVisual;

        Enemy enemy;

        enemy = type switch
        {
            EnemyType.Patrol => new PatrolEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Charger => new ChargerEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Turret => new TurretEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory),
            _ => new PatrolEnemy(visual.Texture, position, _playerPositionProvider, _bulletFactory)
        };

        enemy.ApplyVisual(visual);
        enemy.FloorY = DefaultFloorY;

        StructuredLog.Info("AI", nameof(EnemyFactory), nameof(Create), "Enemy created", new
        {
            enemyId,
            enemyType = type.ToString(),
            concreteType = enemy.GetType().Name,
            position = new { x = position.X, y = position.Y },
            floorY = enemy.FloorY
        }, enemy.Id.ToString());

        return enemy;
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
