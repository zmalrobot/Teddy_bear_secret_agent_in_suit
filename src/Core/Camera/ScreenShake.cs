using System;
using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.Camera;

/// <summary>
/// Small, reusable shake generator that can be shared across cameras or effects.
/// </summary>
public sealed class ScreenShake
{
    private readonly Random _random = new();
    private float _timer;
    private float _duration;
    private float _magnitude;

    public Vector2 Offset { get; private set; }

    public void Trigger(float intensity, float durationSeconds)
    {
        _magnitude = Math.Max(_magnitude, intensity);
        _duration = Math.Max(_duration, durationSeconds);
        _timer = Math.Max(_timer, durationSeconds);
    }

    public void Update(float dt)
    {
        if (_timer <= 0f)
        {
            Offset = Vector2.Zero;
            _magnitude = 0f;
            _duration = 0f;
            return;
        }

        _timer -= dt;
        var progress = _duration > 0f ? _timer / _duration : 0f;
        var falloff = Math.Max(progress, 0f);
        var magnitude = _magnitude * falloff;
        Offset = new Vector2(RandomRange(), RandomRange()) * magnitude;

        if (_timer <= 0f)
        {
            Offset = Vector2.Zero;
            _magnitude = 0f;
            _duration = 0f;
        }
    }

    private float RandomRange() => (float)(_random.NextDouble() * 2.0 - 1.0);
}
