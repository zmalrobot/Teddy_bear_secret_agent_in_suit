using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.PowerUps;

namespace BlipBlopClone.Domain.Entities;

public sealed class PowerUp : Entity
{
    private readonly PowerUpType _type;
    private readonly float _hoverAmplitude;
    private readonly float _hoverSpeed;
    private float _hoverTimer;
    private readonly float _baseY;

    public PowerUp(Texture2D texture, Vector2 position, PowerUpType type)
        : base(texture, position)
    {
        _type = type;
        _hoverAmplitude = 6f;
        _hoverSpeed = 2f;
        _baseY = position.Y;
    }

    public PowerUpType Type => _type;

    public override void Update(GameTime gameTime)
    {
        _hoverTimer += (float)gameTime.ElapsedGameTime.TotalSeconds * _hoverSpeed;
        var offsetY = (float)Math.Sin(_hoverTimer) * _hoverAmplitude;
        Position = new Vector2(Position.X, _baseY + offsetY);
    }
}
