using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using System.IO;

namespace BlipBlopClone.Presentation.States;

public sealed class OptionsState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private PixelFont? _font;
    private ParallaxBackground? _background;
    private int _selectedIndex;

    private readonly Point[] _resolutions =
    {
        new(1280, 720),
        new(1600, 900),
        new(1920, 1080),
        new(2560, 1440)
    };

    private enum Option
    {
        Resolution,
        WindowMode,
        Gpu,
        Audio,
        MasterVolume,
        MusicVolume,
        ShowFps,
        Back
    }

    private static readonly Option[] Options =
    {
        Option.Resolution,
        Option.WindowMode,
        Option.Gpu,
        Option.Audio,
        Option.MasterVolume,
        Option.MusicVolume,
        Option.ShowFps,
        Option.Back
    };

    public OptionsState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _font = new PixelFont(_context.GraphicsDevice);
        _selectedIndex = 0;

        TryPlayMainMenuMusic();

        _background?.Dispose();
        _background = null;
        if (RandomBackgroundAssembler.TryBuild(_context.GraphicsDevice, out var bg))
        {
            _background = bg;
        }

        // Keep SoundManager in sync with setting.
        _context.SoundManager.Enabled = _context.Settings.AudioEnabled;
        _context.SoundManager.SetVolumes(_context.Settings.MasterVolume, _context.Settings.MusicVolume);
        if (!_context.Settings.AudioEnabled)
        {
            _context.SoundManager.StopSong();
        }
    }

    public void OnExit()
    {
        _background?.Dispose();
        _background = null;

        _font?.Dispose();
        _font = null;
    }

    public void Update(GameTime gameTime)
    {
        if (_context.InputService.IsMenuUpPressed())
        {
            _selectedIndex = (_selectedIndex - 1 + Options.Length) % Options.Length;
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _selectedIndex = (_selectedIndex + 1) % Options.Length;
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            HandleSelect(Options[_selectedIndex]);
        }

        if (_context.InputService.IsMenuLeftPressed())
        {
            HandleAdjust(Options[_selectedIndex], -1);
        }

        if (_context.InputService.IsMenuRightPressed())
        {
            HandleAdjust(Options[_selectedIndex], +1);
        }

        if (_context.InputService.IsMenuBackPressed())
        {
            _stateManager.Change(new IntroMenuState(_context, _stateManager));
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;

        if (_background != null)
        {
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _background.Draw(spriteBatch, _context.Camera.Position);
            spriteBatch.End();
        }

        if (_font == null)
        {
            return;
        }

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        var viewport = _context.GraphicsDevice.Viewport;
        var title = "Options";
        var titleSize = _font.MeasureString(title, 4);
        _font.DrawString(spriteBatch, title, new Vector2((viewport.Width - titleSize.X) / 2f, 90f), Color.White, 4);

        var hint = "UP/DOWN + ENTER  |  ESC BACK";
        _font.DrawString(spriteBatch, hint, new Vector2(18f, viewport.Height - 40f), Color.LightGray, 2);

        var baseY = 210f;
        for (var i = 0; i < Options.Length; i++)
        {
            var option = Options[i];
            var line = GetLine(option);
            var color = i == _selectedIndex ? Color.Yellow : Color.White;
            var size = _font.MeasureString(line, 3);
            _font.DrawString(spriteBatch, line, new Vector2((viewport.Width - size.X) / 2f, baseY + i * 48f), color, 3);
        }

        spriteBatch.End();
    }

    private string GetLine(Option option)
    {
        var settings = _context.Settings;

        return option switch
        {
            Option.Resolution => $"Resolution: {settings.Resolution.X}x{settings.Resolution.Y}",
            Option.WindowMode => $"Window: {FormatWindowMode(settings.WindowMode)}",
            Option.Gpu => $"GPU: {GetGpuName(settings.PreferredAdapterIndex)}",
            Option.Audio => $"Audio: {(settings.AudioEnabled ? "On" : "Off")}",
            Option.MasterVolume => $"Master Volume: {FormatSlider(settings.MasterVolume)}",
            Option.MusicVolume => $"Music Volume:  {FormatSlider(settings.MusicVolume)}",
            Option.ShowFps => $"Show FPS: {(settings.ShowFps ? "On" : "Off")}",
            Option.Back => "Back",
            _ => ""
        };
    }

    private void HandleSelect(Option option)
    {
        var settings = _context.Settings;

        switch (option)
        {
            case Option.Resolution:
                CycleResolution();
                ApplyVideoSettings();
                break;

            case Option.WindowMode:
                settings.WindowMode = (WindowMode)(((int)settings.WindowMode + 1) % 3);
                ApplyVideoSettings();
                break;

            case Option.Gpu:
                CycleGpu();
                // Adapter selection is applied when the graphics device is created.
                // It may require restarting the game to take effect on some platforms.
                break;

            case Option.Audio:
                settings.AudioEnabled = !settings.AudioEnabled;
                _context.SoundManager.Enabled = settings.AudioEnabled;
                // Enabled setter stops music when turning off.
                break;

            case Option.MasterVolume:
            case Option.MusicVolume:
                // Adjust with Left/Right.
                break;

            case Option.ShowFps:
                settings.ShowFps = !settings.ShowFps;
                break;

            case Option.Back:
                _stateManager.Change(new IntroMenuState(_context, _stateManager));
                break;
        }
    }

    private void HandleAdjust(Option option, int direction)
    {
        var settings = _context.Settings;
        const float step = 0.05f;

        switch (option)
        {
            case Option.MasterVolume:
                settings.MasterVolume = Clamp01(settings.MasterVolume + direction * step);
                _context.SoundManager.SetVolumes(settings.MasterVolume, settings.MusicVolume);
                break;
            case Option.MusicVolume:
                settings.MusicVolume = Clamp01(settings.MusicVolume + direction * step);
                _context.SoundManager.SetVolumes(settings.MasterVolume, settings.MusicVolume);
                break;
        }
    }

    private static string FormatSlider(float value)
    {
        value = Clamp01(value);
        var filled = (int)System.MathF.Round(value * 10f);
        if (filled < 0) filled = 0;
        if (filled > 10) filled = 10;
        var bar = new string('#', filled) + new string('-', 10 - filled);
        var percent = (int)System.MathF.Round(value * 100f);
        return $"[{bar}] {percent}%";
    }

    private static float Clamp01(float v)
    {
        if (v < 0f) return 0f;
        if (v > 1f) return 1f;
        return v;
    }

    private void CycleResolution()
    {
        var current = _context.Settings.Resolution;
        var index = 0;
        for (var i = 0; i < _resolutions.Length; i++)
        {
            if (_resolutions[i] == current)
            {
                index = i;
                break;
            }
        }

        index = (index + 1) % _resolutions.Length;
        _context.Settings.Resolution = _resolutions[index];
    }

    private void ApplyVideoSettings()
    {
        var settings = _context.Settings;

        switch (settings.WindowMode)
        {
            case WindowMode.Windowed:
                _context.Window.IsBorderless = false;
                _context.Graphics.IsFullScreen = false;
                _context.Graphics.PreferredBackBufferWidth = settings.Resolution.X;
                _context.Graphics.PreferredBackBufferHeight = settings.Resolution.Y;
                _context.Graphics.ApplyChanges();
                break;

            case WindowMode.Fullscreen:
                _context.Window.IsBorderless = false;
                _context.Graphics.IsFullScreen = true;
                _context.Graphics.ApplyChanges();
                break;

            case WindowMode.FullscreenWindow:
                _context.Graphics.IsFullScreen = false;
                _context.Window.IsBorderless = true;
                var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                _context.Graphics.PreferredBackBufferWidth = mode.Width;
                _context.Graphics.PreferredBackBufferHeight = mode.Height;
                _context.Graphics.ApplyChanges();
                break;
        }
    }

    private void CycleGpu()
    {
        var adapters = GraphicsAdapter.Adapters;
        if (adapters.Count == 0)
        {
            _context.Settings.PreferredAdapterIndex = 0;
            return;
        }

        var index = _context.Settings.PreferredAdapterIndex;
        index = (index + 1) % adapters.Count;
        _context.Settings.PreferredAdapterIndex = index;
    }

    private static string GetGpuName(int index)
    {
        var adapters = GraphicsAdapter.Adapters;
        if (adapters.Count == 0)
        {
            return "Default";
        }

        if (index < 0 || index >= adapters.Count)
        {
            index = 0;
        }

        return adapters[index].Description;
    }

    private static string FormatWindowMode(WindowMode mode) => mode switch
    {
        WindowMode.Windowed => "Window",
        WindowMode.Fullscreen => "Fullscreen",
        WindowMode.FullscreenWindow => "Fullscreen Window",
        _ => "Window"
    };

    private void TryPlayMainMenuMusic()
    {
        var path = FileContentLocator.TryFindMusicPath("MainMenu");
        if (path == null)
        {
            return;
        }

        _context.SoundManager.PlaySongFromFile(path, loop: true);
    }
}
