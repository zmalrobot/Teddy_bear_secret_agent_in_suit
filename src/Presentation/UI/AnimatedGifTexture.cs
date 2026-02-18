using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace BlipBlopClone.Presentation.UI;

public sealed class AnimatedGifTexture : IDisposable
{
    private readonly List<Texture2D> _frames = new();
    private readonly List<float> _durationsSeconds = new();
    private int _frameIndex;
    private float _timeIntoFrame;

    public int Width { get; private set; }
    public int Height { get; private set; }

    public Texture2D CurrentFrame => _frames[_frameIndex];

    public static AnimatedGifTexture LoadFromFile(GraphicsDevice graphicsDevice, string filePath)
    {
        var gif = new AnimatedGifTexture();
        gif.LoadInternal(graphicsDevice, filePath);
        return gif;
    }

    private void LoadInternal(GraphicsDevice graphicsDevice, string filePath)
    {
        using var image = Image.Load<Rgba32>(filePath);

        Width = image.Width;
        Height = image.Height;

        for (var i = 0; i < image.Frames.Count; i++)
        {
            using var frame = image.Frames.CloneFrame(i);

            var pixels = new Rgba32[frame.Width * frame.Height];
            frame.CopyPixelDataTo(pixels);

            var texture = new Texture2D(graphicsDevice, frame.Width, frame.Height, false, SurfaceFormat.Color);
            texture.SetData(pixels);
            _frames.Add(texture);

            // Keep animation timing simple and robust: use a small fixed frame duration.
            // (ImageSharp GIF delay metadata APIs vary across versions.)
            _durationsSeconds.Add(0.1f);
        }

        if (_frames.Count == 0)
        {
            throw new InvalidOperationException("GIF has no frames.");
        }

        _frameIndex = 0;
        _timeIntoFrame = 0;
    }

    public void Update(float elapsedSeconds)
    {
        if (_frames.Count <= 1)
        {
            return;
        }

        _timeIntoFrame += elapsedSeconds;
        var currentDuration = _durationsSeconds[_frameIndex];
        while (_timeIntoFrame >= currentDuration)
        {
            _timeIntoFrame -= currentDuration;
            _frameIndex = (_frameIndex + 1) % _frames.Count;
            currentDuration = _durationsSeconds[_frameIndex];
        }
    }

    public void Dispose()
    {
        foreach (var frame in _frames)
        {
            frame.Dispose();
        }

        _frames.Clear();
        _durationsSeconds.Clear();
    }
}
