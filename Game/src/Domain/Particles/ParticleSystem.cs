using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Domain.Particles;

/// <summary>
/// CPU particle system for bursts like explosions or impacts.
/// </summary>
public sealed class ParticleSystem
{
    private readonly List<Particle> _particles = new();
    private readonly Random _random = new();
    private readonly Texture2D _particleTexture;

    public ParticleSystem(Texture2D particleTexture)
    {
        _particleTexture = particleTexture;
    }

    public void SpawnBurst(Vector2 origin, Color color, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = (float)(_random.NextDouble() * MathHelper.TwoPi);
            var speed = (float)_random.NextDouble() * 140f + 60f;
            _particles.Add(new Particle
            {
                Position = origin,
                Velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed,
                Color = color,
                Lifetime = 0.6f,
                Age = 0f,
                Size = (float)_random.NextDouble() * 0.8f + 0.4f
            });
        }
    }

    public void SpawnImpact(Vector2 origin, Color color, int count = 8)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = (float)(_random.NextDouble() * MathHelper.TwoPi);
            var speed = (float)_random.NextDouble() * 80f + 40f;
            _particles.Add(new Particle
            {
                Position = origin,
                Velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * speed,
                Color = color,
                Lifetime = 0.35f,
                Age = 0f,
                Size = (float)_random.NextDouble() * 0.5f + 0.3f
            });
        }
    }

    public void SpawnMuzzleFlash(Vector2 origin, Vector2 direction, Color color)
    {
        if (direction == Vector2.Zero)
        {
            direction = Vector2.UnitX;
        }

        direction.Normalize();
        for (var i = 0; i < 3; i++)
        {
            var jitter = new Vector2((float)(_random.NextDouble() - 0.5f), (float)(_random.NextDouble() - 0.5f)) * 0.5f;
            var velocity = (direction + jitter) * ((float)_random.NextDouble() * 120f + 80f);
            _particles.Add(new Particle
            {
                Position = origin,
                Velocity = velocity,
                Color = color,
                Lifetime = 0.18f,
                Age = 0f,
                Size = (float)_random.NextDouble() * 0.6f + 0.4f
            });
        }
    }

    public void Update(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var particle = _particles[i];
            particle.Age += dt;
            if (particle.Age >= particle.Lifetime)
            {
                _particles.RemoveAt(i);
                continue;
            }

            particle.Position += particle.Velocity * dt;
            particle.Velocity *= 0.92f;
            _particles[i] = particle;
        }
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        foreach (var particle in _particles)
        {
            var alpha = 1f - (particle.Age / particle.Lifetime);
            spriteBatch.Draw(_particleTexture, particle.Position, null, particle.Color * alpha, 0f, Vector2.Zero, particle.Size, SpriteEffects.None, 0f);
        }
    }
}
