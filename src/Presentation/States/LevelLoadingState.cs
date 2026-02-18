using System;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Presentation.States;

public sealed class LevelLoadingState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private readonly LevelConfig? _level;

    private PixelFont? _font;
    private AnimatedGifTexture? _gif;
    private double _elapsed;

    // Small delay to guarantee the loading screen gets drawn at least once
    // before we transition into the heavy gameplay OnEnter work.
    private const double MinDisplaySeconds = 2.0;

    public LevelLoadingState(GameContext context, GameStateManager stateManager, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _level = level;
    }

    public void OnEnter()
    {
        _elapsed = 0;
        _font = new PixelFont(_context.GraphicsDevice);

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
            }
            catch
            {
                _gif?.Dispose();
                _gif = null;
            }
        }
    }

    public void OnExit()
    {
        _gif?.Dispose();
        _gif = null;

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
                levelName = _context.Localization.T("level.loading", "Loading");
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

        spriteBatch.End();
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
        catch
        {
            return null;
        }
    }
}
