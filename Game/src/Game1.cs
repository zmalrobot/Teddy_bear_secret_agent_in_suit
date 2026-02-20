using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Camera;
using BlipBlopClone.Core.Input;
using BlipBlopClone.Core.States;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Domain.Systems;
using BlipBlopClone.Presentation.States;
using BlipBlopClone.Presentation.UI;
using BlipBlopClone.Services.Audio;
using BlipBlopClone.Core.Localization;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Core.Player;

namespace BlipBlopClone;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly GameStateManager _stateManager;
    private readonly IInputService _inputService;
    private readonly CollisionSystem _collisionSystem;
    private readonly AnimationSystem _animationSystem;
    private readonly SoundManager _soundManager;
    private readonly GameSettings _settings;
    private readonly LocalizationService _localization;

    private SpriteBatch? _spriteBatch;
    private Camera2D? _camera;
    private GameContext? _context;
    private PixelFont? _debugFont;
    private double _fpsAccum;
    private int _fpsFrames;
    private int _fps;
    private int _appliedMaxFramerate;
    private string? _rendererRuntimeLabel;

    public Game1()
    {
        _settings = new GameSettings();

        // Load persisted settings as early as possible (affects adapter selection and startup defaults).
        _ = PlayerProgressCatalog.TryLoadSettingsInto(_settings);

        _appliedMaxFramerate = int.MinValue;
        ApplyMaxFramerateIfNeeded();

        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };

        _graphics.PreparingDeviceSettings += (_, e) =>
        {
            var adapters = GraphicsAdapter.Adapters;
            if (adapters.Count == 0)
            {
                return;
            }

            var index = _settings.PreferredAdapterIndex;
            if (index < 0 || index >= adapters.Count)
            {
                index = 0;
            }

            e.GraphicsDeviceInformation.Adapter = adapters[index];
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        _stateManager = new GameStateManager();
        _inputService = new KeyboardInputService();
        _collisionSystem = new CollisionSystem();
        _animationSystem = new AnimationSystem();
        _soundManager = new SoundManager();
        _localization = new LocalizationService();
        _localization.LoadStartup();
    }

    protected override void Initialize()
    {
        base.Initialize();
        Window.Title = _localization.T("game.title");
        _camera = new Camera2D(GraphicsDevice.Viewport);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _debugFont = new PixelFont(GraphicsDevice);
        _camera ??= new Camera2D(GraphicsDevice.Viewport);

        _localization.LoadStartup();

        // If a locale was persisted in player.json, apply it now.
        if (!string.IsNullOrWhiteSpace(_settings.Locale) && !_settings.Locale.Equals(_localization.Locale, System.StringComparison.OrdinalIgnoreCase))
        {
            _localization.TrySetLanguage(_settings.Locale);
        }

        Window.Title = _localization.T("game.title");

        // Ensure player progress is loaded/created before any state relies on it.
        _ = LevelCatalog.LoadAllLevels();

        // Apply persisted video settings.
        _graphics.PreferredBackBufferWidth = _settings.Resolution.X;
        _graphics.PreferredBackBufferHeight = _settings.Resolution.Y;
        _graphics.IsFullScreen = _settings.WindowMode == WindowMode.Fullscreen;
        Window.IsBorderless = _settings.WindowMode == WindowMode.FullscreenWindow;
        _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
        _graphics.ApplyChanges();

        _soundManager.SetVolumes(_settings.MasterVolume, _settings.MusicVolume);
        _soundManager.Enabled = _settings.AudioEnabled;
        _context = new GameContext(Content, _graphics, GraphicsDevice, Window, _spriteBatch, _inputService, _camera, _collisionSystem, _animationSystem, _soundManager, _localization, Exit, _settings);
        _stateManager.Push(new LoadingState(_context, _stateManager));
    }

    protected override void Update(GameTime gameTime)
    {
        _inputService.Update();

        // Ensure camera uses the active viewport (resolution/window-mode can change at runtime).
        _camera?.SetViewport(GraphicsDevice.Viewport);

        ApplyMaxFramerateIfNeeded();

        if (_graphics.SynchronizeWithVerticalRetrace != _settings.VSync)
        {
            _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
            _graphics.ApplyChanges();
        }

        if (_inputService.IsPausePressed())
        {
            if (_stateManager.Peek() is PlayingState playing)
            {
                _stateManager.Push(new PauseState(_context!, _stateManager, playing.Level));
            }
        }

        _stateManager.Update(gameTime);
        base.Update(gameTime);
    }

    private void ApplyMaxFramerateIfNeeded()
    {
        var desired = _settings.MaxFramerate;
        if (desired == _appliedMaxFramerate)
        {
            return;
        }

        _appliedMaxFramerate = desired;

        if (desired <= 0)
        {
            // Uncapped (subject to vsync/driver). Keep default TargetElapsedTime in case other systems assume a value.
            IsFixedTimeStep = false;
            TargetElapsedTime = System.TimeSpan.FromSeconds(1.0 / 60.0);
            return;
        }

        // Cap via fixed timestep.
        IsFixedTimeStep = true;
        TargetElapsedTime = System.TimeSpan.FromSeconds(1.0 / desired);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        _stateManager.Draw(gameTime);

        if (_context?.Settings.ShowFps == true && _debugFont != null && _spriteBatch != null)
        {
            _fpsAccum += gameTime.ElapsedGameTime.TotalSeconds;
            _fpsFrames++;
            if (_fpsAccum >= 1.0)
            {
                _fps = (int)System.Math.Round(_fpsFrames / _fpsAccum);
                _fpsFrames = 0;
                _fpsAccum = 0;
            }

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _rendererRuntimeLabel ??= DetectRendererRuntimeLabel();
            var text = _context.Localization.F("hud.fpsRuntime", _fps, _rendererRuntimeLabel);
            var viewport = GraphicsDevice.Viewport;
            var margin = 18f;
            var pos = new Vector2(margin, margin);
            _debugFont.DrawString(_spriteBatch, text, pos, Color.Black, 2);
            _spriteBatch.End();
        }

        base.Draw(gameTime);
    }

    private string DetectRendererRuntimeLabel()
    {
        if (_context == null)
        {
            return string.Empty;
        }

        var backend = Program.GetCurrentRendererBackend();
        var loc = _context.Localization;

        // Best-effort software detection based on adapter description.
        // (MonoGame doesn't expose a stable "backend" API across platforms, so we keep this simple.)
        var adapterDescription = string.Empty;
        try
        {
            adapterDescription = GraphicsDevice.Adapter?.Description ?? string.Empty;
        }
        catch
        {
            adapterDescription = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(adapterDescription))
        {
            if (adapterDescription.Contains("Microsoft Basic Render Driver", System.StringComparison.OrdinalIgnoreCase) ||
                adapterDescription.Contains("WARP", System.StringComparison.OrdinalIgnoreCase) ||
                adapterDescription.Contains("llvmpipe", System.StringComparison.OrdinalIgnoreCase) ||
                adapterDescription.Contains("SwiftShader", System.StringComparison.OrdinalIgnoreCase))
            {
                return loc.T("renderer.software");
            }
        }

        return backend switch
        {
            RendererBackend.DirectX => loc.T("renderer.directx"),
            RendererBackend.OpenGL => loc.T("renderer.opengl"),
            RendererBackend.Software => loc.T("renderer.software"),
            _ => loc.T("renderer.opengl")
        };
    }

    protected override void UnloadContent()
    {
        _debugFont?.Dispose();
        _debugFont = null;
        base.UnloadContent();
    }
}
