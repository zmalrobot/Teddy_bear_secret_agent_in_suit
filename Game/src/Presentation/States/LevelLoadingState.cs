using System;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Services.Diagnostics;
using Common.Graphics;

namespace BlipBlopClone.Presentation.States;

public sealed class LevelLoadingState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private readonly LevelConfig? _level;

    private PixelFont? _font;
    private AnimatedGifTexture? _gif;
    private Texture2D? _fadeTexture;
    private double _elapsed;

    // Small delay to guarantee the loading screen gets drawn at least once
    // before we transition into the heavy gameplay OnEnter work.
    private const double MinDisplaySeconds = 2.0;
    private const double FadeSeconds = 0.35;

    public LevelLoadingState(GameContext context, GameStateManager stateManager, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _level = level;
    }

    public void OnEnter()
    {
        StructuredLog.Info("State", nameof(LevelLoadingState), nameof(OnEnter), "Enter LevelLoadingState", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName
        });

        _elapsed = 0;
        _font = new PixelFont(_context.GraphicsDevice);

        _fadeTexture?.Dispose();
        _fadeTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _fadeTexture.SetData(new[] { Color.White });

        // Ensure main menu music / previous level music is not playing while loading.
        _context.SoundManager.StopSong();

        _gif?.Dispose();
        _gif = null;

        var gifPath = TryFindGifPath();
        if (gifPath != null)
        {
            try
            {
                _gif = AnimatedGifTexture.LoadFromFile(_context.GraphicsDevice, gifPath);
                StructuredLog.Info("Content", nameof(LevelLoadingState), nameof(OnEnter), "Loading GIF loaded", new { gifPath });
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(LevelLoadingState), nameof(OnEnter), "Failed to load loading GIF", ex, new { gifPath });
                _gif?.Dispose();
                _gif = null;
            }
        }
    }

    public void OnExit()
    {
        StructuredLog.Info("State", nameof(LevelLoadingState), nameof(OnExit), "Exit LevelLoadingState", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName
        });

        _gif?.Dispose();
        _gif = null;

        _fadeTexture?.Dispose();
        _fadeTexture = null;

        _font?.Dispose();
        _font = null;
    }

    public void Update(GameTime gameTime)
    {
        var dt = gameTime.ElapsedGameTime.TotalSeconds;
        _elapsed += dt;
        _gif?.Update((float)dt);

        if (_elapsed >= MinDisplaySeconds)
        {
            StructuredLog.Info("State", nameof(LevelLoadingState), nameof(Update), "Transition to PlayingState", new
            {
                levelOrder = _level?.LevelOrder,
                levelName = _level?.LevelName,
                elapsedSeconds = _elapsed
            });
            _stateManager.Change(new PlayingState(_context, _stateManager, _level));
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        var viewport = _context.GraphicsDevice.Viewport;

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        if (_font != null)
        {
            var levelName = _level?.LevelName;
            if (string.IsNullOrWhiteSpace(levelName))
            {
                levelName = _context.Localization.T("level.loading");
            }

            var scale = 4;
            var size = _font.MeasureString(levelName, scale);
            var pos = new Vector2((viewport.Width - size.X) / 2f, (viewport.Height - size.Y) / 2f);
            _font.DrawString(spriteBatch, levelName, pos, Color.White, scale);
        }

        if (_gif != null)
        {
            const int pad = 16;
            const float scale = 2f;
            var w = _gif.Width * scale;
            var h = _gif.Height * scale;
            var pos = new Vector2(viewport.Width - w - pad, viewport.Height - h - pad);
            spriteBatch.Draw(_gif.CurrentFrame, pos, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        DrawFade(spriteBatch, viewport);

        spriteBatch.End();
    }

    private void DrawFade(SpriteBatch spriteBatch, Viewport viewport)
    {
        if (_fadeTexture == null)
        {
            return;
        }

        var alpha = GetFadeAlpha(_elapsed, MinDisplaySeconds, FadeSeconds);
        if (alpha <= 0f)
        {
            return;
        }

        spriteBatch.Draw(
            _fadeTexture,
            destinationRectangle: new Rectangle(0, 0, viewport.Width, viewport.Height),
            color: Color.Black * alpha);
    }

    private static float GetFadeAlpha(double elapsedSeconds, double totalSeconds, double fadeSeconds)
    {
        if (fadeSeconds <= 0 || totalSeconds <= 0)
        {
            return 0f;
        }

        var t = elapsedSeconds;

        if (t <= fadeSeconds)
        {
            return (float)(1.0 - (t / fadeSeconds));
        }

        var outStart = totalSeconds - fadeSeconds;
        if (t >= outStart)
        {
            return (float)Math.Clamp((t - outStart) / fadeSeconds, 0.0, 1.0);
        }

        return 0f;
    }

    private static string? TryFindGifPath()
    {
        try
        {
            var dir = FileContentLocator.TryResolveContentPath("Loading");
            if (dir == null || !Directory.Exists(dir))
            {
                return null;
            }

            var files = Directory.GetFiles(dir, "*.gif", SearchOption.TopDirectoryOnly);
            return files.Length > 0 ? files[0] : null;
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Content", nameof(LevelLoadingState), nameof(TryFindGifPath), "Failed to find loading GIF", ex);
            return null;
        }
    }
}
