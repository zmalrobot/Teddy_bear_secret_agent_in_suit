using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Entities;

/// <summary>
/// Walks back and forth along a horizontal lane while peppering the player with shots.
/// </summary>
public sealed class PatrolEnemy : Enemy
{
    private readonly float _patrolDistance;
    private readonly float _moveSpeed;
    private readonly Vector2 _origin;
    private float _fireTimer;
    private float _fireIntervalSeconds;
    private int _direction = 1;

    public PatrolEnemy(Texture2D texture, Vector2 position, Func<Vector2> playerPositionProvider, IBulletFactory bulletFactory, float patrolDistance = 160f, float moveSpeed = 110f)
        : base(texture, position, playerPositionProvider, bulletFactory)
    {
        _origin = position;
        _patrolDistance = patrolDistance;
        _moveSpeed = moveSpeed;
        _fireIntervalSeconds = 1.4f;
        _fireTimer = 1f;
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
        var targetSpeed = _direction * _moveSpeed;
        Velocity = new Vector2(MathHelper.Lerp(Velocity.X, targetSpeed, 0.2f), Velocity.Y);

        if (Position.X > _origin.X + _patrolDistance)
        {
            _direction = -1;
            StructuredLog.Debug("AI", nameof(PatrolEnemy), nameof(UpdateBehavior), "Patrol direction flip", new
            {
                direction = _direction,
                originX = _origin.X,
                patrolDistance = _patrolDistance,
                positionX = Position.X
            }, Id.ToString());
        }
        else if (Position.X < _origin.X - _patrolDistance)
        {
            _direction = 1;
            StructuredLog.Debug("AI", nameof(PatrolEnemy), nameof(UpdateBehavior), "Patrol direction flip", new
            {
                direction = _direction,
                originX = _origin.X,
                patrolDistance = _patrolDistance,
                positionX = Position.X
            }, Id.ToString());
        }

        IsFacingRight = _direction >= 0;
        _fireTimer -= dt;
        if (_fireTimer <= 0f)
        {
            _fireTimer = _fireIntervalSeconds;
            RaiseShot();
            EmitBullet(DirectionToPlayer());
        }
    }
}
