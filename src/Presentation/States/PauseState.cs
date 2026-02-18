using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;

namespace BlipBlopClone.Presentation.States;

/// <summary>
/// Simple pause overlay rendered on top of the playing state. Pops itself when pause is pressed again.
/// </summary>
public sealed class PauseState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private Texture2D? _overlayTexture;
    private SpriteFont? _font;

    public PauseState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _overlayTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _overlayTexture.SetData(new[] { new Color(0, 0, 0, 200) });
        _font = SafeLoadFont("Fonts/Default");
    }

    public void OnExit()
    {
        _overlayTexture?.Dispose();
    }

    public void Update(GameTime gameTime)
    {
        if (_context.InputService.IsPausePressed())
        {
            _stateManager.Pop();
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        spriteBatch.Draw(_overlayTexture!, destinationRectangle: new Rectangle(0, 0, _context.GraphicsDevice.Viewport.Width, _context.GraphicsDevice.Viewport.Height), color: Color.White);

        if (_font != null)
        {
            var pauseText = "Paused";
            var resumeText = "Press ESC to resume";
            var pauseSize = _font.MeasureString(pauseText);
            var resumeSize = _font.MeasureString(resumeText);
            var center = new Vector2(_context.GraphicsDevice.Viewport.Width / 2f, _context.GraphicsDevice.Viewport.Height / 2f);
            spriteBatch.DrawString(_font, pauseText, center - pauseSize * 0.5f - new Vector2(0f, 20f), Color.White);
            spriteBatch.DrawString(_font, resumeText, center - resumeSize * 0.5f + new Vector2(0f, 20f), Color.LightGray);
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
