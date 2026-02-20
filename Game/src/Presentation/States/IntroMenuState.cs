using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using System.IO;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Content;

namespace BlipBlopClone.Presentation.States;

public sealed class IntroMenuState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private ParallaxBackground? _background;
    private PixelFont? _font;
    private int _selectedIndex;
    private LevelConfig? _continueLevel;
    private const int OptionCount = 5;

    public IntroMenuState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _font = new PixelFont(_context.GraphicsDevice);
        _selectedIndex = 0;

        _continueLevel = GetContinueLevelOrNull();

        TryPlayMainMenuMusic();

        _background?.Dispose();
        _background = null;

        // Main menu background.
        if (RandomBackgroundAssembler.TryBuildFromBackgroundPath(_context.GraphicsDevice, "Backgrounds/Main/Menu", out var bg))
        {
            _background = bg;
            return;
        }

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

    public void OnExit()
    {
        _background?.Dispose();
        _background = null;

        _font?.Dispose();
        _font = null;
        _continueLevel = null;
    }

    public void Update(GameTime gameTime)
    {
        if (_context.InputService.IsMenuUpPressed())
        {
            _selectedIndex = (_selectedIndex - 1 + OptionCount) % OptionCount;
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _selectedIndex = (_selectedIndex + 1) % OptionCount;
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            switch (_selectedIndex)
            {
                case 0:
                    if (_continueLevel != null)
                    {
                        _stateManager.Change(new LevelLoadingState(_context, _stateManager, _continueLevel));
                    }
                    break;
                case 1:
                    LevelCatalog.ResetAllProgress();
                    _stateManager.Change(new LevelLoadingState(_context, _stateManager, GetDefaultLevel()));
                    break;
                case 2:
                    _stateManager.Change(new LevelSelectState(_context, _stateManager));
                    break;
                case 3:
                    _stateManager.Change(new OptionsState(_context, _stateManager));
                    break;
                case 4:
                    _context.ExitGame();
                    break;
            }
        }

        if (_context.InputService.IsMenuBackPressed())
        {
            _context.ExitGame();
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
        var title = _context.Localization.T("game.title", "Kill the brainrot");
        var titleScale = 4;
        var titleSize = _font.MeasureString(title, titleScale);
        var titlePos = new Vector2((viewport.Width - titleSize.X) / 2f, 90f);
        _font.DrawString(spriteBatch, title, titlePos, Color.White, titleScale);

        var hint = _context.Localization.T("hint.upDownEnter", "UP/DOWN + ENTER");
        _font.DrawString(spriteBatch, hint, new Vector2(18f, viewport.Height - 40f), Color.LightGray, 2);

        var baseY = 260f;
        for (var i = 0; i < OptionCount; i++)
        {
            var option = GetOptionLabel(i);
            var scale = 3;
            var isEnabled = true;
            if (i == 0)
            {
                isEnabled = _continueLevel != null;
            }

            var color = isEnabled
                ? (i == _selectedIndex ? Color.Yellow : Color.White)
                : (i == _selectedIndex ? Color.DarkGray : Color.Gray);
            var size = _font.MeasureString(option, scale);
            var pos = new Vector2((viewport.Width - size.X) / 2f, baseY + i * 52f);
            _font.DrawString(spriteBatch, option, pos, color, scale);
        }

        spriteBatch.End();
    }

    private LevelConfig? GetDefaultLevel()
    {
        return LevelCatalog.GetFirstLevelOrNull();
    }

    private string GetOptionLabel(int index)
    {
        return index switch
        {
            0 => _context.Localization.T("menu.continue", "Continue"),
            1 => _context.Localization.T("menu.startNew", "Start New Game"),
            2 => _context.Localization.T("menu.levelSelect", "Level Select"),
            3 => _context.Localization.T("menu.options", "Options"),
            4 => _context.Localization.T("menu.exit", "Exit"),
            _ => string.Empty
        };
    }

    private LevelConfig? GetContinueLevelOrNull()
    {
        var current = LevelCatalog.GetCurrentLevelOrNull();
        if (current == null)
        {
            return null;
        }

        // If the current level is the first one, Continue should be disabled.
        if (current.LevelOrder <= 1)
        {
            return null;
        }

        return current;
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
