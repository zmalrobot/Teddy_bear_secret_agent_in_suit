using System;
using System.IO;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Content;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Presentation.States;

public sealed class LoadingState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private PixelFont? _font;
    private ParallaxBackground? _background;
    private AnimatedGifTexture? _gif;
    private Texture2D? _fadeTexture;
    private double _elapsed;
    private string _versionText = string.Empty;

    private const double MinDisplaySeconds = 2.0;
    private const double FadeSeconds = 0.35;

    public LoadingState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        StructuredLog.Info("State", nameof(LoadingState), nameof(OnEnter), "Enter LoadingState");
        _elapsed = 0;
        _font = new PixelFont(_context.GraphicsDevice);
        _versionText = "v" + GameVersion.GetDisplayVersion();

        _background?.Dispose();
        _background = null;

        // Initial loading screen background.
        if (RandomBackgroundAssembler.TryBuildFromBackgroundPath(_context.GraphicsDevice, "Backgrounds/Main/Intro", out var bg))
        {
            _background = bg;
        }
        else
        {
            _background = new ParallaxBackground();
            var gradient = ProceduralSpriteBuilder.CreateGradientBackground(_context.GraphicsDevice);
            var clouds = ProceduralSpriteBuilder.CreateParallaxClouds(_context.GraphicsDevice);
            var city = ProceduralSpriteBuilder.CreateCityLayer(_context.GraphicsDevice);
            var pipes = ProceduralSpriteBuilder.CreateForegroundPipes(_context.GraphicsDevice);
            _background.AddLayer(gradient, scrollFactor: 0.02f, baseOffset: Vector2.Zero, tint: Color.White);
            _background.AddLayer(clouds, scrollFactor: 0.08f, baseOffset: new Vector2(0f, -10f), tint: Color.White);
            _background.AddLayer(city, scrollFactor: 0.18f, baseOffset: new Vector2(0f, 0f), tint: Color.White, alignToBottom: true);
            _background.AddLayer(pipes, scrollFactor: 0.30f, baseOffset: new Vector2(0f, 0f), tint: Color.White, alignToBottom: true);
        }

        _fadeTexture?.Dispose();
        _fadeTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _fadeTexture.SetData(new[] { Color.White });

        _gif?.Dispose();
        _gif = null;

        var gifPath = TryFindGifPath();
        if (gifPath != null)
        {
            try
            {
                _gif = AnimatedGifTexture.LoadFromFile(_context.GraphicsDevice, gifPath);
                StructuredLog.Info("Content", nameof(LoadingState), nameof(OnEnter), "Loading GIF loaded", new { gifPath });
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(LoadingState), nameof(OnEnter), "Failed to load loading GIF", ex, new { gifPath });
                _gif?.Dispose();
                _gif = null;
            }
        }
        else
        {
            StructuredLog.Debug("Content", nameof(LoadingState), nameof(OnEnter), "No loading GIF found");
        }
    }

    public void OnExit()
    {
        StructuredLog.Info("State", nameof(LoadingState), nameof(OnExit), "Exit LoadingState");
        _background?.Dispose();
        _background = null;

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
            StructuredLog.Info("State", nameof(LoadingState), nameof(Update), "Transition to IntroMenuState", new { elapsedSeconds = _elapsed });
            _stateManager.Change(new IntroMenuState(_context, _stateManager));
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        var viewport = _context.GraphicsDevice.Viewport;

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        if (_background != null)
        {
            _background.Draw(spriteBatch, _context.Camera.Position);
        }

        var title = _context.Localization.T("game.title");
        if (_font != null)
        {
            var scale = 4;
            var size = _font.MeasureString(title, scale);
            var pos = new Vector2((viewport.Width - size.X) / 2f, (viewport.Height - size.Y) / 2f);
            _font.DrawString(spriteBatch, title, pos, Color.White, scale);

            const int versionScale = 2;
            const int pad = 16;
            var vSize = _font.MeasureString(_versionText, versionScale);
            var vPos = new Vector2(pad, viewport.Height - vSize.Y - pad);
            _font.DrawString(spriteBatch, _versionText, vPos, Color.LightGray, versionScale);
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

        // Fade-in (black -> transparent)
        if (t <= fadeSeconds)
        {
            return (float)(1.0 - (t / fadeSeconds));
        }

        // Fade-out (transparent -> black)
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
            StructuredLog.Error("Content", nameof(LoadingState), nameof(TryFindGifPath), "Failed to find loading GIF", ex);
            return null;
        }
    }
}
