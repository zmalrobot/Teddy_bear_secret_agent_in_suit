using System;
using System.IO;
using System.Threading.Tasks;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Content;
using BlipBlopClone.Services.Diagnostics;
using Common.Graphics;
using BlipBlopClone.Core.Levels;

namespace BlipBlopClone.Presentation.States;

public sealed class LoadingState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private PixelFont? _font;
    private ParallaxBackground? _background;
    private AnimatedGifTexture? _gif;
    private Texture2D? _gameIcon;
    private Texture2D? _fadeTexture;
    private double _elapsed;
    private string _versionText = string.Empty;

    private Task<System.Collections.Generic.List<PendingSoundEffect>>? _sfxPreloadTask;
    private bool _sfxApplied;

    private Task<LevelConfig[]>? _levelsPreloadTask;
    private bool _levelsApplied;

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
        _sfxApplied = false;
        _levelsApplied = false;
        _font = new PixelFont(_context.GraphicsDevice);
        _versionText = "v" + GameVersion.GetDisplayVersion();

        // Preload SFX bytes off-thread; create/register SoundEffects on the main thread in Update.
        // This keeps startup I/O from stalling the first frames.
        _sfxPreloadTask = Task.Run(SoundEffectPreloader.LoadAllSoundEffectBytesFromDisk);

        // Preload level JSON (enumerate/read/deserialize) off-thread; apply progress + cache on main thread.
        _levelsPreloadTask = Task.Run(LevelCatalog.PreloadAllLevelsFromDisk);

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

        _gameIcon?.Dispose();
        _gameIcon = null;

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

        var iconPath = TryFindGameIconPath();
        if (iconPath != null)
        {
            try
            {
                using var stream = File.OpenRead(iconPath);
                _gameIcon = Texture2D.FromStream(_context.GraphicsDevice, stream);
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(LoadingState), nameof(OnEnter), "Failed to load game icon", ex, new { iconPath });
                _gameIcon?.Dispose();
                _gameIcon = null;
            }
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

        _gameIcon?.Dispose();
        _gameIcon = null;

        _font?.Dispose();
        _font = null;
    }

    public void Update(GameTime gameTime)
    {
        var dt = gameTime.ElapsedGameTime.TotalSeconds;
        _elapsed += dt;
        _gif?.Update((float)dt);

        if (!_sfxApplied && _sfxPreloadTask != null && _sfxPreloadTask.IsCompleted)
        {
            try
            {
                var pending = _sfxPreloadTask.GetAwaiter().GetResult();
                _ = SoundEffectPreloader.ApplyToSoundManager(_context.SoundManager, pending);
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Audio", nameof(LoadingState), nameof(Update), "SFX preload/apply failed", ex);
            }
            finally
            {
                _sfxApplied = true;
            }
        }

        if (!_levelsApplied && _levelsPreloadTask != null && _levelsPreloadTask.IsCompleted)
        {
            try
            {
                var levels = _levelsPreloadTask.GetAwaiter().GetResult();
                LevelCatalog.ApplyPreloadedLevels(levels);
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(LoadingState), nameof(Update), "Level preload/apply failed", ex);
                // Ensure downstream code doesn't block forever waiting for levels.
                try
                {
                    LevelCatalog.ApplyPreloadedLevels(Array.Empty<LevelConfig>());
                }
                catch
                {
                    // Ignore.
                }
            }
            finally
            {
                _levelsApplied = true;
            }
        }

        var sfxReady = _sfxPreloadTask == null || (_sfxPreloadTask.IsCompleted && _sfxApplied);
        var levelsReady = _levelsPreloadTask == null || (_levelsPreloadTask.IsCompleted && _levelsApplied);
        if (_elapsed >= MinDisplaySeconds && sfxReady && levelsReady)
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
            const int titleScale = 4;
            const int subtitleScale = 2;
            const float spacingTitleToSubtitle = 10f;
            const float spacingSubtitleToIcon = 14f;

            var subtitle = _context.Localization.T("game.subtitle");

            var titleSize = _font.MeasureString(title, titleScale);
            var subtitleSize = _font.MeasureString(subtitle, subtitleScale);

            var iconScale = 1f;
            var iconDrawW = 0f;
            var iconDrawH = 0f;
            if (_gameIcon != null)
            {
                var desiredW = 160f;
                iconScale = desiredW / _gameIcon.Width;
                iconDrawW = _gameIcon.Width * iconScale;
                iconDrawH = _gameIcon.Height * iconScale;
            }

            var blockHeight = titleSize.Y + spacingTitleToSubtitle + subtitleSize.Y + (_gameIcon != null ? (spacingSubtitleToIcon + iconDrawH) : 0f);
            var startY = (viewport.Height - blockHeight) / 2f - 80f;
            if (startY < 24f)
            {
                startY = 24f;
            }

            var titlePos = new Vector2((viewport.Width - titleSize.X) / 2f, startY);
            _font.DrawString(spriteBatch, title, titlePos, Color.White, titleScale);

            var subtitlePos = new Vector2((viewport.Width - subtitleSize.X) / 2f, titlePos.Y + titleSize.Y + spacingTitleToSubtitle);
            _font.DrawString(spriteBatch, subtitle, subtitlePos, Color.LightGray, subtitleScale);

            if (_gameIcon != null)
            {
                var iconPos = new Vector2((viewport.Width - iconDrawW) / 2f, subtitlePos.Y + subtitleSize.Y + spacingSubtitleToIcon);
                spriteBatch.Draw(_gameIcon, iconPos, null, Color.White, 0f, Vector2.Zero, iconScale, SpriteEffects.None, 0f);
            }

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

    private static string? TryFindGameIconPath()
    {
        try
        {
            var path = FileContentLocator.TryResolveContentPath(Path.Combine("Icon", "GameIcon.png"));
            return path != null && File.Exists(path) ? path : null;
        }
        catch
        {
            return null;
        }
    }
}
