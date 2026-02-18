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
            var baseOffset = layer.BaseOffset;
            if (layer.AlignToBottom)
            {
                baseOffset = new Vector2(baseOffset.X, viewport.Height - layer.Texture.Height + baseOffset.Y);
            }

            var offset = baseOffset - cameraTopLeft * layer.ScrollFactor;
            DrawTiled(spriteBatch, layer.Texture, offset, layer.Tint);
        }
    }

    private static void DrawTiled(SpriteBatch spriteBatch, Texture2D texture, Vector2 offset, Color tint)
    {
        var viewport = spriteBatch.GraphicsDevice.Viewport;

        var texW = texture.Width;
        var texH = texture.Height;
        if (texW <= 0 || texH <= 0)
        {
            return;
        }

        var startX = (int)MathF.Floor((0 - offset.X) / texW) - 1;
        var endX = (int)MathF.Floor((viewport.Width - offset.X) / texW) + 1;
        var startY = (int)MathF.Floor((0 - offset.Y) / texH) - 1;
        var endY = (int)MathF.Floor((viewport.Height - offset.Y) / texH) + 1;

        for (var y = startY; y <= endY; y++)
        {
            for (var x = startX; x <= endX; x++)
            {
                var pos = new Vector2(x * texW, y * texH) + offset;
                spriteBatch.Draw(texture, pos, null, tint);
            }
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
