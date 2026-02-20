using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KillTheBrainrot.LevelEditor.Rendering;

public sealed class PrimitiveRenderer
{
    private readonly Texture2D _pixel;

    public PrimitiveRenderer(GraphicsDevice gd)
    {
        _pixel = new Texture2D(gd, 1, 1);
        _pixel.SetData([Color.White]);
    }

    public void FillRect(SpriteBatch sb, Rectangle rect, Color color)
    {
        sb.Draw(_pixel, rect, color);
    }

    public void DrawRect(SpriteBatch sb, Rectangle rect, Color color, int thickness = 1)
    {
        // Top
        sb.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        // Left
        sb.Draw(_pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        // Right
        sb.Draw(_pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
        // Bottom
        sb.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
    }

    public void DrawLine(SpriteBatch sb, Vector2 a, Vector2 b, Color color, float thickness = 1f)
    {
        var delta = b - a;
        var length = delta.Length();
        if (length <= 0.001f)
            return;

        var angle = (float)Math.Atan2(delta.Y, delta.X);
        sb.Draw(_pixel, a, null, color, angle, Vector2.Zero, new Vector2(length, thickness), SpriteEffects.None, 0f);
    }

    public void Dispose() => _pixel.Dispose();
}
