using FontStashSharp;
using FontStashSharp.Interfaces;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Common.Graphics;
using Common.Platform.Windows;
using KillTheBrainrot.LevelEditor.Services;

namespace KillTheBrainrot.LevelEditor;

public sealed class LevelEditorGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch? _spriteBatch;

    private bool _handlingClientResize;

    private readonly Editor.EditorApp _app;

    private const double StartupMinDisplaySeconds = 2.0;
    private double _startupElapsed;
    private bool _startupDone;

    private FontSystem? _startupFontSystem;
    private DynamicSpriteFont? _startupFont;
    private DynamicSpriteFont? _startupSubtitleFont;
    private string _startupVersionText = string.Empty;
    private AnimatedGifTexture? _startupGif;
    private Texture2D? _startupIcon;

    private readonly EditorLocalizationService _localization = new();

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

        var contentRoot = TryFindContentRootForTranslations();
        if (contentRoot != null)
        {
            _localization.LoadFromContentRoot(contentRoot);
        }

        Window.Title = _localization.T("editor.window.title", "Teddy bear secret agent in suit - Game editor");

        // Keep the backbuffer in sync with the OS window size (including maximize).
        Window.ClientSizeChanged += (_, _) => TrySyncBackBufferToClientBounds();

        TryPositionWindowOnCursorMonitor();
        TryMaximizeWindow();
        WindowsNativeWindowIcon.TryApplyFromExe(Window);
        _app.Initialize(Window);
    }

    private void TryMaximizeWindow()
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            var handle = Window.Handle;
            if (handle == IntPtr.Zero)
                return;

            SDL_MaximizeWindow(handle);
        }
        catch
        {
            // Ignore and fall back to default window state.
        }
    }

    private void TrySyncBackBufferToClientBounds()
    {
        if (_handlingClientResize)
            return;

        try
        {
            _handlingClientResize = true;

            var w = Window.ClientBounds.Width;
            var h = Window.ClientBounds.Height;
            if (w <= 0 || h <= 0)
                return;

            if (_graphics.PreferredBackBufferWidth == w && _graphics.PreferredBackBufferHeight == h)
                return;

            _graphics.PreferredBackBufferWidth = w;
            _graphics.PreferredBackBufferHeight = h;
            _graphics.ApplyChanges();
        }
        catch
        {
            // Ignore.
        }
        finally
        {
            _handlingClientResize = false;
        }
    }

    [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_MaximizeWindow(IntPtr window);

    private void TryPositionWindowOnCursorMonitor()
    {
        try
        {
            var cursor = Cursor.Position;
            var screen = Screen.FromPoint(cursor);
            var area = screen.WorkingArea;

            var width = _graphics.PreferredBackBufferWidth;
            var height = _graphics.PreferredBackBufferHeight;

            var x = area.Left + (area.Width - width) / 2;
            var y = area.Top + (area.Height - height) / 2;

            // Clamp within working area.
            if (x < area.Left) x = area.Left;
            if (y < area.Top) y = area.Top;
            if (x > area.Right - 50) x = area.Right - 50;
            if (y > area.Bottom - 50) y = area.Bottom - 50;

            Window.Position = new Microsoft.Xna.Framework.Point(x, y);
        }
        catch
        {
            // Ignore and keep default placement.
        }
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _app.LoadContent(GraphicsDevice, Content);

        _startupElapsed = 0;
        _startupDone = false;
        _startupVersionText = _localization.F("editor.version", EditorVersion.GetDisplayVersion());
        TryInitStartupFont();
        TryInitStartupGif();
        TryInitStartupIcon();

        WindowsNativeWindowIcon.TryApplyFromExe(Window);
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
            _startupSubtitleFont = null;

            _startupGif?.Dispose();
            _startupGif = null;

            _startupIcon?.Dispose();
            _startupIcon = null;
        }

        base.Dispose(disposing);
    }

    private void DrawStartupLoading(SpriteBatch sb)
    {
        sb.Begin(samplerState: SamplerState.PointClamp);

        if (_startupFont != null)
        {
            var viewport = GraphicsDevice.Viewport;

            var title = _localization.T("game.title", "Teddy bear secret agent in suit");
            var subtitle = _localization.T("editor.subtitle", "Game editor");

            var titleSize = _startupFont.MeasureString(title);
            var subtitleFont = _startupSubtitleFont ?? _startupFont;
            var subtitleSize = subtitleFont.MeasureString(subtitle);

            const float spacingTitleToSubtitle = 10f;
            const float spacingSubtitleToIcon = 14f;

            var iconScale = 1f;
            var iconDrawW = 0f;
            var iconDrawH = 0f;
            if (_startupIcon != null)
            {
                var desiredW = 160f;
                iconScale = desiredW / _startupIcon.Width;
                iconDrawW = _startupIcon.Width * iconScale;
                iconDrawH = _startupIcon.Height * iconScale;
            }

            var blockHeight = titleSize.Y + spacingTitleToSubtitle + subtitleSize.Y + (_startupIcon != null ? (spacingSubtitleToIcon + iconDrawH) : 0f);
            var startY = (viewport.Height - blockHeight) / 2f - 80f;
            if (startY < 24f)
            {
                startY = 24f;
            }

            var titlePos = new Vector2((viewport.Width - titleSize.X) / 2f, startY);
            sb.DrawString(_startupFont, title, titlePos, Color.White);

            var subtitlePos = new Vector2((viewport.Width - subtitleSize.X) / 2f, titlePos.Y + titleSize.Y + spacingTitleToSubtitle);
            sb.DrawString(subtitleFont, subtitle, subtitlePos, new Color(220, 220, 220));

            if (_startupIcon != null)
            {
                var iconPos = new Vector2((viewport.Width - iconDrawW) / 2f, subtitlePos.Y + subtitleSize.Y + spacingSubtitleToIcon);
                sb.Draw(_startupIcon, iconPos, null, Color.White, 0f, Vector2.Zero, iconScale, SpriteEffects.None, 0f);
            }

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
        _startupSubtitleFont = _startupFontSystem.GetFont(20);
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

    private static string? TryFindContentRootForTranslations()
    {
        static bool LooksLikeContentRoot(string root)
        {
            var translations = Path.Combine(root, "Translations");
            return Directory.Exists(translations) && File.Exists(Path.Combine(translations, "en_EN.json"));
        }

        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir is not null; i++)
            {
                var c1 = Path.Combine(dir.FullName, "Content");
                if (LooksLikeContentRoot(c1))
                    return c1;

                var c2 = Path.Combine(dir.FullName, "Game", "Content");
                if (LooksLikeContentRoot(c2))
                    return c2;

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

    private void TryInitStartupIcon()
    {
        var iconPath = TryFindStartupIconPath();
        if (iconPath == null)
        {
            return;
        }

        try
        {
            _startupIcon?.Dispose();
            using var stream = File.OpenRead(iconPath);
            _startupIcon = Texture2D.FromStream(GraphicsDevice, stream);
        }
        catch
        {
            _startupIcon?.Dispose();
            _startupIcon = null;
        }
    }

    private static string? TryFindStartupIconPath()
    {
        const string rel = "Icon\\LevelEditorIcon.png";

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

                // Requested: use Game\Content\Icon\LevelEditorIcon.png when available.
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
