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

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (Position.X < -Texture.Width || Position.X > 4000 || Position.Y < -Texture.Height || Position.Y > 2000)
        {
            IsActive = false;
        }
    }
}
