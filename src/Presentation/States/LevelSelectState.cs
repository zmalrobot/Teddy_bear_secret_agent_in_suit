using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;

namespace BlipBlopClone.Presentation.States;

public sealed class LevelSelectState : IGameState
{
    private const int LevelCount = 3;

    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private ParallaxBackground? _background;
    private PixelFont? _font;
    private int _selectedIndex;

    public LevelSelectState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _font = new PixelFont(_context.GraphicsDevice);
        _selectedIndex = 0;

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
    }

    public void Update(GameTime gameTime)
    {
        var optionCount = LevelCount + 1; // + Back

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
            if (_selectedIndex < LevelCount)
            {
                var level = _selectedIndex + 1;
                _stateManager.Change(new PlayingState(_context, _stateManager, startAtLevel: level));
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
        var title = "Level Select";
        var titleScale = 4;
        var titleSize = _font.MeasureString(title, titleScale);
        _font.DrawString(spriteBatch, title, new Vector2((viewport.Width - titleSize.X) / 2f, 90f), Color.White, titleScale);

        var baseY = 240f;
        for (var i = 0; i < LevelCount; i++)
        {
            var label = $"Level {i + 1}";
            var color = i == _selectedIndex ? Color.Yellow : Color.White;
            var size = _font.MeasureString(label, 3);
            _font.DrawString(spriteBatch, label, new Vector2((viewport.Width - size.X) / 2f, baseY + i * 50f), color, 3);
        }

        var backIndex = LevelCount;
        var backLabel = "Back";
        var backColor = backIndex == _selectedIndex ? Color.Yellow : Color.White;
        var backSize = _font.MeasureString(backLabel, 3);
        _font.DrawString(spriteBatch, backLabel, new Vector2((viewport.Width - backSize.X) / 2f, baseY + LevelCount * 50f + 20f), backColor, 3);

        spriteBatch.End();
    }
}
