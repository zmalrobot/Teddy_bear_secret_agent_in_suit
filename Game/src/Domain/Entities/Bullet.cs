using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Domain.Entities;

public sealed class Bullet : Entity
{
    private readonly bool _isPlayerOwned;
    private readonly int _damage;

    public Bullet(Texture2D texture, Vector2 position, Vector2 direction, float speed, bool isPlayerOwned, int damage)
        : base(texture, position)
    {
        Velocity = direction * speed;
        _isPlayerOwned = isPlayerOwned;
        _damage = damage;
    }

    public bool IsPlayerOwned => _isPlayerOwned;
    public int Damage => _damage;

    public Rectangle? WorldBounds { get; set; }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        // Despawn when far outside the world bounds (or a generous fallback).
        const float margin = 512f;
        if (WorldBounds.HasValue)
        {
            var b = WorldBounds.Value;
            if (Position.X < b.Left - margin || Position.X > b.Right + margin || Position.Y < b.Top - margin || Position.Y > b.Bottom + margin)
            {
                IsActive = false;
            }

            return;
        }

        if (Position.X < -Texture.Width - margin || Position.X > 20000 + margin || Position.Y < -Texture.Height - margin || Position.Y > 8000 + margin)
        {
            IsActive = false;
        }
    }
}
