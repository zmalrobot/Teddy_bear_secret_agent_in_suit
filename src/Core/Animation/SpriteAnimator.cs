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
        _currentClip ??= clip;
        CurrentFrame = clip.Frames.Count > 0 ? clip.Frames[0] : Rectangle.Empty;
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

        if (_timer < _currentClip.FrameTime)
        {
            return;
        }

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
            }
        }

        CurrentFrame = _currentClip.Frames[_frameIndex];
    }
}
