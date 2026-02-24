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
using BlipBlopClone.Content;
using BlipBlopClone.Services.Diagnostics;
using BlipBlopClone.Services.Platform;
using Common.Platform.Windows;
using System;
using System.Diagnostics;
using System.Threading;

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
    private long _frameCounter;

    public Game1()
    {
        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(Game1), "Game1 ctor start");

        _settings = new GameSettings();

        // Load persisted settings as early as possible (affects adapter selection and startup defaults).
        try
        {
            _ = PlayerProgressCatalog.TryLoadSettingsInto(_settings);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Persistence", nameof(Game1), nameof(Game1), "Failed to load persisted settings", ex);
        }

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

        try
        {
            _localization.LoadStartup();
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Localization", nameof(Game1), nameof(Game1), "LoadStartup failed", ex);
        }

        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(Game1), "Game1 ctor end", new
        {
            rendererBackend = Program.GetCurrentRendererBackend().ToString(),
            preferredAdapterIndex = _settings.PreferredAdapterIndex,
            resolution = new { x = _settings.Resolution.X, y = _settings.Resolution.Y },
            windowMode = _settings.WindowMode.ToString(),
            vsync = _settings.VSync,
            maxFramerate = _settings.MaxFramerate,
            locale = _settings.Locale,
            audioEnabled = _settings.AudioEnabled,
            masterVolume = _settings.MasterVolume,
            musicVolume = _settings.MusicVolume
        });
    }

    protected override void Initialize()
    {
        using var initTiming = StructuredLog.Measure("Lifecycle", nameof(Game1), nameof(Initialize), "Initialize");
        base.Initialize();

        WindowsNativeWindowIcon.TryApplyFromExe(Window);
        Window.Title = _localization.T("game.title");
        _camera = new Camera2D(GraphicsDevice.Viewport);

        // Match LevelEditor behavior: start on the monitor where the cursor currently is.
        // We do this early (before any potential fullscreen transitions) and later again after
        // applying persisted resolution/window-mode in LoadContent.
        WindowsCursorMonitorWindowPlacement.TryCenterWindowOnCursorMonitor(Window, _graphics);

        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(Initialize), "Initialize complete", new
        {
            title = Window.Title,
            viewport = new { w = GraphicsDevice.Viewport.Width, h = GraphicsDevice.Viewport.Height }
        });
    }

    protected override void LoadContent()
    {
        using var loadContentTiming = StructuredLog.Measure("Lifecycle", nameof(Game1), nameof(LoadContent), "LoadContent");

        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _debugFont = new PixelFont(GraphicsDevice);
        _camera ??= new Camera2D(GraphicsDevice.Viewport);

        try
        {
            _localization.LoadStartup();
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Localization", nameof(Game1), nameof(LoadContent), "LoadStartup failed", ex);
        }

        // If a locale was persisted in player.json, apply it now.
        if (!string.IsNullOrWhiteSpace(_settings.Locale) && !_settings.Locale.Equals(_localization.Locale, System.StringComparison.OrdinalIgnoreCase))
        {
            var desired = _settings.Locale;
            var applied = false;
            try
            {
                applied = _localization.TrySetLanguage(desired);
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Localization", nameof(Game1), nameof(LoadContent), "TrySetLanguage threw", ex, new { desired });
            }

            StructuredLog.Info("Localization", nameof(Game1), nameof(LoadContent), "Apply persisted locale", new
            {
                desired,
                applied,
                current = _localization.Locale
            });
        }

        Window.Title = _localization.T("game.title");

        // Ensure player progress is loaded/created before any state relies on it.
        using (var loadLevelsTiming = StructuredLog.Measure("Content", nameof(Game1), nameof(LoadContent), "LoadAllLevels"))
        {
            _ = LevelCatalog.LoadAllLevels();
        }

        // Apply persisted video settings.
        _graphics.PreferredBackBufferWidth = _settings.Resolution.X;
        _graphics.PreferredBackBufferHeight = _settings.Resolution.Y;

        // Ensure the window is on the cursor monitor before a fullscreen toggle,
        // so exclusive fullscreen picks the intended display.
        WindowsCursorMonitorWindowPlacement.TryCenterWindowOnCursorMonitor(Window, _graphics);

        _graphics.IsFullScreen = _settings.WindowMode == WindowMode.Fullscreen;
        Window.IsBorderless = _settings.WindowMode == WindowMode.FullscreenWindow;
        _graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
        _graphics.ApplyChanges();

        // Re-center after ApplyChanges for windowed modes (size can change during ApplyChanges).
        if (_settings.WindowMode == WindowMode.Windowed)
        {
            WindowsCursorMonitorWindowPlacement.TryCenterWindowOnCursorMonitor(Window, _graphics);
        }

        WindowsNativeWindowIcon.TryApplyFromExe(Window);

        _soundManager.SetVolumes(_settings.MasterVolume, _settings.MusicVolume);
        _soundManager.Enabled = _settings.AudioEnabled;

        // SFX are loaded from disk (no MGCB pipeline). Player SFX are required.
        PlayerSoundEffectCatalog.RegisterAll(_soundManager);
        EnemySoundEffectCatalog.RegisterAll(_soundManager);

        _context = new GameContext(Content, _graphics, GraphicsDevice, Window, _spriteBatch, _inputService, _camera, _collisionSystem, _animationSystem, _soundManager, _localization, Exit, _settings);
        _stateManager.Push(new LoadingState(_context, _stateManager));

        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(LoadContent), "LoadContent complete", new
        {
            resolution = new { w = _graphics.PreferredBackBufferWidth, h = _graphics.PreferredBackBufferHeight },
            fullscreen = _graphics.IsFullScreen,
            borderless = Window.IsBorderless,
            vsync = _graphics.SynchronizeWithVerticalRetrace,
            audioEnabled = _soundManager.Enabled,
            locale = _localization.Locale
        });
    }

    protected override void Update(GameTime gameTime)
    {
        StructuredLog.SetFrame(Interlocked.Increment(ref _frameCounter));

        var updateSw = Stopwatch.StartNew();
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
                StructuredLog.Info("UI", nameof(Game1), nameof(Update), "Pause pressed; pushing PauseState", new
                {
                    level = playing.Level?.LevelName
                });
                _stateManager.Push(new PauseState(_context!, _stateManager, playing.Level));
            }
        }

        try
        {
            _stateManager.Update(gameTime);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Lifecycle", nameof(Game1), nameof(Update), "Unhandled exception during state update", ex, new
            {
                state = _stateManager.Peek()?.GetType().Name,
                elapsedMs = gameTime.ElapsedGameTime.TotalMilliseconds
            });
            throw;
        }

        updateSw.Stop();
        if (StructuredLog.ShouldLogEveryNFrames("Perf.Frame.Update", 60))
        {
            StructuredLog.Debug("Perf", nameof(Game1), nameof(Update), "Frame update timing", new
            {
                elapsedMs = updateSw.Elapsed.TotalMilliseconds,
                dtMs = gameTime.ElapsedGameTime.TotalMilliseconds,
                state = _stateManager.Peek()?.GetType().Name
            });
        }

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
        var drawSw = Stopwatch.StartNew();
        GraphicsDevice.Clear(Color.Black);
        try
        {
            _stateManager.Draw(gameTime);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Lifecycle", nameof(Game1), nameof(Draw), "Unhandled exception during state draw", ex, new
            {
                state = _stateManager.Peek()?.GetType().Name
            });
            throw;
        }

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

        drawSw.Stop();
        if (StructuredLog.ShouldLogEveryNFrames("Perf.Frame.Draw", 60))
        {
            StructuredLog.Debug("Perf", nameof(Game1), nameof(Draw), "Frame draw timing", new
            {
                elapsedMs = drawSw.Elapsed.TotalMilliseconds,
                state = _stateManager.Peek()?.GetType().Name
            });
        }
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
        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(UnloadContent), "UnloadContent start");
        _debugFont?.Dispose();
        _debugFont = null;
        base.UnloadContent();

        StructuredLog.Info("Lifecycle", nameof(Game1), nameof(UnloadContent), "UnloadContent end");
        StructuredLog.Shutdown();
    }
}
