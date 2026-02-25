using FontStashSharp;
using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Editor.Ui;

public sealed class UiContext
{
    public required InputState Input { get; init; }
    public required DynamicSpriteFont Font { get; init; }
    public required Rendering.PrimitiveRenderer Primitives { get; init; }

    public float Scale { get; init; } = 1f;

    public object? FocusedControl { get; set; }

    public int S(int pixels) => (int)MathF.Round(pixels * Scale);
    public float Sf(float pixels) => pixels * Scale;

    public bool ConsumeClick(Rectangle rect)
    {
        if (Input.LeftPressed && rect.Contains(Input.MousePosition))
        {
            FocusedControl = null;
            return true;
        }

        return false;
    }

    public Vector2 Measure(string text) => Font.MeasureString(text);
}
