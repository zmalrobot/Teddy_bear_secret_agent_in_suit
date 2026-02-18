using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Domain.Factories;

public sealed class EnemyFactory
{
    private readonly Func<Vector2> _playerPositionProvider;
    private readonly IBulletFactory _bulletFactory;
    private readonly IReadOnlyDictionary<int, Texture2D> _enemyTexturesById;
    private readonly Texture2D _fallbackTexture;

    public EnemyFactory(
        Func<Vector2> playerPositionProvider,
        IBulletFactory bulletFactory,
        IReadOnlyDictionary<int, Texture2D> enemyTexturesById,
        Texture2D fallbackTexture)
    {
        _playerPositionProvider = playerPositionProvider;
        _bulletFactory = bulletFactory;
        _enemyTexturesById = enemyTexturesById;
        _fallbackTexture = fallbackTexture;
    }

    public Enemy Create(int enemyId, Vector2 position)
    {
        var type = MapEnemyType(enemyId);
        var texture = TryGetTexture(enemyId) ?? _fallbackTexture;

        return type switch
        {
            EnemyType.Patrol => new PatrolEnemy(texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Charger => new ChargerEnemy(texture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Turret => new TurretEnemy(texture, position, _playerPositionProvider, _bulletFactory),
            _ => new PatrolEnemy(texture, position, _playerPositionProvider, _bulletFactory)
        };
    }

    private Texture2D? TryGetTexture(int enemyId)
    {
        if (enemyId > 0 && _enemyTexturesById.TryGetValue(enemyId, out var tex))
        {
            return tex;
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
