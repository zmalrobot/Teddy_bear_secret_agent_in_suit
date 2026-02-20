using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Core.Camera;

/// <summary>
/// Minimal 2D camera tracking a target position with damping.
/// </summary>
public sealed class Camera2D
{
    private Viewport _viewport;
    private Vector2 _position;
    private Vector2 _target;
    private float _smoothness;
    private readonly ScreenShake _shake;
    private float _focusX = 0.5f;
    private float _focusY = 0.75f;
    private float _zoom = 1f;

    /// <param name="smoothness">Higher values converge faster. Typical range: 6-14.</param>
    public Camera2D(Viewport viewport, float smoothness = 10f, ScreenShake? shake = null)
    {
        _viewport = viewport;
        _smoothness = Math.Max(0f, smoothness);
        _shake = shake ?? new ScreenShake();
    }

    public Vector2 Position => _position;

    /// <summary>
    /// Render zoom applied by the camera view matrix.
    /// 1 = no scaling; 0.5 = zoomed out (show more world); 2 = zoomed in.
    /// </summary>
    public float Zoom => _zoom;

    public void SetZoom(float zoom)
    {
        // Keep a sensible range; extreme zooms make clamp math unstable.
        if (float.IsNaN(zoom) || float.IsInfinity(zoom))
        {
            return;
        }

        _zoom = Math.Clamp(zoom, 0.05f, 10f);
    }

    public void SetViewport(Viewport viewport)
    {
        // Viewport is a struct; updating it lets the camera react to resolution changes.
        if (_viewport.Width == viewport.Width && _viewport.Height == viewport.Height && _viewport.X == viewport.X && _viewport.Y == viewport.Y)
        {
            return;
        }

        _viewport = viewport;
    }

    public Matrix GetViewMatrix()
    {
        var totalPosition = _position + _shake.Offset;
        return Matrix.CreateTranslation(new Vector3(-totalPosition, 0f))
            * Matrix.CreateScale(_zoom, _zoom, 1f);
    }

    public void SetTarget(Vector2 target)
    {
        var zoom = _zoom <= 0f ? 1f : _zoom;
        var viewW = _viewport.Width / zoom;
        var viewH = _viewport.Height / zoom;
        _target = new Vector2(target.X - viewW * _focusX, target.Y - viewH * _focusY);
    }

    /// <summary>
    /// Sets the screen-space focus point for the tracked target. (0.5, 0.5) centers; higher Y pushes the target lower.
    /// </summary>
    public void SetFocus(float focusX, float focusY)
    {
        _focusX = Math.Clamp(focusX, 0.0f, 1.0f);
        _focusY = Math.Clamp(focusY, 0.0f, 1.0f);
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

    /// <summary>
    /// Clamps camera position/target so the viewport stays within the provided world bounds.
    /// The camera position is the world coordinate shown at the top-left of the screen.
    /// </summary>
    public void ClampToWorldBounds(Rectangle worldBounds)
    {
        var zoom = _zoom <= 0f ? 1f : _zoom;
        var viewW = _viewport.Width / zoom;
        var viewH = _viewport.Height / zoom;

        var maxX = Math.Max(worldBounds.Left, worldBounds.Right - viewW);
        var maxY = Math.Max(worldBounds.Top, worldBounds.Bottom - viewH);

        _target = new Vector2(
            Math.Clamp(_target.X, worldBounds.Left, maxX),
            Math.Clamp(_target.Y, worldBounds.Top, maxY));

        _position = new Vector2(
            Math.Clamp(_position.X, worldBounds.Left, maxX),
            Math.Clamp(_position.Y, worldBounds.Top, maxY));
    }
}
