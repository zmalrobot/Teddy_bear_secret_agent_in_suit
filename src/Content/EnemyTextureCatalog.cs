using System;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using BlipBlopClone.Core;

namespace BlipBlopClone.Content;

public static class EnemyTextureCatalog
{
    private const int BaseSize = 32;
    private const int Scale = 5;
    private const int TargetSize = BaseSize * Scale;

    public static bool TryLoadEnemyIdleTexture(GraphicsDevice graphicsDevice, int enemyId, out Texture2D? texture)
    {
        texture = null;

        if (graphicsDevice == null)
        {
            return false;
        }

        if (enemyId <= 0)
        {
            return false;
        }

        try
        {
            var folder = FileContentLocator.TryResolveContentPath($"Enemies/{enemyId}");
            if (folder == null || !Directory.Exists(folder))
            {
                return false;
            }

            var idlePath = Path.Combine(folder, "Idle.png");
            if (!File.Exists(idlePath))
            {
                // Fallback: any PNG in the folder.
                var any = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
                if (any.Length == 0)
                {
                    return false;
                }

                idlePath = any[0];
            }

            using var image = Image.Load<Rgba32>(idlePath);

            // Resize to keep collisions/scale consistent with existing gameplay.
            using var resized = image.Clone(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new Size(TargetSize, TargetSize),
                Sampler = KnownResamplers.NearestNeighbor,
                Mode = ResizeMode.Stretch
            }));

            texture = ToTexture2D(graphicsDevice, resized);
            return texture != null;
        }
        catch
        {
            texture?.Dispose();
            texture = null;
            return false;
        }
    }

    private static Texture2D? ToTexture2D(GraphicsDevice graphicsDevice, Image<Rgba32> image)
    {
        var w = image.Width;
        var h = image.Height;

        var pixels = new Rgba32[w * h];
        image.CopyPixelDataTo(pixels);

        var data = new Microsoft.Xna.Framework.Color[pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            data[i] = new Microsoft.Xna.Framework.Color(p.R, p.G, p.B, p.A);
        }

        var tex = new Texture2D(graphicsDevice, w, h);
        tex.SetData(data);
        return tex;
    }
}
