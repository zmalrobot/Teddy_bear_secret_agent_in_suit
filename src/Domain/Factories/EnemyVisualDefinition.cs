using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Domain.Factories;

public sealed class EnemyVisualDefinition
{
    public EnemyVisualDefinition(Texture2D texture, IReadOnlyList<EnemyClipDefinition> clips)
    {
        Texture = texture;
        Clips = clips;
    }

    public Texture2D Texture { get; }
    public IReadOnlyList<EnemyClipDefinition> Clips { get; }
}

public sealed class EnemyClipDefinition
{
    public EnemyClipDefinition(string name, IReadOnlyList<Rectangle> frames, float framesPerSecond, bool isLooping)
    {
        Name = name;
        Frames = frames;
        FramesPerSecond = framesPerSecond;
        IsLooping = isLooping;
    }

    public string Name { get; }
    public IReadOnlyList<Rectangle> Frames { get; }
    public float FramesPerSecond { get; }
    public bool IsLooping { get; }
}
