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
