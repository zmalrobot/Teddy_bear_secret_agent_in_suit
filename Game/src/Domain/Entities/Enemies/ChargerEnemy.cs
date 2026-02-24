using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Entities;

/// <summary>
/// Waits for player proximity before lunging in a straight line burst.
/// </summary>
public sealed class ChargerEnemy : Enemy
{
    private readonly float _triggerRange;
    private readonly float _chargeSpeed;
    private float _cooldownDuration;
    private float _cooldown;
    private Vector2 _chargeDirection;

    public ChargerEnemy(Texture2D texture, Vector2 position, Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory, float triggerRange = 260f, float chargeSpeed = 420f, float cooldownDuration = 2.5f)
        : base(texture, position, playerPositionProvider, bulletFactory, health: 4)
    {
        _triggerRange = triggerRange;
        _chargeSpeed = chargeSpeed;
        _cooldownDuration = cooldownDuration;
    }

    public override void SetFireIntervalSeconds(float seconds)
    {
        if (seconds <= 0f)
        {
            return;
        }

        _cooldownDuration = Math.Clamp(seconds, 0.05f, 999f);
        _cooldown = Math.Min(_cooldown, _cooldownDuration);
    }

    protected override void UpdateBehavior(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_cooldown > 0f)
        {
            _cooldown -= dt;
            Velocity *= 0.9f;
            return;
        }

        var toPlayer = PlayerPositionProvider() - Position;
        var distance = toPlayer.Length();
        if (distance <= _triggerRange)
        {
            _chargeDirection = Vector2.Normalize(toPlayer);
            Velocity = _chargeDirection * _chargeSpeed;
            _cooldown = _cooldownDuration;

            StructuredLog.Info("AI", nameof(ChargerEnemy), nameof(UpdateBehavior), "Charge triggered", new
            {
                distance,
                triggerRange = _triggerRange,
                chargeSpeed = _chargeSpeed,
                cooldown = _cooldownDuration,
                dir = new { x = _chargeDirection.X, y = _chargeDirection.Y }
            }, Id.ToString());

            RaiseShot();
            EmitBullet(_chargeDirection);
        }
        else
        {
            Velocity = Vector2.Zero;
        }
    }
}
