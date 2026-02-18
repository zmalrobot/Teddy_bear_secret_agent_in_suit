using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.Timing;

/// <summary>
/// Handles short "hit stop" windows to add impact to collisions without freezing the entire app.
/// </summary>
public sealed class HitPauseController
{
    private float _timer;

    public bool IsActive => _timer > 0f;

    public void Trigger(float durationSeconds)
    {
        if (durationSeconds > _timer)
        {
            _timer = durationSeconds;
        }
    }

    /// <summary>
    /// Advances the pause timer. Returns true when the simulation should remain paused this frame.
    /// </summary>
    public bool Consume(GameTime gameTime)
    {
        if (!IsActive)
        {
            return false;
        }

        _timer -= (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_timer <= 0f)
        {
            _timer = 0f;
            return false;
        }

        return true;
    }

    public void Reset()
    {
        _timer = 0f;
    }
}
