using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class PlacedObject : PlacedEntity
{
    public PlacedObject(string texturePath, Vector2 position, Rectangle collider, bool isTrigger, string interaction = "None", string weaponToUnlock = "")
        : base(texturePath, position, collider, isTrigger, interaction, weaponToUnlock)
    {
    }
}
