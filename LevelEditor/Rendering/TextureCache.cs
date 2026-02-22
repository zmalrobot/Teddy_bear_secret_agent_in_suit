using Microsoft.Xna.Framework.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace KillTheBrainrot.LevelEditor.Rendering;

public sealed class TextureCache : IDisposable
{
    private readonly Dictionary<string, Texture2D> _cache = new(StringComparer.OrdinalIgnoreCase);
    private GraphicsDevice? _gd;

    public void Initialize(GraphicsDevice gd)
    {
        _gd = gd;
    }

    public Texture2D GetOrLoad(string absolutePath)
    {
        if (_gd is null)
            throw new InvalidOperationException("TextureCache not initialized.");

        if (_cache.TryGetValue(absolutePath, out var tex))
            return tex;

        using var image = Image.Load<Rgba32>(absolutePath);

        var pixels = new Rgba32[image.Width * image.Height];
        image.CopyPixelDataTo(pixels);

        // MonoGame SpriteBatch's default BlendState.AlphaBlend expects premultiplied alpha.
        // ImageSharp provides straight-alpha pixels; premultiply here to avoid white fringes.
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            if (p.A == 255)
            {
                continue;
            }

            if (p.A == 0)
            {
                pixels[i] = new Rgba32(0, 0, 0, 0);
                continue;
            }

            var a = p.A;
            pixels[i] = new Rgba32(
                (byte)((p.R * a) / 255),
                (byte)((p.G * a) / 255),
                (byte)((p.B * a) / 255),
                a);
        }

        var texture = new Texture2D(_gd, image.Width, image.Height);
        texture.SetData(pixels);

        _cache[absolutePath] = texture;
        return texture;
    }

    public void Dispose()
    {
        foreach (var t in _cache.Values)
            t.Dispose();
        _cache.Clear();
    }
}
