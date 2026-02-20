using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Rendering;

public sealed class Camera2D
{
    public Vector2 Position { get; set; }

    public Matrix GetTransform(Rectangle canvasViewport)
    {
        // World -> canvas local.
        return Matrix.CreateTranslation(new Vector3(-Position.X, -Position.Y, 0f));
    }

    public Vector2 ScreenToWorld(Vector2 screenPos, Rectangle canvasViewport)
    {
        var local = screenPos - new Vector2(canvasViewport.X, canvasViewport.Y);
        return local + Position;
    }

    public Vector2 WorldToScreen(Vector2 worldPos, Rectangle canvasViewport)
    {
        var local = worldPos - Position;
        return local + new Vector2(canvasViewport.X, canvasViewport.Y);
    }
}
