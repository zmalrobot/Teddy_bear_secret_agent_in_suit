using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;

namespace BlipBlopClone.Domain.Entities;

/// <summary>
/// Common drawable game object. Specific behaviors live in derived classes or dedicated systems.
/// </summary>
public abstract class Entity
{
    protected Entity(Texture2D texture, Vector2 position)
    {
        Id = Guid.NewGuid();
        Texture = texture;
        Position = position;
        IsActive = true;
    }

    public Guid Id { get; }
    public Texture2D Texture { get; }
    public Vector2 Position { get; protected set; }
    public Vector2 Velocity { get; protected set; }
    public bool IsActive { get; protected set; }
    public bool IsFacingRight { get; protected set; } = true;
    public SpriteAnimator? Animator { get; protected set; }

    private float _flashTimer;
    private Color _flashColor = Color.White;

    public virtual Rectangle BoundingBox
    {
        get
        {
            if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
            {
                return new Rectangle((int)Position.X, (int)Position.Y, Animator.CurrentFrame.Width, Animator.CurrentFrame.Height);
            }

            return new Rectangle((int)Position.X, (int)Position.Y, Texture.Width, Texture.Height);
        }
    }

    public virtual void Update(GameTime gameTime)
    {
        Position += Velocity * (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_flashTimer > 0f)
        {
            _flashTimer -= (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (_flashTimer < 0f)
            {
                _flashTimer = 0f;
            }
        }
    }

    public virtual void Draw(SpriteBatch spriteBatch)
    {
        if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
        {
            spriteBatch.Draw(Texture, Position, Animator.CurrentFrame, CurrentTint(), 0f, Vector2.Zero, 1f, IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
        }
        else
        {
            spriteBatch.Draw(Texture, Position, null, CurrentTint(), 0f, Vector2.Zero, 1f, IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
        }
    }

    public virtual void TakeDamage(int amount, Vector2? hitDirection = null)
    {
        // Default entities ignore damage; override in damageable actors.
    }

    public void SetPosition(Vector2 position)
    {
        Position = position;
    }

    public void SetVelocity(Vector2 velocity)
    {
        Velocity = velocity;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public virtual void ApplyImpulse(Vector2 impulse)
    {
        Velocity += impulse;
    }

    protected void TriggerFlash(Color color, float durationSeconds)
    {
        _flashColor = color;
        _flashTimer = Math.Max(_flashTimer, durationSeconds);
    }

    protected Color CurrentTint() => _flashTimer > 0f ? _flashColor : Color.White;
}
