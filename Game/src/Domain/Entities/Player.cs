using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Core.Input;
using BlipBlopClone.Core.Player;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Domain.PowerUps;
using BlipBlopClone.Services.Diagnostics;
using Common.Player;

namespace BlipBlopClone.Domain.Entities;

public sealed class Player : Entity
{
    private readonly PlayerTuningConfig _tuning;

    private readonly IInputService _input;
    private readonly IBulletFactory _bulletFactory;
    private float _fireCooldown;
    private float _fireBuffer;
    private bool _isGrounded;
    private int _health;
    private float _rapidFireTimer;
    private float _knockbackTimer;
    private float _deathTimer;
    private float _baseFireIntervalSeconds;
    private IReadOnlyList<Rectangle>? _shootFrames;
    private float _cachedShootClipFps = -1f;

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

    public Player(Texture2D texture, Vector2 position, IInputService input, IBulletFactory bulletFactory, PlayerTuningConfig? tuning = null)
        : base(texture, position)
    {
        _tuning = tuning ?? new PlayerTuningConfig();
        _tuning.Sanitize();

        _input = input;
        _bulletFactory = bulletFactory;

        _health = _tuning.MaxHealth;
        _baseFireIntervalSeconds = _tuning.DefaultFireIntervalSeconds;
        GroundLevel = _tuning.DefaultGroundLevel;

        Animator = new SpriteAnimator();

        if (TryGetPlayerSheetLayout(texture, _tuning.SheetColumns, _tuning.SheetMinRows, out var rows, out var frameWidth, out var frameHeight))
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
            maxHealth = _tuning.MaxHealth,
            hasSheetClips = _hasSheetClips
        }, Id.ToString());
    }

    public event Action<Bullet>? BulletFired;
    public event Action<int>? ScoreBonusAwarded;
    public event Action? Jumped;
    public event Action? Died;

    public int Health => _health;
    public int MaxHitPoints => _tuning.MaxHealth;

    public float GroundLevel { get; set; }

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
        if (secondsBetweenShots <= _tuning.FireIntervalInvalidThresholdSeconds)
        {
            secondsBetweenShots = _tuning.DefaultFireIntervalSeconds;
        }

        _baseFireIntervalSeconds = MathHelper.Clamp(secondsBetweenShots, _tuning.FireIntervalClampMinSeconds, _tuning.FireIntervalClampMaxSeconds);

        EnsureShootClipMatchesInterval(_baseFireIntervalSeconds);

        StructuredLog.Info("Player", nameof(Player), nameof(SetGunFireIntervalSeconds), "Gun fire interval updated", new
        {
            requestedSeconds = original,
            appliedSeconds = _baseFireIntervalSeconds
        }, Id.ToString());
    }

    public Texture2D? HandTexture { get; set; }
    public Texture2D? GunTexture { get; set; }

    public string DebugState => _state.ToString();
    public string DebugClip => Animator?.CurrentClipName ?? string.Empty;
    public bool DebugIsGrounded => _isGrounded;
    public float DebugFireCooldown => _fireCooldown;

    public override Rectangle BoundingBox
    {
        get
        {
            var scale = _tuning.RenderScale;
            if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
            {
                return new Rectangle(
                    (int)Position.X,
                    (int)Position.Y,
                    (int)(Animator.CurrentFrame.Width * scale),
                    (int)(Animator.CurrentFrame.Height * scale));
            }

            return new Rectangle(
                (int)Position.X,
                (int)Position.Y,
                (int)(Texture.Width * scale),
                (int)(Texture.Height * scale));
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        var effects = IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        var scale = _tuning.RenderScale;

        if (Animator != null && Animator.CurrentFrame != Rectangle.Empty)
        {
            spriteBatch.Draw(
                Texture,
                Position,
                Animator.CurrentFrame,
                CurrentTint(),
                0f,
                Vector2.Zero,
                scale,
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
                scale,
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

        var scale = _tuning.RenderScale;

        spriteBatch.Draw(
            HandTexture,
            Position,
            null,
            Color.White,
            0f,
            Vector2.Zero,
            scale,
            effects,
            0f);
    }

    private void DrawGunOverlay(SpriteBatch spriteBatch)
    {
        if (GunTexture == null)
        {
            return;
        }

        var scale = _tuning.RenderScale;
        var gunNominalWidth = _tuning.GunNominalWidth;
        var gunNominalHeight = _tuning.GunNominalHeight;
        var gunAnchorX = _tuning.GunAnchorX;
        var gunAnchorY = _tuning.GunAnchorY;

        // Determine current frame size (usually 32x32) so we can mirror the anchor when facing left.
        var frame = Animator?.CurrentFrame ?? Rectangle.Empty;
        var frameWidth = frame != Rectangle.Empty ? frame.Width : _frameWidth;
        var frameHeight = frame != Rectangle.Empty ? frame.Height : _frameHeight;

        // Position is treated as the player's top-left for drawing.
        var renderTopLeft = Position;

        // Anchor inside the frame; mirror within the frame when facing left.
        var anchorX = IsFacingRight
            ? gunAnchorX
            : Math.Max(0, frameWidth - gunAnchorX - gunNominalWidth);
        // Clamp so the gun rectangle stays within the player frame.
        var anchorY = Math.Clamp(gunAnchorY, 0, Math.Max(0, frameHeight - gunNominalHeight));

        var desiredLeftX = renderTopLeft.X + anchorX * scale;
        var desiredTopY = renderTopLeft.Y + anchorY * scale;

        // Draw into a fixed destination rectangle so sprite effects flip within the rectangle
        // (no positional shifting when facing left).
        var dest = new Rectangle(
            (int)desiredLeftX,
            (int)desiredTopY,
            (int)(gunNominalWidth * scale),
            (int)(gunNominalHeight * scale));

        var effects = IsFacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        spriteBatch.Draw(GunTexture, dest, null, Color.White, 0f, Vector2.Zero, effects, 0f);
    }

    public override void Update(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

        if (_state != PlayerState.Dead)
        {
            HandleMovement(dt);
            // Treat knockback as a "hurt" window where firing is disabled.
            if (_knockbackTimer <= 0f)
            {
                HandleShooting(dt);
            }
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
        var deadzone = _tuning.MovementInputDeadzone;
        var wantsRun = _input.IsRunHeld() && Math.Abs(movement.X) > deadzone;
        var maxSpeed = wantsRun ? _tuning.RunMaxSpeed : _tuning.WalkMaxSpeed;

        // Horizontal acceleration + friction.
        var vx = Velocity.X;
        if (_knockbackTimer <= 0f)
        {
            if (Math.Abs(movement.X) > deadzone)
            {
                vx += movement.X * _tuning.Acceleration * dt;
            }
            else
            {
                // Friction towards zero.
                var sign = Math.Sign(vx);
                var newAbs = Math.Max(0f, Math.Abs(vx) - _tuning.Friction * dt);
                vx = newAbs * sign;
            }

            vx = MathHelper.Clamp(vx, -maxSpeed, maxSpeed);
        }
        else
        {
            // While in knockback, ease back to input control gradually.
            var target = movement.X * maxSpeed;
            vx = MathHelper.Lerp(vx, target, _tuning.KnockbackEaseToControlSpeed * dt);
        }

        Velocity = new Vector2(vx, Velocity.Y);
        if (Math.Abs(movement.X) > deadzone)
        {
            IsFacingRight = movement.X >= 0f;
        }

        if (_input.IsJumpPressed() && _isGrounded)
        {
            Velocity = new Vector2(Velocity.X, -_tuning.JumpStrength);
            _isGrounded = false;
            Jumped?.Invoke();
        }

        Velocity = new Vector2(Velocity.X, Velocity.Y + _tuning.Gravity * dt);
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

        var eps = _tuning.WorldBoundsClampEpsilon;
        if (Math.Abs(clampedX - Position.X) > eps)
        {
            Position = new Vector2(clampedX, Position.Y);
            Velocity = new Vector2(0f, Velocity.Y);
        }

        if (Math.Abs(clampedY - Position.Y) > eps)
        {
            Position = new Vector2(Position.X, clampedY);
            Velocity = new Vector2(Velocity.X, 0f);
        }
    }

    private void HandleShooting(float dt)
    {
        var interval = _rapidFireTimer > 0f
            ? _baseFireIntervalSeconds * _tuning.RapidFireIntervalMultiplier
            : _baseFireIntervalSeconds;

        // Buffer new presses so shots come out as soon as cooldown clears.
        if (_input.IsFirePressed())
        {
            _fireBuffer = _tuning.FireBufferWindowSeconds;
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
                EnsureShootClipMatchesInterval(interval);
                Animator.Play(ClipShoot);
                Animator.Restart();
            }
        }
    }

    private void EnsureShootClipMatchesInterval(float secondsBetweenShots)
    {
        if (Animator == null || _shootFrames == null || _shootFrames.Count == 0)
        {
            return;
        }

        if (secondsBetweenShots <= 0f)
        {
            return;
        }

        var desiredFps = _shootFrames.Count / secondsBetweenShots;

        // Avoid churn for tiny floating point changes.
        const float epsilon = 0.001f;
        if (Math.Abs(desiredFps - _cachedShootClipFps) <= epsilon)
        {
            return;
        }

        _cachedShootClipFps = desiredFps;
        Animator.AddClip(new AnimationClip(ClipShoot, _shootFrames, framesPerSecond: desiredFps, isLooping: false));
    }

    private Vector2 GetGunMuzzleWorldPosition()
    {
        var scale = _tuning.RenderScale;
        var gunNominalWidth = _tuning.GunNominalWidth;
        var gunNominalHeight = _tuning.GunNominalHeight;
        var gunAnchorX = _tuning.GunAnchorX;
        var gunAnchorY = _tuning.GunAnchorY;
        // Match DrawGunOverlay() positioning so bullets appear to exit from the gun sprite.
        var frame = Animator?.CurrentFrame ?? Rectangle.Empty;
        var frameWidth = frame != Rectangle.Empty ? frame.Width : _frameWidth;
        var frameHeight = frame != Rectangle.Empty ? frame.Height : _frameHeight;

        var anchorX = IsFacingRight
            ? gunAnchorX
            : Math.Max(0, frameWidth - gunAnchorX - gunNominalWidth);
        // Keep the muzzle inside the player frame so bullets don't spawn below the feet.
        var anchorY = Math.Clamp(gunAnchorY, 0, Math.Max(0, frameHeight - gunNominalHeight));

        var gunLeftX = Position.X + anchorX * scale;
        var gunTopY = Position.Y + anchorY * scale;
        var gunWidth = gunNominalWidth * scale;
        var gunHeight = gunNominalHeight * scale;

        var muzzleX = IsFacingRight ? (gunLeftX + gunWidth) : gunLeftX;
        var muzzleY = gunTopY + gunHeight * _tuning.GunMuzzleYOffsetFactor;

        // Prevent bullets from spawning inside floor/wall colliders when the gun is placed too low.
        // (CollisionSystem resolves bullet/static collisions immediately in the same frame as spawn.)
        const float minMuzzleClearanceArtPixels = 4f;
        var minMuzzleClearanceWorld = minMuzzleClearanceArtPixels * scale;
        var feetY = Position.Y + frameHeight * scale;
        muzzleY = Math.Min(muzzleY, feetY - minMuzzleClearanceWorld);

        // Nudge slightly forward so the bullet doesn't start intersecting a nearby wall/tile.
        muzzleX += (IsFacingRight ? 1f : -1f) * (2f * scale);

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
        TriggerFlash(Color.White, _tuning.DamageFlashSeconds);
        if (hitDirection.HasValue)
        {
            var dir = hitDirection.Value;
            if (dir != Vector2.Zero)
            {
                dir.Normalize();
            }
            ApplyImpulse(-dir * _tuning.KnockbackImpulse);
            _knockbackTimer = _tuning.KnockbackDurationSeconds;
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
        _health = MathHelper.Clamp(_health + amount, 0, _tuning.MaxHealth);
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
        _health = _tuning.MaxHealth;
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
        if (Math.Abs(Velocity.X) <= _tuning.IdleSpeedThreshold)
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

        // Fire before the timer-based deactivate so gameplay can react immediately.
        Died?.Invoke();

        if (Animator != null && _hasSheetClips)
        {
            Animator.Play(ClipDeath);
            Animator.Restart();
            // Duration: frames * frameTime. Death clip is 6 frames @ 10fps => 0.6s.
            _deathTimer = _tuning.DeathTimerSecondsWithSheetClips;
        }
        else
        {
            _deathTimer = _tuning.DeathTimerSecondsWithoutSheetClips;
        }
    }

    private static bool TryGetPlayerSheetLayout(Texture2D texture, int sheetColumns, int minRows, out int rows, out int frameWidth, out int frameHeight)
    {
        rows = 0;
        frameWidth = 0;
        frameHeight = 0;

        sheetColumns = Math.Max(1, sheetColumns);
        minRows = Math.Max(1, minRows);

        if (texture == null)
        {
            return false;
        }

        // We require exactly the expected columns.
        if (texture.Width <= 0 || texture.Height <= 0 || (texture.Width % sheetColumns) != 0)
        {
            rows = 0;
            return false;
        }

        frameWidth = texture.Width / sheetColumns;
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

        // At least the configured minimum rows.
        if (rows < minRows)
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
        var sheetColumns = Math.Max(1, _tuning.SheetColumns);
        var hasJumpRow = rows >= _tuning.SheetHasJumpRowMinRows;

        static int ClampRow(int value, int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            return Math.Clamp(value, 0, maxExclusive - 1);
        }

        var idleRow = ClampRow(_tuning.SheetIdleRow, rows);
        var locomotionRow = ClampRow(_tuning.SheetLocomotionRow, rows);

        var jumpRow = 0;
        var shootRow = 0;
        var deathRow = 0;

        if (hasJumpRow)
        {
            jumpRow = ClampRow(_tuning.SheetJumpRowWhenPresent, rows);
            shootRow = ClampRow(_tuning.SheetShootRowWhenJumpPresent, rows);
            deathRow = ClampRow(_tuning.SheetDeathRowWhenJumpPresent, rows);
        }
        else
        {
            // No dedicated jump row: jump will reuse locomotion frames.
            jumpRow = locomotionRow;
            shootRow = ClampRow(_tuning.SheetShootRowWhenJumpAbsent, rows);
            deathRow = ClampRow(_tuning.SheetDeathRowWhenJumpAbsent, rows);
        }

        var idleCount = Math.Clamp(_tuning.IdleFrameCount, 1, sheetColumns);
        var locoCount = Math.Clamp(_tuning.LocomotionFrameCount, 1, sheetColumns);
        var jumpCount = Math.Clamp(_tuning.JumpFrameCount, 1, sheetColumns);
        var shootCount = Math.Clamp(_tuning.ShootFrameCount, 1, sheetColumns);
        var deathCount = Math.Clamp(_tuning.DeathFrameCount, 1, sheetColumns);

        var idleFrames = new List<Rectangle>(idleCount);
        for (var i = 0; i < idleCount; i++)
        {
            idleFrames.Add(new Rectangle(i * _frameWidth, idleRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var locomotionFrames = new List<Rectangle>(locoCount);
        for (var i = 0; i < locoCount; i++)
        {
            locomotionFrames.Add(new Rectangle(i * _frameWidth, locomotionRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var jumpFrames = new List<Rectangle>(jumpCount);
        for (var i = 0; i < jumpCount; i++)
        {
            jumpFrames.Add(new Rectangle(i * _frameWidth, jumpRow * _frameHeight, _frameWidth, _frameHeight));
        }

        var shootFrames = new List<Rectangle>(shootCount);
        for (var i = 0; i < shootCount; i++)
        {
            shootFrames.Add(new Rectangle(i * _frameWidth, shootRow * _frameHeight, _frameWidth, _frameHeight));
        }

        _shootFrames = shootFrames;
        _cachedShootClipFps = -1f;

        var deathFrames = new List<Rectangle>(deathCount);
        for (var i = 0; i < deathCount; i++)
        {
            deathFrames.Add(new Rectangle(i * _frameWidth, deathRow * _frameHeight, _frameWidth, _frameHeight));
        }

        Animator!.AddClip(new AnimationClip(ClipIdle, idleFrames, framesPerSecond: _tuning.IdleFps, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipWalk, locomotionFrames, framesPerSecond: _tuning.WalkFps, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipRun, locomotionFrames, framesPerSecond: _tuning.RunFps, isLooping: true));
        Animator!.AddClip(new AnimationClip(ClipJump, jumpFrames, framesPerSecond: _tuning.JumpFps, isLooping: true));
        // Shoot clip playback speed is driven by gun fire interval (FireRate).
        EnsureShootClipMatchesInterval(_baseFireIntervalSeconds);
        Animator!.AddClip(new AnimationClip(ClipDeath, deathFrames, framesPerSecond: _tuning.DeathFps, isLooping: false));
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
                Heal(_tuning.HealthPowerUpHealAmount);
                break;
            case PowerUpType.RapidFire:
                _rapidFireTimer = _tuning.RapidFireDurationSeconds;
                break;
            case PowerUpType.ScoreBoost:
                ScoreBonusAwarded?.Invoke(_tuning.ScoreBoostAmount);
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
