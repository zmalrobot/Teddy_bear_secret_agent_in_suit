using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Presentation.UI;

/// <summary>
/// Minimal built-in 5x7 pixel font renderer so UI text works without the MonoGame content pipeline.
/// </summary>
public sealed class PixelFont : IDisposable
{
    private readonly Texture2D _pixel;

    public PixelFont(GraphicsDevice graphicsDevice)
    {
        _pixel = new Texture2D(graphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    public int GlyphWidth => 5;
    public int GlyphHeight => 7;
    public int Spacing => 1;

    public Vector2 MeasureString(string text, int scale)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Vector2.Zero;
        }

        var lines = text.Replace("\r", "").Split('\n');
        var maxCols = 0;
        foreach (var line in lines)
        {
            maxCols = Math.Max(maxCols, line.Length);
        }

        var width = maxCols * (GlyphWidth + Spacing) - Spacing;
        var height = lines.Length * (GlyphHeight + Spacing) - Spacing;
        return new Vector2(width * scale, height * scale);
    }

    public void DrawString(SpriteBatch spriteBatch, string text, Vector2 position, Color color, int scale)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var x = (int)position.X;
        var y = (int)position.Y;

        foreach (var ch in text)
        {
            if (ch == '\n')
            {
                x = (int)position.X;
                y += (GlyphHeight + Spacing) * scale;
                continue;
            }

            if (ch == '\r')
            {
                continue;
            }

            DrawGlyph(spriteBatch, char.ToUpperInvariant(ch), new Vector2(x, y), color, scale);
            x += (GlyphWidth + Spacing) * scale;
        }
    }

    private void DrawGlyph(SpriteBatch spriteBatch, char c, Vector2 pos, Color color, int scale)
    {
        if (!Glyphs.TryGetValue(c, out var rows))
        {
            rows = Glyphs['?'];
        }

        for (var row = 0; row < GlyphHeight; row++)
        {
            var bits = rows[row];
            for (var col = 0; col < GlyphWidth; col++)
            {
                var on = ((bits >> (GlyphWidth - 1 - col)) & 1) != 0;
                if (!on)
                {
                    continue;
                }

                spriteBatch.Draw(
                    _pixel,
                    destinationRectangle: new Rectangle((int)pos.X + col * scale, (int)pos.Y + row * scale, scale, scale),
                    color: color);
            }
        }
    }

    public void Dispose() => _pixel.Dispose();

    private static readonly Dictionary<char, byte[]> Glyphs = new()
    {
        // 5x7 glyphs. Each byte is 5 bits (MSB -> left).
        [' '] = new byte[] { 0, 0, 0, 0, 0, 0, 0 },
        ['?'] = new byte[] { 0b01110, 0b10001, 0b00010, 0b00100, 0b00100, 0b00000, 0b00100 },
        ['!'] = new byte[] { 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00000, 0b00100 },
        ['.'] = new byte[] { 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00110, 0b00110 },
        [':'] = new byte[] { 0b00000, 0b00110, 0b00110, 0b00000, 0b00110, 0b00110, 0b00000 },
        ['-'] = new byte[] { 0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000 },
        ['+'] = new byte[] { 0b00000, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00000 },
        ['#'] = new byte[] { 0b01010, 0b01010, 0b11111, 0b01010, 0b11111, 0b01010, 0b01010 },
        ['['] = new byte[] { 0b01110, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01110 },
        [']'] = new byte[] { 0b01110, 0b00010, 0b00010, 0b00010, 0b00010, 0b00010, 0b01110 },
        ['%'] = new byte[] { 0b11001, 0b11010, 0b00100, 0b01000, 0b10110, 0b00110, 0b00000 },
        ['/'] = new byte[] { 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b00000, 0b00000 },

        ['0'] = new byte[] { 0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110 },
        ['1'] = new byte[] { 0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110 },
        ['2'] = new byte[] { 0b01110, 0b10001, 0b00001, 0b00010, 0b00100, 0b01000, 0b11111 },
        ['3'] = new byte[] { 0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110 },
        ['4'] = new byte[] { 0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010 },
        ['5'] = new byte[] { 0b11111, 0b10000, 0b10000, 0b11110, 0b00001, 0b00001, 0b11110 },
        ['6'] = new byte[] { 0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110 },
        ['7'] = new byte[] { 0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000 },
        ['8'] = new byte[] { 0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110 },
        ['9'] = new byte[] { 0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110 },

        ['A'] = new byte[] { 0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001 },
        ['B'] = new byte[] { 0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110 },
        ['C'] = new byte[] { 0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110 },
        ['D'] = new byte[] { 0b11110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11110 },
        ['E'] = new byte[] { 0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111 },
        ['F'] = new byte[] { 0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000 },
        ['G'] = new byte[] { 0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110 },
        ['H'] = new byte[] { 0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001 },
        ['I'] = new byte[] { 0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110 },
        ['J'] = new byte[] { 0b00111, 0b00010, 0b00010, 0b00010, 0b00010, 0b10010, 0b01100 },
        ['K'] = new byte[] { 0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001 },
        ['L'] = new byte[] { 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111 },
        ['M'] = new byte[] { 0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001 },
        ['N'] = new byte[] { 0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001 },
        ['O'] = new byte[] { 0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110 },
        ['P'] = new byte[] { 0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000 },
        ['Q'] = new byte[] { 0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101 },
        ['R'] = new byte[] { 0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001 },
        ['S'] = new byte[] { 0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110 },
        ['T'] = new byte[] { 0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100 },
        ['U'] = new byte[] { 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110 },
        ['V'] = new byte[] { 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100 },
        ['W'] = new byte[] { 0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001 },
        ['X'] = new byte[] { 0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001 },
        ['Y'] = new byte[] { 0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100 },
        ['Z'] = new byte[] { 0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111 },
    };
}
