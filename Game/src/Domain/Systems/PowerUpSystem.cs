using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Domain.PowerUps;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain.Systems;

public sealed class PowerUpSystem
{
    private readonly Texture2D _powerUpTexture;
    private readonly Random _random = new();
    private float _spawnTimer;
    private readonly float _interval;

    public PowerUpSystem(Texture2D texture, float intervalSeconds = 12f)
    {
        _powerUpTexture = texture;
        _interval = intervalSeconds;
        _spawnTimer = intervalSeconds;
    }

    public IEnumerable<PowerUp> Update(GameTime gameTime)
    {
        var spawned = new List<PowerUp>();
        _spawnTimer -= (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_spawnTimer <= 0f)
        {
            _spawnTimer = _interval + (float)_random.NextDouble() * 5f;
            var powerUp = CreateRandomPowerUp();
            spawned.Add(powerUp);

            StructuredLog.Info("Gameplay", nameof(PowerUpSystem), nameof(Update), "PowerUp spawned", new
            {
                powerUpId = powerUp.Id.ToString(),
                type = powerUp.Type.ToString(),
                position = new { x = powerUp.Position.X, y = powerUp.Position.Y },
                nextSpawnInSeconds = _spawnTimer
            });
        }

        return spawned;
    }

    private PowerUp CreateRandomPowerUp()
    {
        var type = (PowerUpType)_random.Next(Enum.GetValues(typeof(PowerUpType)).Length);
        var x = 200f + (float)_random.NextDouble() * 700f;
        var y = 560f;
        return new PowerUp(_powerUpTexture, new Vector2(x, y), type);
    }
}
