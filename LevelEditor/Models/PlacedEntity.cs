using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public abstract class PlacedEntity
{
    protected PlacedEntity(string texturePath, Vector2 position, Rectangle collider, bool isTrigger)
    {
        TexturePath = texturePath;
        Position = position;
        Collider = collider;
        IsTrigger = isTrigger;
    }

    public string TexturePath { get; set; }
    public Vector2 Position { get; set; }
    public Rectangle Collider { get; set; }
    public bool IsTrigger { get; set; }
}
