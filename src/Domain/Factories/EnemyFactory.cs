using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Domain.Factories;

public sealed class EnemyFactory
{
    private readonly Func<Vector2> _playerPositionProvider;
    private readonly IBulletFactory _bulletFactory;
    private readonly Texture2D _patrolTexture;
    private readonly Texture2D _chargerTexture;
    private readonly Texture2D _turretTexture;

    public EnemyFactory(Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory, Texture2D patrolTexture, Texture2D chargerTexture, Texture2D turretTexture)
    {
        _playerPositionProvider = playerPositionProvider;
        _bulletFactory = bulletFactory;
        _patrolTexture = patrolTexture;
        _chargerTexture = chargerTexture;
        _turretTexture = turretTexture;
    }

    public Enemy Create(EnemyType type, Vector2 position)
    {
        return type switch
        {
            EnemyType.Patrol => new PatrolEnemy(_patrolTexture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Charger => new ChargerEnemy(_chargerTexture, position, _playerPositionProvider, _bulletFactory),
            EnemyType.Turret => new TurretEnemy(_turretTexture, position, _playerPositionProvider, _bulletFactory),
            _ => new PatrolEnemy(_patrolTexture, position, _playerPositionProvider, _bulletFactory)
        };
    }
}
