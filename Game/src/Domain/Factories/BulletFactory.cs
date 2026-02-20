using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Domain.Factories;

public sealed class BulletFactory : IBulletFactory
{
    private readonly Texture2D _playerBulletTexture;
    private readonly Texture2D _enemyBulletTexture;
    private readonly float _playerBulletSpeed;
    private readonly float _enemyBulletSpeed;

    public BulletFactory(Texture2D playerBulletTexture, Texture2D enemyBulletTexture, float playerBulletSpeed = 620f, float enemyBulletSpeed = 400f)
    {
        _playerBulletTexture = playerBulletTexture;
        _enemyBulletTexture = enemyBulletTexture;
        _playerBulletSpeed = playerBulletSpeed;
        _enemyBulletSpeed = enemyBulletSpeed;
    }

    public Bullet CreatePlayerBullet(Vector2 position, Vector2 direction)
    {
        return new Bullet(_playerBulletTexture, position, Vector2.Normalize(direction), _playerBulletSpeed, true, 1);
    }

    public Bullet CreateEnemyBullet(Vector2 position, Vector2 direction)
    {
        return new Bullet(_enemyBulletTexture, position, Vector2.Normalize(direction), _enemyBulletSpeed, false, 1);
    }
}
