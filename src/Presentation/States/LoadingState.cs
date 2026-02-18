using System;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Presentation.States;

public sealed class LoadingState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private PixelFont? _font;
    private AnimatedGifTexture? _gif;
    private double _elapsed;

    private const double MinDisplaySeconds = 2.0;

    public LoadingState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _elapsed = 0;
        _font = new PixelFont(_context.GraphicsDevice);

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
            _stateManager.Change(new IntroMenuState(_context, _stateManager));
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        var viewport = _context.GraphicsDevice.Viewport;

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        var title = _context.Localization.T("game.title", "Kill the brainrot");
        if (_font != null)
        {
            var scale = 4;
            var size = _font.MeasureString(title, scale);
            var pos = new Vector2((viewport.Width - size.X) / 2f, (viewport.Height - size.Y) / 2f);
            _font.DrawString(spriteBatch, title, pos, Color.White, scale);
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
