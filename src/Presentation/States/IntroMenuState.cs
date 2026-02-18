using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using System.IO;
using BlipBlopClone.Core.Levels;

namespace BlipBlopClone.Presentation.States;

public sealed class IntroMenuState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private ParallaxBackground? _background;
    private PixelFont? _font;
    private int _selectedIndex;
    private LevelConfig? _continueLevel;

    private static readonly string[] Options =
    {
        "Continue",
        "Start New Game",
        "Level Select",
        "Options",
        "Exit"
    };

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

        if (RandomBackgroundAssembler.TryBuild(_context.GraphicsDevice, out var bg))
        {
            _background = bg;
        }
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
            _selectedIndex = (_selectedIndex - 1 + Options.Length) % Options.Length;
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _selectedIndex = (_selectedIndex + 1) % Options.Length;
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            switch (_selectedIndex)
            {
                case 0:
                    if (_continueLevel != null)
                    {
                        _stateManager.Change(new PlayingState(_context, _stateManager, _continueLevel));
                    }
                    break;
                case 1:
                    LevelCatalog.TryClearCurrentLevel();
                    _stateManager.Change(new PlayingState(_context, _stateManager, GetDefaultLevel()));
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
        var title = "Kill the brainrot";
        var titleScale = 4;
        var titleSize = _font.MeasureString(title, titleScale);
        var titlePos = new Vector2((viewport.Width - titleSize.X) / 2f, 90f);
        _font.DrawString(spriteBatch, title, titlePos, Color.White, titleScale);

        var hint = "UP/DOWN + ENTER";
        _font.DrawString(spriteBatch, hint, new Vector2(18f, viewport.Height - 40f), Color.LightGray, 2);

        var baseY = 260f;
        for (var i = 0; i < Options.Length; i++)
        {
            var option = Options[i];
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
