using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Models;

public abstract class PlacedEntity
{
    protected PlacedEntity(
        string texturePath,
        Vector2 position,
        Rectangle collider,
        bool isTrigger,
        string interaction = "None",
        string weaponToUnlock = "")
    {
        TexturePath = texturePath;
        Position = position;
        Collider = collider;
        IsTrigger = isTrigger;
        Interaction = string.IsNullOrWhiteSpace(interaction) ? "None" : interaction;
        WeaponToUnlock = weaponToUnlock ?? string.Empty;
    }

    public string TexturePath { get; set; }
    public Vector2 Position { get; set; }
    public Rectangle Collider { get; set; }
    public bool IsTrigger { get; set; }

    // New interaction metadata (authored in editor, consumed by the game).
    // Stored as strings for a stable JSON schema and simple backward compatibility.
    public string Interaction { get; set; } = "None";
    public string WeaponToUnlock { get; set; } = string.Empty;
}
