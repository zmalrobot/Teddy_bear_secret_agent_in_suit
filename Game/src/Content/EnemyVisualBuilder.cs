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
                var frameSize = DetectFrameSize(img);
                if (frameSize <= 0)
                {
                    continue;
                }

                var frames = SliceFrames(img.Width, img.Height, frameSize);
                if (frames.Count == 0)
                {
                    continue;
                }

                // Keep the image and frame data for packing.
                sliced.Add(new SlicedClip(src.clip, img.Clone(), frameSize, frames, src.fps, src.loop));
            }

            if (sliced.Count == 0)
            {
                return false;
            }

            // Choose one frame size for the packed sheet. Prefer idle, else first.
            var packedFrameSize = PickPackedFrameSize(sliced);
            var maxFrames = 1;
            foreach (var s in sliced)
            {
                maxFrames = Math.Max(maxFrames, s.Frames.Count);
            }

            using var sheet = new Image<Rgba32>(packedFrameSize * maxFrames, packedFrameSize * sliced.Count);

            var clipDefs = new List<EnemyClipDefinition>();
            for (var row = 0; row < sliced.Count; row++)
            {
                var s = sliced[row];
                var clipFrames = new List<XnaRectangle>(s.Frames.Count);

                for (var i = 0; i < s.Frames.Count; i++)
                {
                    var srcRect = s.Frames[i];

                    using var frame = s.Image.Clone(ctx => ctx.Crop(new SixLabors.ImageSharp.Rectangle(srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height)));
                    Image<Rgba32> toBlit;

                    if (srcRect.Width != packedFrameSize || srcRect.Height != packedFrameSize)
                    {
                        toBlit = frame.Clone(ctx => ctx.Resize(new ResizeOptions
                        {
                            Size = new SixLabors.ImageSharp.Size(packedFrameSize, packedFrameSize),
                            Sampler = KnownResamplers.NearestNeighbor,
                            Mode = ResizeMode.Stretch
                        }));
                    }
                    else
                    {
                        toBlit = frame;
                    }

                    var dx = i * packedFrameSize;
                    var dy = row * packedFrameSize;
                    sheet.Mutate(ctx => ctx.DrawImage(toBlit, new SixLabors.ImageSharp.Point(dx, dy), 1f));

                    clipFrames.Add(new XnaRectangle(dx, dy, packedFrameSize, packedFrameSize));

                    if (!ReferenceEquals(toBlit, frame))
                    {
                        toBlit.Dispose();
                    }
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

    private static int PickPackedFrameSize(List<SlicedClip> clips)
    {
        var idle = clips.Find(c => string.Equals(c.ClipName, ClipIdle, StringComparison.OrdinalIgnoreCase));
        if (idle != null)
        {
            return idle.FrameSize;
        }

        return clips[0].FrameSize;
    }

    private static int DetectFrameSize(Image<Rgba32> strip)
    {
        var w = strip.Width;
        var h = strip.Height;

        if (w <= 0 || h <= 0)
        {
            return 0;
        }

        // Common: horizontal strip of square frames.
        if (w >= h && (w % h) == 0)
        {
            return h;
        }

        // Vertical strip of square frames.
        if (h >= w && (h % w) == 0)
        {
            return w;
        }

        return Math.Max(1, Math.Min(w, h));
    }

    private static List<XnaRectangle> SliceFrames(int width, int height, int frameSize)
    {
        var frames = new List<XnaRectangle>();
        if (frameSize <= 0)
        {
            return frames;
        }

        var cols = Math.Max(1, width / frameSize);
        var rows = Math.Max(1, height / frameSize);

        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < cols; c++)
            {
                var x = c * frameSize;
                var y = r * frameSize;
                if (x + frameSize <= width && y + frameSize <= height)
                {
                    frames.Add(new XnaRectangle(x, y, frameSize, frameSize));
                }
            }
        }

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
        public SlicedClip(string clipName, Image<Rgba32> image, int frameSize, List<XnaRectangle> frames, float framesPerSecond, bool isLooping)
        {
            ClipName = clipName;
            Image = image;
            FrameSize = frameSize;
            Frames = frames;
            FramesPerSecond = framesPerSecond;
            IsLooping = isLooping;
        }

        public string ClipName { get; }
        public Image<Rgba32> Image { get; }
        public int FrameSize { get; }
        public List<XnaRectangle> Frames { get; }
        public float FramesPerSecond { get; }
        public bool IsLooping { get; }
    }
}
