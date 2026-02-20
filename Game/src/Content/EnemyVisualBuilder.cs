using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using BlipBlopClone.Core;
using BlipBlopClone.Domain.Factories;

namespace BlipBlopClone.Content;

public static class EnemyVisualBuilder
{
    // Keep enemy rendering consistent with the player pipeline (PlayerSpriteSheetBuilder).
    // Enemies are packed into a single sheet with fixed-size frames.
    private const int FrameWidth = 32;
    private const int FrameHeight = 64;

    private const string ClipIdle = "idle";
    private const string ClipWalk = "walk";
    private const string ClipAttack = "attack";
    private const string ClipHurt = "hurt";
    private const string ClipDeath = "death";

    public static bool TryBuild(GraphicsDevice graphicsDevice, int enemyId, out EnemyVisualDefinition? visual)
    {
        visual = null;

        if (graphicsDevice == null || enemyId <= 0)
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

            var sources = new List<(string clip, string path, float fps, bool loop)>();

            AddIfExists(sources, ClipIdle, Path.Combine(folder, "Idle.png"), fps: 8f, loop: true);
            AddIfExists(sources, ClipWalk, Path.Combine(folder, "Walk.png"), fps: 10f, loop: true);
            AddIfExists(sources, ClipAttack, Path.Combine(folder, "Attack.png"), fps: 12f, loop: false);
            AddIfExists(sources, ClipHurt, Path.Combine(folder, "Hurt.png"), fps: 12f, loop: false);
            AddIfExists(sources, ClipDeath, Path.Combine(folder, "Death.png"), fps: 10f, loop: false);

            // Ensure at least idle exists; otherwise pick any png.
            if (sources.Count == 0)
            {
                var any = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
                if (any.Length == 0)
                {
                    return false;
                }

                sources.Add((ClipIdle, any[0], 8f, true));
            }

            // Load all strips and slice them.
            var sliced = new List<SlicedClip>();
            foreach (var src in sources)
            {
                using var img = Image.Load<Rgba32>(src.path);
                var frames = SliceFramesFromStrip(img);
                if (frames.Count == 0)
                {
                    continue;
                }

                // Keep the image and frame data for packing.
                sliced.Add(new SlicedClip(src.clip, img.Clone(), frames, src.fps, src.loop));
            }

            if (sliced.Count == 0)
            {
                return false;
            }

            var maxFrames = 1;
            foreach (var s in sliced)
            {
                maxFrames = Math.Max(maxFrames, s.Frames.Count);
            }

            using var sheet = new Image<Rgba32>(FrameWidth * maxFrames, FrameHeight * sliced.Count);

            var clipDefs = new List<EnemyClipDefinition>();
            for (var row = 0; row < sliced.Count; row++)
            {
                var s = sliced[row];
                var clipFrames = new List<XnaRectangle>(s.Frames.Count);

                for (var i = 0; i < s.Frames.Count; i++)
                {
                    var srcRect = s.Frames[i];

                    using var frame = s.Image.Clone(ctx => ctx.Crop(new SixLabors.ImageSharp.Rectangle(srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height)));
                    using var resized = frame.Clone(ctx => ctx.Resize(new ResizeOptions
                    {
                        Size = new SixLabors.ImageSharp.Size(FrameWidth, FrameHeight),
                        Sampler = KnownResamplers.NearestNeighbor,
                        Mode = ResizeMode.Stretch
                    }));

                    var dx = i * FrameWidth;
                    var dy = row * FrameHeight;
                    sheet.Mutate(ctx => ctx.DrawImage(resized, new SixLabors.ImageSharp.Point(dx, dy), 1f));

                    clipFrames.Add(new XnaRectangle(dx, dy, FrameWidth, FrameHeight));
                }

                clipDefs.Add(new EnemyClipDefinition(s.ClipName, clipFrames, s.FramesPerSecond, s.IsLooping));
            }

            var texture = ToTexture2D(graphicsDevice, sheet);
            if (texture == null)
            {
                return false;
            }

            visual = new EnemyVisualDefinition(texture, clipDefs);
            return true;
        }
        catch
        {
            visual = null;
            return false;
        }
    }

    private static void AddIfExists(List<(string clip, string path, float fps, bool loop)> list, string clip, string path, float fps, bool loop)
    {
        if (File.Exists(path))
        {
            list.Add((clip, path, fps, loop));
        }
    }

    private static List<XnaRectangle> SliceFramesFromStrip(Image<Rgba32> strip)
    {
        var frames = new List<XnaRectangle>();
        var w = strip.Width;
        var h = strip.Height;

        if (w <= 0 || h <= 0)
        {
            return frames;
        }

        // Prefer interpreting common 2:1 (32x64-like) frames when possible.
        // Horizontal strip: WxH where frameW is either H (square) or H/2 (tall 2:1).
        if (w >= h)
        {
            // Tall 2:1 frames (e.g., 192x64 => frame 32x64).
            if ((h % 2) == 0)
            {
                var candidateW = h / 2;
                if (candidateW > 0 && (w % candidateW) == 0)
                {
                    var cols = w / candidateW;
                    for (var c = 0; c < cols; c++)
                    {
                        frames.Add(new XnaRectangle(c * candidateW, 0, candidateW, h));
                    }

                    return frames;
                }
            }

            // Square frames (e.g., 256x64 => 4 frames of 64x64).
            if ((w % h) == 0)
            {
                var cols = w / h;
                for (var c = 0; c < cols; c++)
                {
                    frames.Add(new XnaRectangle(c * h, 0, h, h));
                }

                return frames;
            }

            // Fallback: treat as a single frame.
            frames.Add(new XnaRectangle(0, 0, w, h));
            return frames;
        }

        // Vertical strip.
        // Tall 2:1 frames stacked vertically (e.g., 32x384 => 6 frames of 32x64).
        if ((w > 0) && (h % (w * 2)) == 0)
        {
            var frameH = w * 2;
            var rows = h / frameH;
            for (var r = 0; r < rows; r++)
            {
                frames.Add(new XnaRectangle(0, r * frameH, w, frameH));
            }

            return frames;
        }

        // Square frames stacked vertically.
        if ((h % w) == 0)
        {
            var rows = h / w;
            for (var r = 0; r < rows; r++)
            {
                frames.Add(new XnaRectangle(0, r * w, w, w));
            }

            return frames;
        }

        frames.Add(new XnaRectangle(0, 0, w, h));
        return frames;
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

    private sealed class SlicedClip
    {
        public SlicedClip(string clipName, Image<Rgba32> image, List<XnaRectangle> frames, float framesPerSecond, bool isLooping)
        {
            ClipName = clipName;
            Image = image;
            Frames = frames;
            FramesPerSecond = framesPerSecond;
            IsLooping = isLooping;
        }

        public string ClipName { get; }
        public Image<Rgba32> Image { get; }
        public List<XnaRectangle> Frames { get; }
        public float FramesPerSecond { get; }
        public bool IsLooping { get; }
    }
}
