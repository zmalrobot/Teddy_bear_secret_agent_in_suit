using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Core.Input;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Domain.PowerUps;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Entities;

public sealed class Player : Entity
{
    private const float WalkMaxSpeed = 180f;
    private const float RunMaxSpeed = 280f;
    private const float Acceleration = 1800f;
    private const float Friction = 2200f;
    private const float JumpStrength = 420f;
    private const float Gravity = 980f;
    private const float DefaultFireIntervalSeconds = 0.2f;
    private const float FireBufferWindow = 0.12f;
    private const float RecoilImpulse = 90f;
    private const float DefaultGroundLevel = 680f;
    private const int MaxHealth = 5;
    private const float RenderScale = 4f;

    private readonly IInputService _input;
    private readonly IBulletFactory _bulletFactory;
    private float _fireCooldown;
    private float _fireBuffer;
    private bool _isGrounded;
    private int _health = MaxHealth;
    private float _rapidFireTimer;
    private float _knockbackTimer;
    private float _deathTimer;
    private float _baseFireIntervalSeconds = DefaultFireIntervalSeconds;

    private PlayerState _state;

    private enum PlayerState
    {
        Idle,
        Walk,
        Run,
        Jump,
        Shoot,
        Dead
    }

    private const int SheetColumns = 6;

    private readonly bool _hasSheetClips;
    private readonly int _sheetRows;
    private readonly int _frameWidth;
    private readonly int _frameHeight;

    private const string ClipIdle = "idle";
    private const string ClipWalk = "walk";
    private const string ClipRun = "run";
    private const string ClipJump = "jump";
    private const string ClipShoot = "shoot";
    private const string ClipDeath = "death";

    public Player(Texture2D texture, Vector2 position, IInputService input, IBulletFactory bulletFactory)
        : base(texture, position)
    {
        _input = input;
        _bulletFactory = bulletFactory;
        Animator = new SpriteAnimator();

        if (TryGetPlayerSheetLayout(texture, out var rows, out var frameWidth, out var frameHeight))
        {
            _hasSheetClips = true;
            _sheetRows = rows;
            _frameWidth = frameWidth;
            _frameHeight = frameHeight;
            AddPlayerSheetClips(rows);
            Animator.Play(ClipIdle);
        }
        else
        {
            _hasSheetClips = false;
            _sheetRows = 0;
            _frameWidth = 32;
            _frameHeight = 32;
        }

        _state = PlayerState.Idle;

        StructuredLog.Info("Player", nameof(Player), nameof(Player), "Player spawned", new
        {
            position = new { x = position.X, y = position.Y },
            health = _health,
            maxHealth = MaxHealth,
            hasSheetClips = _hasSheetClips
        }, Id.ToString());
    }

    public event Action<Bullet>? BulletFired;
    public event Action<int>? ScoreBonusAwarded;

    public int Health => _health;
    public int MaxHitPoints => MaxHealth;

    public float GroundLevel { get; set; } = DefaultGroundLevel;

    /// <summary>
    /// When true, the player clamps to <see cref="GroundLevel"/> as a simple fallback.
    /// For authored levels with static colliders, set this to false and let collision resolution handle ground.
    /// </summary>
    public bool UseGroundPlane { get; set; } = true;

    /// <summary>
    /// Optional world bounds in runtime coordinates; used to clamp the player within the authored level.
    /// </summary>
    public Rectangle? WorldBounds { get; set; }

    public void SetGrounded(bool grounded)
    {
        if (_isGrounded != grounded)
        {
            StructuredLog.Debug("Player", nameof(Player), nameof(SetGrounded), "Grounded changed", new
            {
                from = _isGrounded,
                to = grounded
            }, Id.ToString());
        }
        _isGrounded = grounded;
    }

    public void SetGunFireIntervalSeconds(float secondsBetweenShots)
    {
        var original = secondsBetweenShots;
        if (secondsBetweenShots <= 0.01f)
        {
            secondsBetweenShots = DefaultFireIntervalSeconds;
        }

        _baseFireIntervalSeconds = MathHelper.Clamp(secondsBetweenShots, 0.05f, 2.0f);

        StructuredLog.Info("Player", nameof(Player), nameof(SetGunFireIntervalSeconds), "Gun fire interval updated", new
        {
            requestedSeconds = original,
            appliedSeconds = _baseFireIntervalSeconds
        }, Id.ToString());
    }

    public Texture2D? HandTexture { get; set; }
    public Texture2D? GunTexture { get; set; }

    // These are in *player frame pixel coordinates* (i.e., inside the 32x32 source frame).
    // They match the procedural art's gun placement.
    private const int GunAnchorX = 12;
    private const int GunAnchorY = 10;
    private const int GunNominalWidth = 9;
    private const int GunNominalHeight = 3;

    public string DebugState => _state.ToString();
    public string DebugClip => Animator?.CurrentClipName ?? string.Empty;
    public bool DebugIsGrounded => _isGrounded;

    public override Rectangle BoundingBox
    {
        get
        {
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

        // Equipment layers:
        // - HandTexture is authored as a 32x32 overlay aligned to the player frame.
        // - GunTexture is authored as a small sprite and must be anchored + scaled.
        DrawHandOverlay(spriteBatch, effects);
        DrawGunOverlay(spriteBatch);
    }

    private void DrawHandOverlay(SpriteBatch spriteBatch, SpriteEffects effects)
    {
        if (HandTexture == null)
        {
            return;
        }

        spriteBatch.Draw(
            HandTexture,
            Position,
            null,
            Color.White,
            0f,
            Vector2.Zero,
            RenderScale,
            effects,
            0f);
    }

    private void DrawGunOverlay(SpriteBatch spriteBatch)
    {
        if (GunTexture == null)
        {
            return;
        }

        // Determine current frame size (usually 32x32) so we can mirror the anchor when facing left.
        var frame = Animator?.CurrentFrame ?? Rectangle.Empty;
        var frameWidth = frame != Rectangle.Empty ? frame.Width : _frameWidth;
        var frameHeight = frame != Rectangle.Empty ? frame.Height : _frameHeight;

        // Position is treated as the player's top-left for drawing.
        var renderTopLeft = Position;

        // Anchor inside the frame; mirror within the frame when facing left.
        var anchorX = IsFacingRight
            ? GunAnchorX
            : Math.Max(0, frameWidth - GunAnchorX - GunNominalWidth);
        var anchorY = Math.Clamp(GunAnchorY, 0, Math.Max(0, frameHeight - 1));

        var desiredLeftX = renderTopLeft.X + anchorX * RenderScale;
        var desiredTopY = renderTopLeft.Y + anchorY * RenderScale;

        // Draw into a fixed destination rectangle so sprite effects flip within the rectangle
        // (no positional shifting when facing left).
        var dest = new Rectangle(
            (int)desiredLeftX,
            (int)desiredTopY,
            (int)(GunNominalWidth * RenderScale),
            (int)(GunNominalHeight * RenderScale));

        var effects = IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        spriteBatch.Draw(GunTexture, dest, null, Color.White, 0f, Vector2.Zero, effects, 0f);
    }

    public override void Update(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

        if (_state != PlayerState.Dead)
        {
            HandleMovement(dt);
            HandleShooting(dt);
        }
        else
        {
            _deathTimer -= dt;
            if (_deathTimer <= 0f)
            {
                IsActive = false;
            }
        }

        base.Update(gameTime);

        if (WorldBounds.HasValue)
        {
            ClampToWorldBounds(WorldBounds.Value);
        }

        if (UseGroundPlane)
        {
            ClampToGroundPlane();
        }

        UpdateState(dt);
        UpdateAnimation();

        if (_rapidFireTimer > 0f)
        {
            _rapidFireTimer -= dt;
        }
        if (_knockbackTimer > 0f)
        {
            _knockbackTimer -= dt;
        }

        if (_fireCooldown > 0f)
        {
            _fireCooldown -= dt;
        }

        if (_fireBuffer > 0f)
        {
            _fireBuffer -= dt;
        }
    }

    private void HandleMovement(float dt)
    {
        var movement = _input.ReadMovement();
        var wantsRun = _input.IsRunHeld() && Math.Abs(movement.X) > 0.01f;
        var maxSpeed = wantsRun ? RunMaxSpeed : WalkMaxSpeed;

        // Horizontal acceleration + friction.
        var vx = Velocity.X;
        if (_knockbackTimer <= 0f)
        {
            if (Math.Abs(movement.X) > 0.01f)
            {
                vx += movement.X * Acceleration * dt;
            }
            else
            {
                // Friction towards zero.
                var sign = Math.Sign(vx);
                var newAbs = Math.Max(0f, Math.Abs(vx) - Friction * dt);
                vx = newAbs * sign;
            }

            vx = MathHelper.Clamp(vx, -maxSpeed, maxSpeed);
        }
        else
        {
            // While in knockback, ease back to input control gradually.
            var target = movement.X * maxSpeed;
            vx = MathHelper.Lerp(vx, target, 8f * dt);
        }

        Velocity = new Vector2(vx, Velocity.Y);
        if (Math.Abs(movement.X) > 0.01f)
        {
            IsFacingRight = movement.X >= 0f;
        }

        if (_input.IsJumpPressed() && _isGrounded)
        {
            Velocity = new Vector2(Velocity.X, -JumpStrength);
            _isGrounded = false;
        }

        Velocity = new Vector2(Velocity.X, Velocity.Y + Gravity * dt);
    }

    private void ClampToGroundPlane()
    {
        var box = BoundingBox;
        var bottomY = Position.Y + box.Height;
        if (bottomY >= GroundLevel)
        {
            Position = new Vector2(Position.X, GroundLevel - box.Height);
            Velocity = new Vector2(Velocity.X, 0f);
            _isGrounded = true;
        }
        // If we are not clamped to a plane, grounding is determined by collision resolution.
    }

    private void ClampToWorldBounds(Rectangle bounds)
    {
        var box = BoundingBox;
        var maxX = Math.Max(bounds.Left, bounds.Right - box.Width);
        var maxY = Math.Max(bounds.Top, bounds.Bottom - box.Height);

        var clampedX = Math.Clamp(Position.X, bounds.Left, maxX);
        var clampedY = Math.Clamp(Position.Y, bounds.Top, maxY);

        if (Math.Abs(clampedX - Position.X) > 0.001f)
        {
            Position = new Vector2(clampedX, Position.Y);
            Velocity = new Vector2(0f, Velocity.Y);
        }

        if (Math.Abs(clampedY - Position.Y) > 0.001f)
        {
            Position = new Vector2(Position.X, clampedY);
            Velocity = new Vector2(Velocity.X, 0f);
        }
    }

    private void HandleShooting(float dt)
    {
        var interval = _rapidFireTimer > 0f ? _baseFireIntervalSeconds * 0.5f : _baseFireIntervalSeconds;

        // Buffer new presses so shots come out as soon as cooldown clears.
        if (_input.IsFirePressed())
        {
            _fireBuffer = FireBufferWindow;
            StructuredLog.Debug("Input", nameof(Player), nameof(HandleShooting), "Fire pressed", new
            {
                fireBuffer = _fireBuffer,
                cooldown = _fireCooldown,
                interval
            }, Id.ToString());
        }

        // Also allow holding fire to repeat, but still respect cooldown.
        var wantsFire = _fireBuffer > 0f || _input.IsFireDown();
        if (!wantsFire || _fireCooldown > 0f)
        {
            return;
        }

        _fireCooldown = interval;
        _fireBuffer = 0f;
        var direction = IsFacingRight ? Vector2.UnitX : -Vector2.UnitX;

        var spawnPosition = GetGunMuzzleWorldPosition();
        var bullet = _bulletFactory.CreatePlayerBullet(spawnPosition, direction);
        BulletFired?.Invoke(bullet);

        StructuredLog.Info("Player", nameof(Player), nameof(HandleShooting), "Bullet fired", new
        {
            bulletId = bullet.Id.ToString(),
            spawn = new { x = spawnPosition.X, y = spawnPosition.Y },
            dir = new { x = direction.X, y = direction.Y },
            damage = bullet.Damage,
            interval,
            rapidFireActive = _rapidFireTimer > 0f
        }, Id.ToString());

        // Enter Shoot state (non-looping clip). The state machine will transition back when the clip finishes.
        if (_state != PlayerState.Dead)
        {
            _state = PlayerState.Shoot;
            if (Animator != null)
            {
                Animator.Play(ClipShoot);
                Animator.Restart();
            }
        }
    }

    private Vector2 GetGunMuzzleWorldPosition()
    {
        // Match DrawGunOverlay() positioning so bullets appear to exit from the gun sprite.
        var frame = Animator?.CurrentFrame ?? Rectangle.Empty;
        var frameWidth = frame != Rectangle.Empty ? frame.Width : _frameWidth;
        var frameHeight = frame != Rectangle.Empty ? frame.Height : _frameHeight;

        var anchorX = IsFacingRight
            ? GunAnchorX
            : Math.Max(0, frameWidth - GunAnchorX - GunNominalWidth);
        var anchorY = Math.Clamp(GunAnchorY, 0, Math.Max(0, frameHeight - 1));

        var gunLeftX = Position.X + anchorX * RenderScale;
        var gunTopY = Position.Y + anchorY * RenderScale;
        var gunWidth = GunNominalWidth * RenderScale;
        var gunHeight = GunNominalHeight * RenderScale;

        var muzzleX = IsFacingRight ? (gunLeftX + gunWidth) : gunLeftX;
        var muzzleY = gunTopY + gunHeight * 0.5f;
        return new Vector2(muzzleX, muzzleY);
    }

    public override void TakeDamage(int amount, Vector2? hitDirection = null)
    {
        if (_health <= 0)
        {
            return;
        }

        var before = _health;

        _health -= amount;
        TriggerFlash(Color.White, 0.12f);
        if (hitDirection.HasValue)
        {
            var dir = hitDirection.Value;
            if (dir != Vector2.Zero)
            {
                dir.Normalize();
            }
            ApplyImpulse(-dir * 220f);
            _knockbackTimer = 0.2f;
        }

        if (_health <= 0)
        {
            EnterDeadState();
        }

        StructuredLog.Warn("Player", nameof(Player), nameof(TakeDamage), "Player took damage", new
        {
            amount,
            healthBefore = before,
            healthAfter = _health,
            hitDirection = hitDirection.HasValue ? new { x = hitDirection.Value.X, y = hitDirection.Value.Y } : null,
            isDead = _health <= 0
        }, Id.ToString());
    }

    public void Heal(int amount)
    {
        var before = _health;
        _health = MathHelper.Clamp(_health + amount, 0, MaxHealth);
        StructuredLog.Info("Player", nameof(Player), nameof(Heal), "Player healed", new
        {
            amount,
            healthBefore = before,
            healthAfter = _health
        }, Id.ToString());
    }

    public void Respawn(Vector2 spawnPosition)
    {
        StructuredLog.Info("Player", nameof(Player), nameof(Respawn), "Player respawn", new
        {
            spawn = new { x = spawnPosition.X, y = spawnPosition.Y }
        }, Id.ToString());

        Position = spawnPosition;
        Velocity = Vector2.Zero;
        _health = MaxHealth;
        IsActive = true;
        _rapidFireTimer = 0f;
        _knockbackTimer = 0f;
        _fireCooldown = 0f;
        _fireBuffer = 0f;
        _deathTimer = 0f;
        _state = PlayerState.Idle;

        Animator?.Play(ClipIdle);
    }

    private void UpdateState(float dt)
    {
        if (_state == PlayerState.Dead)
        {
            return;
        }

        var before = _state;

        // In-air state has priority unless we're playing the Shoot clip.
        var airborne = !_isGrounded;

        // Shoot state persists until its animation finishes.
        if (_state == PlayerState.Shoot)
        {
            if (Animator == null || !_hasSheetClips || Animator.IsFinished)
            {
                if (airborne)
                {
                    _state = PlayerState.Jump;
                }
                else
                {
                    _state = DetermineGroundState();
                }
            }

            return;
        }

        _state = airborne ? PlayerState.Jump : DetermineGroundState();

        if (before != _state)
        {
            StructuredLog.Debug("Player", nameof(Player), nameof(UpdateState), "Player state transition", new
            {
                from = before.ToString(),
                to = _state.ToString(),
                isGrounded = _isGrounded,
                velocity = new { x = Velocity.X, y = Velocity.Y }
            }, Id.ToString());
        }
    }

    private PlayerState DetermineGroundState()
    {
        if (Math.Abs(Velocity.X) <= 5f)
        {
            return PlayerState.Idle;
        }

        return _input.IsRunHeld() ? PlayerState.Run : PlayerState.Walk;
    }

    private void UpdateAnimation()
    {
        if (Animator == null || !_hasSheetClips)
        {
            return;
        }

        switch (_state)
        {
            case PlayerState.Walk:
                Animator.Play(ClipWalk);
                break;
            case PlayerState.Run:
                Animator.Play(ClipRun);
                break;
            case PlayerState.Jump:
                Animator.Play(ClipJump);
                break;
            case PlayerState.Shoot:
                // Already kicked when firing; keep it.
                Animator.Play(ClipShoot);
                break;
            case PlayerState.Dead:
                Animator.Play(ClipDeath);
                break;
            default:
                Animator.Play(ClipIdle);
                break;
        }
    }

    private void EnterDeadState()
    {
        _state = PlayerState.Dead;
        Velocity = Vector2.Zero;

        if (Animator != null && _hasSheetClips)
        {
            Animator.Play(ClipDeath);
            Animator.Restart();
            // Duration: frames * frameTime. Death clip is 6 frames @ 10fps => 0.6s.
            _deathTimer = 0.7f;
        }
        else
        {
            _deathTimer = 0.1f;
        }
    }

    private static bool TryGetPlayerSheetLayout(Texture2D texture, out int rows, out int frameWidth, out int frameHeight)
    {
        rows = 0;
        frameWidth = 0;
        frameHeight = 0;

        if (texture == null)
        {
            return false;
        }

        // We require exactly the expected columns.
        if (texture.Width <= 0 || texture.Height <= 0 || (texture.Width % SheetColumns) != 0)
        {
            rows = 0;
            return false;
        }

        frameWidth = texture.Width / SheetColumns;
        if (frameWidth <= 0)
        {
            rows = 0;
            frameWidth = 0;
            return false;
        }

        // Support:
        // - Legacy sheets: square frames (e.g. 32x32) => typically 4-5 logical rows
        // - New sheets: 2:1 aspect frames (e.g. 32x64) => typically 4-5 logical rows
        // Prefer whichever interpretation yields a sane logical row count.
        var squareOk = (texture.Height % frameWidth) == 0;
        var tallOk = (texture.Height % (frameWidth * 2)) == 0;

        var rowsSquare = squareOk ? (texture.Height / frameWidth) : 0;
        var rowsTall = tallOk ? (texture.Height / (frameWidth * 2)) : 0;

        if (rowsTall is >= 4 and <= 6)
        {
            frameHeight = frameWidth * 2;
            rows = rowsTall;
        }
        else if (rowsSquare is >= 4 and <= 6)
        {
            frameHeight = frameWidth;
            rows = rowsSquare;
        }
        else if (tallOk)
        {
            frameHeight = frameWidth * 2;
            rows = rowsTall;
        }
        else if (squareOk)
        {
            frameHeight = frameWidth;
            rows = rowsSquare;
        }
        else
        {
            rows = 0;
            frameWidth = 0;
            frameHeight = 0;
            return false;
        }

        // At least 4 rows (idle/locomotion/shoot/death).
        if (rows < 4)
        {
            rows = 0;
            frameWidth = 0;
            frameHeight = 0;
            return false;
        }

        return true;
    }

    private void AddPlayerSheetClips(int rows)
    {
        // Supported layouts:
        // - v5: 6x5 => Idle, Walk/Run, Jump, Shoot, Death
        // - v4: 6x4 => Idle, Run, Shoot, Death (Jump will reuse locomotion frames)
        var hasJumpRow = rows >= 5;

        // Row indices depend on layout.
        var idleRow = 0;
        var locomotionRow = 1;
        var jumpRow = hasJumpRow ? 2 : locomotionRow;
        var shootRow = hasJumpRow ? 3 : 2;
        var deathRow = hasJumpRow ? 4 : 3;

        var idleFrames = new List<Rectangle>(4);
        for (var i = 0; i < 4; i++)
        {
            idleFrames.Add(new Rectangle(i * _frameWidth, idleRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var locomotionFrames = new List<Rectangle>(6);
        for (var i = 0; i < 6; i++)
        {
            locomotionFrames.Add(new Rectangle(i * _frameWidth, locomotionRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var jumpFrames = new List<Rectangle>(6);
        for (var i = 0; i < 6; i++)
        {
            jumpFrames.Add(new Rectangle(i * _frameWidth, jumpRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var shootFrames = new List<Rectangle>(4);
        for (var i = 0; i < 4; i++)
        {
            shootFrames.Add(new Rectangle(i * _frameWidth, shootRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var deathFrames = new List<Rectangle>(6);
        for (var i = 0; i < 6; i++)
        {
            deathFrames.Add(new Rectangle(i * _frameWidth, deathRow * _frameHeight, _frameWidth, _frameHeight));
        }

        Animator!.AddClip(new AnimationClip(ClipIdle, idleFrames, framesPerSecond: 8f, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipWalk, locomotionFrames, framesPerSecond: 8f, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipRun, locomotionFrames, framesPerSecond: 12f, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipJump, jumpFrames, framesPerSecond: 10f, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipShoot, shootFrames, framesPerSecond: 12f, isLooping: false));
        Animator!.AddClip(new AnimationClip(ClipDeath, deathFrames, framesPerSecond: 10f, isLooping: false));
    }

    public void ApplyPowerUp(PowerUpType type)
    {
        StructuredLog.Info("Player", nameof(Player), nameof(ApplyPowerUp), "PowerUp applied", new
        {
            type = type.ToString(),
            health = _health,
            rapidFireTimer = _rapidFireTimer
        }, Id.ToString());

        switch (type)
        {
            case PowerUpType.Health:
                Heal(2);
                break;
            case PowerUpType.RapidFire:
                _rapidFireTimer = 5f;
                break;
            case PowerUpType.ScoreBoost:
                ScoreBonusAwarded?.Invoke(500);
                break;
        }

        StructuredLog.Info("Player", nameof(Player), nameof(ApplyPowerUp), "PowerUp applied (post)", new
        {
            type = type.ToString(),
            health = _health,
            rapidFireTimer = _rapidFireTimer
        }, Id.ToString());
    }
}
