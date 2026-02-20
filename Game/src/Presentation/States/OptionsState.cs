using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using System.IO;
using System.Linq;
using BlipBlopClone.Core.Localization;
using BlipBlopClone.Content;
using BlipBlopClone.Core.Player;

namespace BlipBlopClone.Presentation.States;

public sealed class OptionsState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private PixelFont? _font;
    private ParallaxBackground? _background;
    private int _selectedIndex;
    private string? _statusText;
    private double _statusTimeRemaining;
    private bool _isPickingLanguage;
    private int _languageIndex;
    private TranslationFile[] _languages = System.Array.Empty<TranslationFile>();
    private int _maxFramerateCeiling;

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
        Renderer,
        VSync,
        MaxFramerate,
        Gpu,
        Audio,
        MasterVolume,
        MusicVolume,
        Language,
        ShowFps,
        Back
    }

    private static readonly Option[] Options =
    {
        Option.Resolution,
        Option.WindowMode,
        Option.Renderer,
        Option.VSync,
        Option.MaxFramerate,
        Option.Gpu,
        Option.Audio,
        Option.MasterVolume,
        Option.MusicVolume,
        Option.Language,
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
        _isPickingLanguage = false;
        _statusText = null;
        _statusTimeRemaining = 0;
        _maxFramerateCeiling = GetMaxRefreshRateOrFallback();

        _languages = _context.Localization.GetLanguagesOrderedByName().ToArray();
        _languageIndex = GetInitialLanguageIndex(_languages);

        TryPlayMainMenuMusic();

        _background?.Dispose();
        _background = null;

        // Settings screen background.
        if (RandomBackgroundAssembler.TryBuildFromBackgroundPath(_context.GraphicsDevice, "Backgrounds/Main/Settings", out var bg))
        {
            _background = bg;
            // Keep settings/sound init below.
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
        if (_statusTimeRemaining > 0)
        {
            _statusTimeRemaining -= gameTime.ElapsedGameTime.TotalSeconds;
            if (_statusTimeRemaining <= 0)
            {
                _statusTimeRemaining = 0;
                _statusText = null;
            }
        }

        if (_isPickingLanguage)
        {
            UpdateLanguagePicker();
            return;
        }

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
            PlayerProgressCatalog.TrySaveSettings(_context.Settings);
            _stateManager.Change(new IntroMenuState(_context, _stateManager));
        }
    }

    private void UpdateLanguagePicker()
    {
        if (_languages.Length == 0)
        {
            if (_context.InputService.IsMenuBackPressed())
            {
                _isPickingLanguage = false;
            }
            return;
        }

        if (_context.InputService.IsMenuUpPressed())
        {
            _languageIndex = (_languageIndex - 1 + _languages.Length) % _languages.Length;
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _languageIndex = (_languageIndex + 1) % _languages.Length;
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            var locale = _languages[_languageIndex].Locale;
            if (!string.IsNullOrWhiteSpace(locale))
            {
                _context.Localization.TrySetLanguage(locale);
                _context.Window.Title = _context.Localization.T("game.title");
                _context.Settings.Locale = locale;
            }

            _languages = _context.Localization.GetLanguagesOrderedByName().ToArray();
            _languageIndex = GetInitialLanguageIndex(_languages);
            _isPickingLanguage = false;
        }

        if (_context.InputService.IsMenuBackPressed())
        {
            _isPickingLanguage = false;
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
        var title = _isPickingLanguage
            ? _context.Localization.T("language.title")
            : _context.Localization.T("options.title");
        var titleSize = _font.MeasureString(title, 4);
        _font.DrawString(spriteBatch, title, new Vector2((viewport.Width - titleSize.X) / 2f, 90f), Color.White, 4);

        var hint = _context.Localization.T("hint.upDownEnterEscBack");
        _font.DrawString(spriteBatch, hint, new Vector2(18f, viewport.Height - 40f), Color.LightGray, 2);

        if (!string.IsNullOrWhiteSpace(_statusText))
        {
            const int pad = 16;
            const int scale = 2;
            var size = _font.MeasureString(_statusText, scale);
            var pos = new Vector2(viewport.Width - size.X - pad, viewport.Height - size.Y - pad);
            _font.DrawString(spriteBatch, _statusText, pos, Color.LightGray, scale);
        }

        if (_isPickingLanguage)
        {
            DrawLanguagePicker(spriteBatch, viewport);
        }
        else
        {
            var baseY = 190f;
            var spacingY = 42f;
            for (var i = 0; i < Options.Length; i++)
            {
                var option = Options[i];
                var line = GetLine(option);
                var color = i == _selectedIndex ? Color.Yellow : Color.White;
                var size = _font.MeasureString(line, 3);
                _font.DrawString(spriteBatch, line, new Vector2((viewport.Width - size.X) / 2f, baseY + i * spacingY), color, 3);
            }
        }

        spriteBatch.End();
    }

    private void DrawLanguagePicker(SpriteBatch spriteBatch, Viewport viewport)
    {
        if (_languages.Length == 0)
        {
            var empty = _context.Localization.T("language.none");
            var size = _font!.MeasureString(empty, 3);
            _font.DrawString(spriteBatch, empty, new Vector2((viewport.Width - size.X) / 2f, 260f), Color.Gray, 3);
            return;
        }

        var anyCurrent = _languages.Any(l => l.CurrentLanguage);
        var check = _context.Localization.T("language.check");
        var uncheck = _context.Localization.T("language.uncheck");

        var baseY = 210f;
        for (var i = 0; i < _languages.Length; i++)
        {
            var lang = _languages[i];
            var isChecked = lang.CurrentLanguage || (!anyCurrent && lang.DefalutLanguage);
            var mark = isChecked ? check : uncheck;
            var name = string.IsNullOrWhiteSpace(lang.LanguageName) ? (lang.Locale ?? string.Empty) : lang.LanguageName;
            var line = $"{mark} {name}";
            var color = i == _languageIndex ? Color.Yellow : Color.White;
            var size = _font!.MeasureString(line, 3);
            _font.DrawString(spriteBatch, line, new Vector2((viewport.Width - size.X) / 2f, baseY + i * 48f), color, 3);
        }
    }

    private string GetLine(Option option)
    {
        var settings = _context.Settings;

        return option switch
        {
            Option.Resolution => $"{_context.Localization.T("options.resolution")}: {settings.Resolution.X}x{settings.Resolution.Y}",
            Option.WindowMode => $"{_context.Localization.T("options.window")}: {FormatWindowMode(settings.WindowMode)}",
            Option.Renderer => $"{_context.Localization.T("options.renderer")}: {FormatRenderer(settings.Renderer)}",
            Option.VSync => $"{_context.Localization.T("options.vsync")}: {(settings.VSync ? _context.Localization.T("options.on") : _context.Localization.T("options.off"))}",
            Option.MaxFramerate => $"{_context.Localization.T("options.maxFps")}: {FormatMaxFramerate(settings.MaxFramerate)}",
            Option.Gpu => $"{_context.Localization.T("options.gpu")}: {GetGpuName(settings.PreferredAdapterIndex)}",
            Option.Audio => $"{_context.Localization.T("options.audio")}: {(settings.AudioEnabled ? _context.Localization.T("options.on") : _context.Localization.T("options.off"))}",
            Option.MasterVolume => $"{_context.Localization.T("options.masterVolume")}: {FormatSlider(settings.MasterVolume)}",
            Option.MusicVolume => $"{_context.Localization.T("options.musicVolume")}:  {FormatSlider(settings.MusicVolume)}",
            Option.Language => $"{_context.Localization.T("options.language")}: {_context.Localization.LanguageName}",
            Option.ShowFps => $"{_context.Localization.T("options.showFps")}: {(settings.ShowFps ? _context.Localization.T("options.on") : _context.Localization.T("options.off"))}",
            Option.Back => _context.Localization.T("options.back"),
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

            case Option.Renderer:
                {
                    var before = settings.Renderer;
                    settings.Renderer = NextRenderer(settings.Renderer, +1);
                    if (settings.Renderer != before)
                    {
                        ShowRestartRequiredPopup();
                    }
                }
                // Applied on next start (if the corresponding build exists).
                break;

            case Option.VSync:
                settings.VSync = !settings.VSync;
                break;

            case Option.MaxFramerate:
                settings.MaxFramerate = NextMaxFramerate(settings.MaxFramerate, +1, _maxFramerateCeiling);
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

            case Option.Language:
                _languages = _context.Localization.GetLanguagesOrderedByName().ToArray();
                _languageIndex = GetInitialLanguageIndex(_languages);
                _isPickingLanguage = true;
                break;

            case Option.ShowFps:
                settings.ShowFps = !settings.ShowFps;
                break;

            case Option.Back:
                PlayerProgressCatalog.TrySaveSettings(_context.Settings);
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
            case Option.Renderer:
                {
                    var before = settings.Renderer;
                    settings.Renderer = NextRenderer(settings.Renderer, direction);
                    if (settings.Renderer != before)
                    {
                        ShowRestartRequiredPopup();
                    }
                }
                break;

            case Option.VSync:
                settings.VSync = !settings.VSync;
                break;

            case Option.MaxFramerate:
                settings.MaxFramerate = NextMaxFramerate(settings.MaxFramerate, direction, _maxFramerateCeiling);
                break;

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

    private static RendererBackend NextRenderer(RendererBackend current, int direction)
    {
        direction = direction >= 0 ? 1 : -1;
        var value = ((int)current + direction) % 3;
        if (value < 0)
        {
            value += 3;
        }

        return (RendererBackend)value;
    }

    private void ShowRestartRequiredPopup()
    {
        _statusText = _context.Localization.T("options.restartRequired");
        _statusTimeRemaining = 2.5;
    }

    private static int NextMaxFramerate(int current, int direction, int maxRefreshRate)
    {
        // Build options dynamically: Unlimited (0) + 5..max in steps of 5, plus the exact max refresh rate
        // if it isn't divisible by 5.
        if (maxRefreshRate < 0)
        {
            maxRefreshRate = 0;
        }

        // Keep the list within a sane bound in case a driver reports something weird.
        if (maxRefreshRate > 1000)
        {
            maxRefreshRate = 1000;
        }

        var values = new System.Collections.Generic.List<int>(capacity: 256) { 0 };

        var step = 5;
        var upper = maxRefreshRate;
        if (upper > 0)
        {
            var upperStep = (upper / step) * step;
            for (var v = step; v <= upperStep; v += step)
            {
                values.Add(v);
            }

            if (upper % step != 0 && upper > step)
            {
                values.Add(upper);
            }
        }

        // If max refresh rate couldn't be detected, fall back to a reasonable ceiling.
        if (values.Count == 1)
        {
            for (var v = step; v <= 240; v += step)
            {
                values.Add(v);
            }
        }

        // Find current index (or closest).
        var index = values.IndexOf(current);
        if (index < 0)
        {
            // Snap to the nearest entry.
            var bestIndex = 0;
            var bestDist = int.MaxValue;
            for (var i = 0; i < values.Count; i++)
            {
                var dist = System.Math.Abs(values[i] - current);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIndex = i;
                }
            }
            index = bestIndex;
        }

        direction = direction >= 0 ? 1 : -1;
        index = (index + direction) % values.Count;
        if (index < 0)
        {
            index += values.Count;
        }

        return values[index];
    }

    private int GetMaxRefreshRateOrFallback()
    {
        if (!OperatingSystem.IsWindows())
        {
            return 0;
        }

        try
        {
            return WindowsDisplay.TryGetPrimaryDisplayRefreshRateHz() ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static class WindowsDisplay
    {
        private const int ENUM_CURRENT_SETTINGS = -1;

        public static int? TryGetPrimaryDisplayRefreshRateHz()
        {
            var devMode = new DEVMODE();
            devMode.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf<DEVMODE>();
            if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref devMode))
            {
                return null;
            }

            // Windows may report 1 for "default".
            var hz = (int)devMode.dmDisplayFrequency;
            if (hz <= 1)
            {
                return null;
            }

            return hz;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private struct DEVMODE
        {
            private const int CCHDEVICENAME = 32;
            private const int CCHFORMNAME = 32;

            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;

            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;

            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;

            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = CCHFORMNAME)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;

            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }
    }

    private string FormatRenderer(RendererBackend backend)
    {
        return backend switch
        {
            RendererBackend.Software => _context.Localization.T("renderer.software.restart"),
            RendererBackend.OpenGL => _context.Localization.T("renderer.opengl"),
            RendererBackend.DirectX => _context.Localization.T("renderer.directx.restart"),
            _ => _context.Localization.T("renderer.opengl")
        };
    }

    private string FormatMaxFramerate(int maxFps)
    {
        if (maxFps <= 0)
        {
            return _context.Localization.T("options.unlimited");
        }

        return maxFps.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
                _context.Camera.SetViewport(_context.GraphicsDevice.Viewport);
                break;

            case WindowMode.Fullscreen:
                _context.Window.IsBorderless = false;
                _context.Graphics.IsFullScreen = true;
                _context.Graphics.ApplyChanges();
                _context.Camera.SetViewport(_context.GraphicsDevice.Viewport);
                break;

            case WindowMode.FullscreenWindow:
                _context.Graphics.IsFullScreen = false;
                _context.Window.IsBorderless = true;
                var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                _context.Graphics.PreferredBackBufferWidth = mode.Width;
                _context.Graphics.PreferredBackBufferHeight = mode.Height;
                _context.Graphics.ApplyChanges();
                _context.Camera.SetViewport(_context.GraphicsDevice.Viewport);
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

    private string GetGpuName(int index)
    {
        var adapters = GraphicsAdapter.Adapters;
        if (adapters.Count == 0)
        {
            return _context.Localization.T("gpu.default");
        }

        if (index < 0 || index >= adapters.Count)
        {
            index = 0;
        }

        return SanitizeForPixelFont(adapters[index].Description);
    }

    private static string SanitizeForPixelFont(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        // The pixel font used by the UI does not include many extended Unicode glyphs.
        // Some GPU/driver descriptions contain symbols like ®/™ which would render as '?'.
        var s = value
            .Replace('®', ' ')
            .Replace('™', ' ')
            .Replace('©', ' ')
            .Replace('(', ' ')
            .Replace(')', ' ')
            .Replace('\u00A0', ' '); // NBSP

        var chars = new System.Text.StringBuilder(s.Length);
        var lastWasSpace = false;

        foreach (var ch in s)
        {
            // PixelFont doesn't necessarily include all punctuation, so keep a conservative set.
            // Allowed: letters, digits, whitespace, and a few separators.
            var isLetterOrDigit = (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');
            var isAllowedPunctuation = ch == ' ' || ch == '-' || ch == '_' || ch == '.';

            var outChar = (isLetterOrDigit || isAllowedPunctuation) ? ch : ' ';

            if (char.IsWhiteSpace(outChar))
            {
                if (!lastWasSpace)
                {
                    chars.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            chars.Append(outChar);
            lastWasSpace = false;
        }

        return chars.ToString().Trim();
    }

    private string FormatWindowMode(WindowMode mode) => mode switch
    {
        WindowMode.Windowed => _context.Localization.T("windowmode.window"),
        WindowMode.Fullscreen => _context.Localization.T("windowmode.fullscreen"),
        WindowMode.FullscreenWindow => _context.Localization.T("windowmode.fullscreenWindow"),
        _ => _context.Localization.T("windowmode.window")
    };

    private int GetInitialLanguageIndex(TranslationFile[] languages)
    {
        if (languages.Length == 0)
        {
            return 0;
        }

        for (var i = 0; i < languages.Length; i++)
        {
            if (languages[i].CurrentLanguage)
            {
                return i;
            }
        }

        for (var i = 0; i < languages.Length; i++)
        {
            if (languages[i].DefalutLanguage)
            {
                return i;
            }
        }

        return 0;
    }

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
