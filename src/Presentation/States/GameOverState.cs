using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Core.Levels;

namespace BlipBlopClone.Presentation.States;

public sealed class GameOverState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private readonly int _finalScore;
    private readonly LevelConfig? _level;
    private Texture2D? _overlayTexture;
    private SpriteFont? _font;

    public GameOverState(GameContext context, GameStateManager stateManager, int finalScore, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _finalScore = finalScore;
        _level = level;
    }

    public void OnEnter()
    {
        _overlayTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _overlayTexture.SetData(new[] { new Color(0, 0, 0, 220) });
        _font = SafeLoadFont("Fonts/Default");
    }

    public void OnExit()
    {
        _overlayTexture?.Dispose();
    }

    public void Update(GameTime gameTime)
    {
        if (_context.InputService.IsFirePressed())
        {
            var first = LevelCatalog.GetFirstLevelOrNull();
            _stateManager.Change(new LevelLoadingState(_context, _stateManager, first));
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        spriteBatch.Draw(_overlayTexture!, destinationRectangle: new Rectangle(0, 0, _context.GraphicsDevice.Viewport.Width, _context.GraphicsDevice.Viewport.Height), color: Color.White);

        if (_font != null)
        {
            var title = _context.Localization.T("gameover.title", "Game Over");
            var scoreText = _context.Localization.F("gameover.score", _finalScore);
            var prompt = _context.Localization.T("gameover.restart", "Press Fire to restart");
            var center = new Vector2(_context.GraphicsDevice.Viewport.Width / 2f, _context.GraphicsDevice.Viewport.Height / 2f);
            spriteBatch.DrawString(_font, title, center - _font.MeasureString(title) * 0.5f - new Vector2(0, 40f), Color.White);
            spriteBatch.DrawString(_font, scoreText, center - _font.MeasureString(scoreText) * 0.5f, Color.Orange);
            spriteBatch.DrawString(_font, prompt, center - _font.MeasureString(prompt) * 0.5f + new Vector2(0, 40f), Color.LightGray);
        }

        spriteBatch.End();
    }

    private SpriteFont? SafeLoadFont(string assetName)
    {
        try
        {
            return _context.Content.Load<SpriteFont>(assetName);
        }
        catch
        {
            return null;
        }
    }
}
