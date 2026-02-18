using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Factories;

namespace BlipBlopClone.Domain.Entities;

public abstract class Enemy : Entity
{
    protected readonly Func<Vector2> PlayerPositionProvider;
    protected readonly IBulletFactory BulletFactory;
    private int _health;

    protected Enemy(Texture2D texture, Vector2 position, Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory, int health = 3)
        : base(texture, position)
    {
        PlayerPositionProvider = playerPositionProvider;
        BulletFactory = bulletFactory;
        _health = health;
    }

    public event Action<Bullet>? BulletFired;

    public override void Update(GameTime gameTime)
    {
        if (!IsActive)
        {
            return;
        }

        UpdateBehavior(gameTime);
        base.Update(gameTime);
    }

    protected abstract void UpdateBehavior(GameTime gameTime);

    protected Vector2 DirectionToPlayer()
    {
        var toPlayer = PlayerPositionProvider() - Position;
        if (toPlayer == Vector2.Zero)
        {
            return Vector2.UnitX;
        }

        IsFacingRight = toPlayer.X >= 0f;
        return Vector2.Normalize(toPlayer);
    }

    protected void EmitBullet(Vector2 direction)
    {
        var spawnPosition = Position + new Vector2(Texture.Width * 0.5f, Texture.Height * 0.5f);
        var bullet = BulletFactory.CreateEnemyBullet(spawnPosition, direction);
        BulletFired?.Invoke(bullet);
    }

    public override void TakeDamage(int amount, Vector2? hitDirection = null)
    {
        _health -= amount;
        TriggerFlash(Color.White, 0.08f);
        if (hitDirection.HasValue)
        {
            var dir = hitDirection.Value;
            if (dir != Vector2.Zero)
            {
                dir.Normalize();
            }

            ApplyImpulse(dir * 140f);
        }

        if (_health <= 0)
        {
            Deactivate();
        }
    }
}
