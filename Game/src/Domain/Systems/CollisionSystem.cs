using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Services.Diagnostics;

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
        IReadOnlyList<Rectangle> staticColliders,
        Action<Enemy> enemyKilled,
        Action<Enemy, Vector2> enemyDamaged,
        Action<Vector2> playerHit,
        Action<Bullet, Vector2> bulletImpact,
        Action<PowerUp> powerUpCollected)
    {
        var playerBox = player.BoundingBox;

        foreach (var bullet in bullets)
        {
            if (!bullet.IsActive)
            {
                continue;
            }

            if (staticColliders != null && staticColliders.Count > 0 && IntersectsAny(bullet.BoundingBox, staticColliders))
            {
                var bb = bullet.BoundingBox;
                var impactPos = new Vector2(bb.Center.X, bb.Center.Y);
                bulletImpact?.Invoke(bullet, impactPos);

                StructuredLog.Debug("Physics", nameof(CollisionSystem), nameof(Resolve), "Bullet hit static collider", new
                {
                    bulletId = bullet.Id.ToString(),
                    playerOwned = bullet.IsPlayerOwned
                }, player.Id.ToString());
                bullet.Deactivate();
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
                        var bb = bullet.BoundingBox;
                        var impactPos = new Vector2(bb.Center.X, bb.Center.Y);
                        bulletImpact?.Invoke(bullet, impactPos);

                        var direction = NormalizeSafe(bullet.Velocity);
                        enemy.TakeDamage(bullet.Damage, direction);
                        enemyDamaged(enemy, direction);
                        bullet.Deactivate();

                        StructuredLog.Info("Physics", nameof(CollisionSystem), nameof(Resolve), "Bullet hit enemy", new
                        {
                            bulletId = bullet.Id.ToString(),
                            enemyId = enemy.Id.ToString(),
                            damage = bullet.Damage,
                            dir = new { x = direction.X, y = direction.Y }
                        }, enemy.Id.ToString());

                        if (enemy.ConsumeJustDefeated())
                        {
                            enemyKilled(enemy);

                            StructuredLog.Info("AI", nameof(CollisionSystem), nameof(Resolve), "Enemy killed", new
                            {
                                enemyId = enemy.Id.ToString(),
                                source = "playerBullet",
                                bulletId = bullet.Id.ToString()
                            }, enemy.Id.ToString());
                        }

                        break;
                    }
                }
            }
            else
            {
                if (bullet.BoundingBox.Intersects(playerBox))
                {
                    var bb = bullet.BoundingBox;
                    var impactPos = new Vector2(bb.Center.X, bb.Center.Y);
                    bulletImpact?.Invoke(bullet, impactPos);

                    var direction = NormalizeSafe(bullet.Velocity);
                    player.TakeDamage(bullet.Damage, direction);
                    bullet.Deactivate();
                    playerHit(direction);

                    StructuredLog.Info("Physics", nameof(CollisionSystem), nameof(Resolve), "Bullet hit player", new
                    {
                        bulletId = bullet.Id.ToString(),
                        damage = bullet.Damage,
                        dir = new { x = direction.X, y = direction.Y }
                    }, player.Id.ToString());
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

                StructuredLog.Info("Physics", nameof(CollisionSystem), nameof(Resolve), "Enemy contact hit player", new
                {
                    enemyId = enemy.Id.ToString(),
                    damage = 1,
                    dir = new { x = direction.X, y = direction.Y }
                }, player.Id.ToString());
            }
        }

        // Resolve static collisions after damage so overlaps still count as hits.
        if (staticColliders != null && staticColliders.Count > 0)
        {
            ResolveStatic(player, staticColliders);

            // Grounded check: if there's a solid directly under the player after resolution.
            // (We do this here so Player.Update() can stay simple and authored levels can use tile colliders.)
            var playerBoxAfter = player.BoundingBox;
            var probe = new Rectangle(playerBoxAfter.X, playerBoxAfter.Y + 1, playerBoxAfter.Width, playerBoxAfter.Height);
            var grounded = IntersectsAny(probe, staticColliders);
            player.SetGrounded(grounded);

            foreach (var enemy in enemies)
            {
                if (!enemy.IsActive || enemy.IsDying)
                {
                    continue;
                }

                ResolveStatic(enemy, staticColliders);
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

                StructuredLog.Info("Gameplay", nameof(CollisionSystem), nameof(Resolve), "PowerUp collected", new
                {
                    powerUpId = powerUp.Id.ToString(),
                    type = powerUp.Type.ToString(),
                    position = new { x = powerUp.Position.X, y = powerUp.Position.Y }
                }, player.Id.ToString());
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

    private static bool IntersectsAny(Rectangle box, IReadOnlyList<Rectangle> colliders)
    {
        for (var i = 0; i < colliders.Count; i++)
        {
            if (box.Intersects(colliders[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static void ResolveStatic(Entity entity, IReadOnlyList<Rectangle> colliders)
    {
        // Simple iterative separation: push out of each collider, preferring the smallest penetration axis.
        // This keeps movement stable enough for arcade-style gameplay.
        for (var iteration = 0; iteration < 4; iteration++)
        {
            var moved = false;
            var box = entity.BoundingBox;

            for (var i = 0; i < colliders.Count; i++)
            {
                var solid = colliders[i];
                if (!box.Intersects(solid))
                {
                    continue;
                }

                var overlapX = Math.Min(box.Right, solid.Right) - Math.Max(box.Left, solid.Left);
                var overlapY = Math.Min(box.Bottom, solid.Bottom) - Math.Max(box.Top, solid.Top);
                if (overlapX <= 0 || overlapY <= 0)
                {
                    continue;
                }

                var entityCenterX = box.Left + box.Width / 2f;
                var entityCenterY = box.Top + box.Height / 2f;
                var solidCenterX = solid.Left + solid.Width / 2f;
                var solidCenterY = solid.Top + solid.Height / 2f;

                var pos = entity.Position;
                var vel = entity.Velocity;

                if (overlapX < overlapY)
                {
                    // Snap cleanly to the collider edge to avoid residual 1px overlaps caused by
                    // float Position + int Rectangle truncation.
                    pos = entityCenterX < solidCenterX
                        ? new Vector2(solid.Left - box.Width, pos.Y)
                        : new Vector2(solid.Right, pos.Y);
                    vel = new Vector2(0f, vel.Y);
                }
                else
                {
                    pos = entityCenterY < solidCenterY
                        ? new Vector2(pos.X, solid.Top - box.Height)
                        : new Vector2(pos.X, solid.Bottom);
                    vel = new Vector2(vel.X, 0f);
                }

                entity.SetPosition(pos);
                entity.SetVelocity(vel);
                box = entity.BoundingBox;
                moved = true;
            }

            if (!moved)
            {
                break;
            }
        }
    }
}
