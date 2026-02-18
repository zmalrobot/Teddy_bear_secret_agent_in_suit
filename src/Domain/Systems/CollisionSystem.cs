using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Domain.Systems;

/// <summary>
/// Basic AABB collision dispatcher. Keeps physics simple while enforcing a single collision authority.
/// </summary>
public sealed class CollisionSystem
{
    public void Resolve(
        Player player,
        IEnumerable<Enemy> enemies,
        IEnumerable<Bullet> bullets,
        IEnumerable<PowerUp> powerUps,
        Action<Enemy> enemyKilled,
        Action<Enemy, Vector2> enemyDamaged,
        Action<Vector2> playerHit,
        Action<PowerUp> powerUpCollected)
    {
        var playerBox = player.BoundingBox;

        foreach (var bullet in bullets)
        {
            if (!bullet.IsActive)
            {
                continue;
            }

            if (bullet.IsPlayerOwned)
            {
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsActive || enemy.IsDying)
                    {
                        continue;
                    }

                    if (bullet.BoundingBox.Intersects(enemy.BoundingBox))
                    {
                        var direction = NormalizeSafe(bullet.Velocity);
                        enemy.TakeDamage(bullet.Damage, direction);
                        enemyDamaged(enemy, direction);
                        bullet.Deactivate();
                        if (enemy.ConsumeJustDefeated())
                        {
                            enemyKilled(enemy);
                        }

                        break;
                    }
                }
            }
            else
            {
                if (bullet.BoundingBox.Intersects(playerBox))
                {
                    var direction = NormalizeSafe(bullet.Velocity);
                    player.TakeDamage(bullet.Damage, direction);
                    bullet.Deactivate();
                    playerHit(direction);
                }
            }
        }

        foreach (var enemy in enemies)
        {
            if (!enemy.IsActive || enemy.IsDying)
            {
                continue;
            }

            if (enemy.BoundingBox.Intersects(playerBox))
            {
                var direction = NormalizeSafe(player.Position - enemy.Position);
                player.TakeDamage(1, direction);
                playerHit(direction);
            }
        }

        foreach (var powerUp in powerUps)
        {
            if (!powerUp.IsActive)
            {
                continue;
            }

            if (powerUp.BoundingBox.Intersects(playerBox))
            {
                powerUp.Deactivate();
                powerUpCollected(powerUp);
            }
        }
    }

    private static Vector2 NormalizeSafe(Vector2 vector)
    {
        if (vector == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        vector.Normalize();
        return vector;
    }
}
