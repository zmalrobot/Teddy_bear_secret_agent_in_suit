using FontStashSharp;
using FontStashSharp.Interfaces;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.IO;

namespace KillTheBrainrot.LevelEditor;

public sealed class LevelEditorGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch? _spriteBatch;

    private readonly Editor.EditorApp _app;

    private const double StartupMinDisplaySeconds = 2.0;
    private double _startupElapsed;
    private bool _startupDone;

    private FontSystem? _startupFontSystem;
    private DynamicSpriteFont? _startupFont;
    private string _startupVersionText = string.Empty;
    private AnimatedGifTexture? _startupGif;

    public LevelEditorGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1600,
            PreferredBackBufferHeight = 900,
            SynchronizeWithVerticalRetrace = true
        };

        IsMouseVisible = true;
        Window.AllowUserResizing = true;

        // We ship Content/ next to the executable; editor reads JSON and images from disk.
        Content.RootDirectory = "Content";

        _app = new Editor.EditorApp();
    }

    protected override void Initialize()
    {
        base.Initialize();
        BlipBlopClone.Services.Platform.WindowsNativeWindowIcon.TryApplyFromExe(Window);
        _app.Initialize(Window);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _app.LoadContent(GraphicsDevice, Content);

        _startupElapsed = 0;
        _startupDone = false;
        _startupVersionText = "Level Editor v" + EditorVersion.GetDisplayVersion();
        TryInitStartupFont();
        TryInitStartupGif();

        BlipBlopClone.Services.Platform.WindowsNativeWindowIcon.TryApplyFromExe(Window);
    }

    protected override void Update(GameTime gameTime)
    {
        if (Keyboard.GetState().IsKeyDown(Keys.Escape))
        {
            Exit();
            return;
        }

        if (!_startupDone)
        {
            _startupElapsed += gameTime.ElapsedGameTime.TotalSeconds;
            _startupGif?.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            if (_startupElapsed >= StartupMinDisplaySeconds)
            {
                _startupDone = true;
            }

            base.Update(gameTime);
            return;
        }

        _app.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(18, 18, 20));

        if (_spriteBatch is null)
            return;

        if (!_startupDone)
        {
            DrawStartupLoading(_spriteBatch);
            base.Draw(gameTime);
            return;
        }

        _app.Draw(gameTime, _spriteBatch);
        base.Draw(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _startupFontSystem?.Dispose();
            _startupFontSystem = null;
            _startupFont = null;

            _startupGif?.Dispose();
            _startupGif = null;
        }

        base.Dispose(disposing);
    }

    private void DrawStartupLoading(SpriteBatch sb)
    {
        sb.Begin(samplerState: SamplerState.PointClamp);

        if (_startupFont != null)
        {
            var viewport = GraphicsDevice.Viewport;

            var title = "Level Editor";
            var titleSize = _startupFont.MeasureString(title);
            var titlePos = new Vector2((viewport.Width - titleSize.X) / 2f, (viewport.Height - titleSize.Y) / 2f);
            sb.DrawString(_startupFont, title, titlePos, Color.White);

            const int pad = 16;
            var vSize = _startupFont.MeasureString(_startupVersionText);
            var vPos = new Vector2(pad, viewport.Height - vSize.Y - pad);
            sb.DrawString(_startupFont, _startupVersionText, vPos, new Color(200, 200, 200));
        }

        if (_startupGif != null)
        {
            const int pad = 16;
            const float scale = 2f;
            var w = _startupGif.Width * scale;
            var h = _startupGif.Height * scale;
            var viewport = GraphicsDevice.Viewport;
            var pos = new Vector2(viewport.Width - w - pad, viewport.Height - h - pad);
            sb.Draw(_startupGif.CurrentFrame, pos, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        sb.End();
    }

    private void TryInitStartupFont()
    {
        // Use the same runtime font approach as EditorApp, but keep the loading screen self-contained.
        var fontPath = TryFindEditorFontPath();
        if (fontPath == null)
        {
            return;
        }

        _startupFontSystem?.Dispose();
        _startupFontSystem = new FontSystem(new FontSystemSettings
        {
            FontResolutionFactor = 2,
            KernelWidth = 2,
            KernelHeight = 2
        });

        _startupFontSystem.AddFont(File.ReadAllBytes(fontPath));
        _startupFont = _startupFontSystem.GetFont(28);
    }

    private static string? TryFindEditorFontPath()
    {
        const string fontRel = "Fonts\\PixelifySans-Regular.ttf";

        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir is not null; i++)
            {
                // Packaged editor may ship Content/ next to exe.
                var c1 = Path.Combine(dir.FullName, "Content", fontRel);
                if (File.Exists(c1))
                {
                    return c1;
                }

                // Local dev: Content might be under Game/Content.
                var c2 = Path.Combine(dir.FullName, "Game", "Content", fontRel);
                if (File.Exists(c2))
                {
                    return c2;
                }

                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore.
        }

        return null;
    }

    private void TryInitStartupGif()
    {
        var gifPath = TryFindStartupGifPath();
        if (gifPath == null)
        {
            return;
        }

        try
        {
            _startupGif?.Dispose();
            _startupGif = AnimatedGifTexture.LoadFromFile(GraphicsDevice, gifPath);
        }
        catch
        {
            _startupGif?.Dispose();
            _startupGif = null;
        }
    }

    private static string? TryFindStartupGifPath()
    {
        const string rel = "Loading\\three_dots.gif";

        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir is not null; i++)
            {
                // Packaged editor may ship Content/ next to exe.
                var c1 = Path.Combine(dir.FullName, "Content", rel);
                if (File.Exists(c1))
                {
                    return c1;
                }

                // Requested: use Game\Content\Loading\three_dots.gif when available.
                var c2 = Path.Combine(dir.FullName, "Game", "Content", rel);
                if (File.Exists(c2))
                {
                    return c2;
                }

                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore.
        }

        return null;
    }
}
