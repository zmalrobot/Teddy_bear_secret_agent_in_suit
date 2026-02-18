using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Presentation.UI;

public sealed class ParallaxBackground : IDisposable
{
    public sealed record Layer(Texture2D Texture, float ScrollFactor, Vector2 BaseOffset, Color Tint, bool AlignToBottom);

    private readonly List<Layer> _layers = new();

    public void AddLayer(Texture2D texture, float scrollFactor, Vector2 baseOffset, Color tint, bool alignToBottom = false)
    {
        _layers.Add(new Layer(texture, scrollFactor, baseOffset, tint, alignToBottom));
    }

    public void Draw(SpriteBatch spriteBatch, Vector2 cameraTopLeft)
    {
        var viewport = spriteBatch.GraphicsDevice.Viewport;
        foreach (var layer in _layers)
        {
            var scale = layer.Texture.Height > 0 && layer.Texture.Height < viewport.Height
                ? viewport.Height / (float)layer.Texture.Height
                : 1f;

            var baseOffset = layer.BaseOffset;
            if (layer.AlignToBottom)
            {
                baseOffset = new Vector2(baseOffset.X, viewport.Height - layer.Texture.Height * scale + baseOffset.Y);
            }

            var offset = baseOffset - cameraTopLeft * layer.ScrollFactor;
            DrawTiled(spriteBatch, layer.Texture, offset, layer.Tint, scale);
        }
    }

    private static void DrawTiled(SpriteBatch spriteBatch, Texture2D texture, Vector2 offset, Color tint, float scale)
    {
        var viewport = spriteBatch.GraphicsDevice.Viewport;

        var texW = texture.Width;
        var texH = texture.Height;
        if (texW <= 0 || texH <= 0)
        {
            return;
        }

        // Tile horizontally, but do not tile vertically.
        // Many layers (especially procedural 512x256 textures) look wrong when repeated in Y ("stacked" 3x).
        var scaledW = texW * scale;
        var scaledH = texH * scale;
        if (scaledW <= 0f || scaledH <= 0f)
        {
            return;
        }

        var startX = (int)MathF.Floor((0 - offset.X) / scaledW) - 1;
        var endX = (int)MathF.Floor((viewport.Width - offset.X) / scaledW) + 1;

        for (var x = startX; x <= endX; x++)
        {
            var pos = new Vector2(x * scaledW + offset.X, offset.Y);
            spriteBatch.Draw(
                texture,
                destinationRectangle: new Rectangle((int)MathF.Round(pos.X), (int)MathF.Round(pos.Y), (int)MathF.Ceiling(scaledW), (int)MathF.Ceiling(scaledH)),
                sourceRectangle: null,
                color: tint);
        }
    }

    public void Dispose()
    {
        foreach (var layer in _layers)
        {
            layer.Texture.Dispose();
        }

        _layers.Clear();
    }
}
