using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Core.Animation;

/// <summary>
/// Lightweight stateful animator. Entities drive it by setting the active clip key.
/// </summary>
public sealed class SpriteAnimator
{
    private readonly Dictionary<string, AnimationClip> _clips = new();
    private AnimationClip? _currentClip;
    private float _timer;
    private int _frameIndex;

    public Rectangle CurrentFrame { get; private set; }
    public string CurrentClipName => _currentClip?.Name ?? string.Empty;
    public bool IsFinished { get; private set; }

    public void AddClip(AnimationClip clip)
    {
        _clips[clip.Name] = clip;

        if (_currentClip == null)
        {
            _currentClip = clip;
            _frameIndex = 0;
            _timer = 0f;
            IsFinished = false;
            CurrentFrame = clip.Frames.Count > 0 ? clip.Frames[0] : Rectangle.Empty;
            return;
        }

        // If we are overwriting the currently-playing clip (same name), keep the animator consistent.
        if (string.Equals(_currentClip.Name, clip.Name, System.StringComparison.OrdinalIgnoreCase))
        {
            _currentClip = clip;
            _frameIndex = Math.Clamp(_frameIndex, 0, Math.Max(0, clip.Frames.Count - 1));
            _timer = 0f;
            IsFinished = false;
            CurrentFrame = clip.Frames.Count > 0 ? clip.Frames[_frameIndex] : Rectangle.Empty;
        }
    }

    public void Play(string clipName)
    {
        if (_currentClip != null && _currentClip.Name == clipName)
        {
            return;
        }

        if (_clips.TryGetValue(clipName, out var clip))
        {
            _currentClip = clip;
            _frameIndex = 0;
            _timer = 0f;
            IsFinished = false;
            CurrentFrame = clip.Frames[0];
        }
    }

    public void Restart()
    {
        if (_currentClip == null || _currentClip.Frames.Count == 0)
        {
            return;
        }

        _frameIndex = 0;
        _timer = 0f;
        IsFinished = false;
        CurrentFrame = _currentClip.Frames[0];
    }

    public void Update(GameTime gameTime)
    {
        if (_currentClip == null || _currentClip.Frames.Count == 0)
        {
            return;
        }

        if (IsFinished)
        {
            return;
        }

        _timer += (float)gameTime.ElapsedGameTime.TotalSeconds;

        // Catch up if dt is larger than frame time (or clip FPS is high).
        while (_timer >= _currentClip.FrameTime)
        {
            _timer -= _currentClip.FrameTime;
            _frameIndex++;

            if (_frameIndex >= _currentClip.Frames.Count)
            {
                if (_currentClip.IsLooping)
                {
                    _frameIndex = 0;
                }
                else
                {
                    _frameIndex = _currentClip.Frames.Count - 1;
                    IsFinished = true;
                    break;
                }
            }
        }

        CurrentFrame = _currentClip.Frames[_frameIndex];
    }
}
