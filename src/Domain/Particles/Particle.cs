using Microsoft.Xna.Framework;

namespace BlipBlopClone.Domain.Particles;

public sealed class Particle
{
    public Vector2 Position;
    public Vector2 Velocity;
    public Color Color;
    public float Lifetime;
    public float Age;
    public float Size;
}
