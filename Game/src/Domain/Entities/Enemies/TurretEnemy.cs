using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Entities;

/// <summary>
/// Stationary enemy that fires a spread of bullets to lock down space.
/// </summary>
public sealed class TurretEnemy : Enemy
{
    private float _fireTimer;
    private float _fireIntervalSeconds;

    public TurretEnemy(Texture2D texture, Vector2 position, Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory)
        : base(texture, position, playerPositionProvider, bulletFactory, health: 6)
    {
        _fireIntervalSeconds = 1.8f;
        _fireTimer = 0.8f;
    }

    public override void SetFireIntervalSeconds(float seconds)
    {
        if (seconds <= 0f)
        {
            return;
        }

        _fireIntervalSeconds = Math.Clamp(seconds, 0.05f, 999f);
        _fireTimer = Math.Min(_fireTimer, _fireIntervalSeconds);
    }

    protected override void UpdateBehavior(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _fireTimer -= dt;
        if (_fireTimer <= 0f)
        {
            _fireTimer = _fireIntervalSeconds;
            FireSpread();
        }
    }

    private void FireSpread()
    {
        var baseDirection = DirectionToPlayer();

        StructuredLog.Info("AI", nameof(TurretEnemy), nameof(FireSpread), "Turret fire spread", new
        {
            baseDir = new { x = baseDirection.X, y = baseDirection.Y }
        }, Id.ToString());

        RaiseShot();
        EmitBullet(baseDirection);
        var left = new Vector2(baseDirection.X, baseDirection.Y);
        left = Vector2.TransformNormal(left, Matrix.CreateRotationZ(MathHelper.ToRadians(-15f)));
        var right = Vector2.TransformNormal(baseDirection, Matrix.CreateRotationZ(MathHelper.ToRadians(15f)));
        EmitBullet(Vector2.Normalize(left));
        EmitBullet(Vector2.Normalize(right));
    }
}
