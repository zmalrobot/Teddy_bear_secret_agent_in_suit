using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Core.Camera;

/// <summary>
/// Minimal 2D camera tracking a target position with damping.
/// </summary>
public sealed class Camera2D
{
    private readonly Viewport _viewport;
    private Vector2 _position;
    private Vector2 _target;
    private float _smoothness;
    private readonly ScreenShake _shake;

    /// <param name="smoothness">Higher values converge faster. Typical range: 6-14.</param>
    public Camera2D(Viewport viewport, float smoothness = 10f, ScreenShake? shake = null)
    {
        _viewport = viewport;
        _smoothness = Math.Max(0f, smoothness);
        _shake = shake ?? new ScreenShake();
    }

    public Vector2 Position => _position;

    public Matrix GetViewMatrix()
    {
        var totalPosition = _position + _shake.Offset;
        return Matrix.CreateTranslation(new Vector3(-totalPosition, 0f));
    }

    public void SetTarget(Vector2 target)
    {
        _target = new Vector2(target.X - _viewport.Width * 0.5f, target.Y - _viewport.Height * 0.5f);
    }

    public void SetSmoothness(float smoothness)
    {
        _smoothness = Math.Max(0f, smoothness);
    }

    public void Update(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

        // Exponential smoothing: stable across frame rates.
        if (_smoothness <= 0f)
        {
            _position = _target;
        }
        else
        {
            var t = 1f - (float)Math.Exp(-_smoothness * dt);
            _position = Vector2.Lerp(_position, _target, t);
        }

        _shake.Update(dt);
    }

    public void Shake(float intensity, float duration)
    {
        _shake.Trigger(intensity, duration);
    }
}
