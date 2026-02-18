using Microsoft.Xna.Framework;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Domain.Factories;

public interface IBulletFactory
{
    Bullet CreatePlayerBullet(Vector2 position, Vector2 direction);
    Bullet CreateEnemyBullet(Vector2 position, Vector2 direction);
}
