using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Entities;

public abstract class Enemy : Entity
{
    private const float RenderScale = 4f;
    private const string ClipIdle = "idle";
    private const string ClipWalk = "walk";
    private const string ClipAttack = "attack";
    private const string ClipHurt = "hurt";
    private const string ClipDeath = "death";

    protected readonly Func<Vector2> PlayerPositionProvider;
    protected readonly IBulletFactory BulletFactory;
    private int _health;
    private int _maxHealth;
    private int _livesRemaining;
    private bool _isDying;
    private bool _justDefeated;

    // The enemy "type" as authored by Content/Enemies/<typeFolder>.
    // This maps directly to SounEffects/Enemies/<typeFolder>.
    public string ContentTypeFolderName { get; private set; } = string.Empty;

    // Optional hitbox override authored in the LevelEditor.
    // Stored as a local-space rectangle (offset from Position), so it moves with the enemy.
    private Rectangle? _authoredHitboxLocal;

    protected Enemy(Texture2D texture, Vector2 position, Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory, int health = 3)
        : base(texture, position)
    {
        PlayerPositionProvider = playerPositionProvider;
        BulletFactory = bulletFactory;
        _health = Math.Max(1, health);
        _maxHealth = _health;
        _livesRemaining = 1;

        StructuredLog.Info("AI", nameof(Enemy), nameof(Enemy), "Enemy spawned", new
        {
            enemyType = GetType().Name,
            position = new { x = position.X, y = position.Y },
            health = _health
        }, Id.ToString());
    }

    internal void SetContentTypeFolderName(string folderName)
    {
        ContentTypeFolderName = folderName ?? string.Empty;
    }

    public event Action<Bullet>? BulletFired;

    public event Action<Enemy>? Jumped;
    public event Action<Enemy>? Shot;
    public event Action<Enemy>? Hit;
    public event Action<Enemy>? Died;

    protected void RaiseShot()
    {
        Shot?.Invoke(this);
    }

    public int Health => _health;
    public int MaxHealth => _maxHealth;
    public int LivesRemaining => _livesRemaining;

    public bool IsBoss { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public bool IsDying => _isDying;

    public float FloorY { get; set; } = 680f;

    public bool ConsumeJustDefeated()
    {
        if (!_justDefeated)
        {
            return false;
        }

        _justDefeated = false;
        return true;
    }

    public void ApplyVisual(EnemyVisualDefinition visual)
    {
        if (visual == null || visual.Clips == null || visual.Clips.Count == 0)
        {
            return;
        }

        var animator = new SpriteAnimator();
        foreach (var clip in visual.Clips)
        {
            if (clip.Frames == null || clip.Frames.Count == 0)
            {
                continue;
            }

            animator.AddClip(new AnimationClip(clip.Name, clip.Frames, clip.FramesPerSecond, clip.IsLooping));
        }

        Animator = animator;
        Animator.Play(ClipIdle);
    }

    public override Rectangle BoundingBox
    {
        get
        {
            if (_authoredHitboxLocal.HasValue)
            {
                var local = _authoredHitboxLocal.Value;
                return new Rectangle(
                    (int)Position.X + local.X,
                    (int)Position.Y + local.Y,
                    local.Width,
                    local.Height);
            }

            if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
            {
                return new Rectangle(
                    (int)Position.X,
                    (int)Position.Y,
                    (int)(Animator.CurrentFrame.Width * RenderScale),
                    (int)(Animator.CurrentFrame.Height * RenderScale));
            }

            return new Rectangle(
                (int)Position.X,
                (int)Position.Y,
                (int)(Texture.Width * RenderScale),
                (int)(Texture.Height * RenderScale));
        }
    }

    /// <summary>
    /// Applies a world-space hitbox authored by the LevelEditor.
    /// The box is converted to a local-space rectangle so it tracks this enemy as it moves.
    /// </summary>
    public void SetAuthoredHitbox(Rectangle worldHitbox)
    {
        if (worldHitbox.Width <= 0 || worldHitbox.Height <= 0)
        {
            _authoredHitboxLocal = null;
            return;
        }

        // Convert world-space hitbox into local-space offset from Position.
        var offsetX = worldHitbox.X - (int)Position.X;
        var offsetY = worldHitbox.Y - (int)Position.Y;
        _authoredHitboxLocal = new Rectangle(offsetX, offsetY, worldHitbox.Width, worldHitbox.Height);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        var effects = IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
        {
            spriteBatch.Draw(
                Texture,
                Position,
                Animator.CurrentFrame,
                CurrentTint(),
                0f,
                Vector2.Zero,
                RenderScale,
                effects,
                0f);
        }
        else
        {
            spriteBatch.Draw(
                Texture,
                Position,
                null,
                CurrentTint(),
                0f,
                Vector2.Zero,
                RenderScale,
                effects,
                0f);
        }
    }

    public override void Update(GameTime gameTime)
    {
        if (!IsActive)
        {
            return;
        }

        if (_isDying)
        {
            Velocity = Vector2.Zero;
            if (Animator == null || Animator.IsFinished)
            {
                Deactivate();
            }

            base.Update(gameTime);
            return;
        }

        // If a non-looping clip (attack/hurt) finished, fall back to idle.
        if (Animator != null && Animator.IsFinished)
        {
            if (!string.Equals(Animator.CurrentClipName, ClipIdle, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(Animator.CurrentClipName, ClipWalk, StringComparison.OrdinalIgnoreCase))
            {
                Animator.Play(ClipIdle);
            }
        }

        var wasGrounded = IsGrounded();

        UpdateBehavior(gameTime);
        base.Update(gameTime);

        var isGroundedBeforeClamp = IsGrounded();
        if (wasGrounded && !isGroundedBeforeClamp && Velocity.Y < -1f)
        {
            Jumped?.Invoke(this);
        }

        // Keep grounded enemies on the floor.
        var box = BoundingBox;
        var bottomY = box.Bottom;
        if (bottomY >= FloorY)
        {
            // BoundingBox may be offset from Position when authored hitboxes are used.
            // Snap Position so the box bottom aligns to FloorY.
            var offsetY = box.Y - (int)Position.Y;
            Position = new Vector2(Position.X, FloorY - box.Height - offsetY);
            Velocity = new Vector2(Velocity.X, 0f);
        }

    }

    private bool IsGrounded()
    {
        // BoundingBox is integer-based, so use a small epsilon.
        return BoundingBox.Bottom >= FloorY - 0.5f;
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
        Animator?.Play(ClipAttack);
        Animator?.Restart();

        var box = BoundingBox;
        var spawnPosition = new Vector2(box.Center.X, box.Center.Y);
        var bullet = BulletFactory.CreateEnemyBullet(spawnPosition, direction);
        BulletFired?.Invoke(bullet);

        StructuredLog.Info("AI", nameof(Enemy), nameof(EmitBullet), "Enemy fired bullet", new
        {
            enemyType = GetType().Name,
            bulletId = bullet.Id.ToString(),
            spawn = new { x = spawnPosition.X, y = spawnPosition.Y },
            dir = new { x = direction.X, y = direction.Y },
            damage = bullet.Damage
        }, Id.ToString());
    }

    public void SetHealth(int health)
    {
        health = Math.Max(1, health);
        _health = health;
        _maxHealth = health;
    }

    public void SetLives(int lives)
    {
        _livesRemaining = Math.Max(1, lives);
    }

    // Optional hook for enemy-specific fire cadence tuning.
    // Interpreted as seconds between attacks/shots.
    public virtual void SetFireIntervalSeconds(float seconds)
    {
    }

    public override void TakeDamage(int amount, Vector2? hitDirection = null)
    {
        if (_isDying)
        {
            return;
        }

        var before = _health;

        _health -= amount;
        TriggerFlash(Color.White, 0.08f);

        Animator?.Play(ClipHurt);
        Animator?.Restart();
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
            // Multi-life enemies: consume a life and reset health.
            // Only the final life triggers the "defeated"/death flow.
            if (_livesRemaining > 1)
            {
                _livesRemaining--;
                _health = _maxHealth;
                Velocity = Vector2.Zero;
                Animator?.Play(ClipHurt);
                Animator?.Restart();

                Hit?.Invoke(this);

                StructuredLog.Info("AI", nameof(Enemy), nameof(TakeDamage), "Enemy life consumed", new
                {
                    enemyType = GetType().Name,
                    damage = amount,
                    healthBefore = before,
                    livesRemaining = _livesRemaining,
                    resetHealth = _health,
                    hitDirection = hitDirection.HasValue ? new { x = hitDirection.Value.X, y = hitDirection.Value.Y } : null
                }, Id.ToString());

                return;
            }

            _isDying = true;
            _justDefeated = true;
            Velocity = Vector2.Zero;
            Animator?.Play(ClipDeath);
            Animator?.Restart();

            // Fire before timer-based deactivate so gameplay can react immediately.
            Died?.Invoke(this);

            StructuredLog.Info("AI", nameof(Enemy), nameof(TakeDamage), "Enemy defeated", new
            {
                enemyType = GetType().Name,
                damage = amount,
                healthBefore = before,
                healthAfter = _health,
                hitDirection = hitDirection.HasValue ? new { x = hitDirection.Value.X, y = hitDirection.Value.Y } : null
            }, Id.ToString());

            return;
        }

        Hit?.Invoke(this);

        StructuredLog.Debug("AI", nameof(Enemy), nameof(TakeDamage), "Enemy damaged", new
        {
            enemyType = GetType().Name,
            damage = amount,
            healthBefore = before,
            healthAfter = _health,
            hitDirection = hitDirection.HasValue ? new { x = hitDirection.Value.X, y = hitDirection.Value.Y } : null
        }, Id.ToString());
    }
}
