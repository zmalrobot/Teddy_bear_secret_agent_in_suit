using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class PlacedObject : PlacedEntity
{
    public PlacedObject(string texturePath, Vector2 position, Rectangle collider, bool isTrigger)
        : base(texturePath, position, collider, isTrigger)
    {
    }
}
