using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Core.Animation;

public sealed class AnimationClip
{
    public AnimationClip(string name, IReadOnlyList<Rectangle> frames, float framesPerSecond, bool isLooping = true)
    {
        Name = name;
        Frames = frames;
        FrameTime = 1f / framesPerSecond;
        IsLooping = isLooping;
    }

    public string Name { get; }
    public IReadOnlyList<Rectangle> Frames { get; }
    public float FrameTime { get; }
    public bool IsLooping { get; }
}
