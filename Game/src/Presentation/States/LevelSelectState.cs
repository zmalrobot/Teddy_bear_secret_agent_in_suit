using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using System.IO;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Content;

namespace BlipBlopClone.Presentation.States;

public sealed class LevelSelectState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private ParallaxBackground? _background;
    private PixelFont? _font;
    private int _selectedIndex;
    private LevelConfig[] _levels = System.Array.Empty<LevelConfig>();

    public LevelSelectState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _font = new PixelFont(_context.GraphicsDevice);
        _selectedIndex = 0;

        _levels = LevelCatalog.LoadAllLevels().ToArray();
        TryPlayMainMenuMusic();

        _background?.Dispose();
        _background = null;

        // Level selection screen background.
        if (RandomBackgroundAssembler.TryBuildFromBackgroundPath(_context.GraphicsDevice, "Backgrounds/Main/LelvelSelection", out var bg))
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
    }

    public void Update(GameTime gameTime)
    {
        var optionCount = _levels.Length + 1; // + Back

        if (_context.InputService.IsMenuUpPressed())
        {
            _selectedIndex = (_selectedIndex - 1 + optionCount) % optionCount;
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _selectedIndex = (_selectedIndex + 1) % optionCount;
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            if (_selectedIndex < _levels.Length)
            {
                var level = _levels[_selectedIndex];
                if (level.LevelAvaiable)
                {
                    _stateManager.Change(new LevelLoadingState(_context, _stateManager, level));
                }
            }
            else
            {
                _stateManager.Change(new IntroMenuState(_context, _stateManager));
            }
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
        var title = _context.Localization.T("levelSelect.title", "Level Select");
        var titleScale = 4;
        var titleSize = _font.MeasureString(title, titleScale);
        _font.DrawString(spriteBatch, title, new Vector2((viewport.Width - titleSize.X) / 2f, 90f), Color.White, titleScale);

        var baseY = 240f;
        for (var i = 0; i < _levels.Length; i++)
        {
            var label = $"{_levels[i].LevelOrder:00} {_levels[i].LevelName}";
            var isAvailable = _levels[i].LevelAvaiable;
            var color = isAvailable
                ? (i == _selectedIndex ? Color.Yellow : Color.White)
                : (i == _selectedIndex ? Color.DarkGray : Color.Gray);
            var size = _font.MeasureString(label, 3);
            _font.DrawString(spriteBatch, label, new Vector2((viewport.Width - size.X) / 2f, baseY + i * 50f), color, 3);
        }

        var backIndex = _levels.Length;
        var backLabel = _context.Localization.T("common.back", "Back");
        var backColor = backIndex == _selectedIndex ? Color.Yellow : Color.White;
        var backSize = _font.MeasureString(backLabel, 3);
        _font.DrawString(spriteBatch, backLabel, new Vector2((viewport.Width - backSize.X) / 2f, baseY + _levels.Length * 50f + 20f), backColor, 3);

        spriteBatch.End();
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
