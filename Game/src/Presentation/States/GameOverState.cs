using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Presentation.UI;

namespace BlipBlopClone.Presentation.States;

public sealed class GameOverState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private Texture2D? _overlayTexture;
    private Texture2D? _fadeTexture;
    private PixelFont? _font;
    private double _elapsed;
    private bool _isLeaving;
    private double _leaveElapsed;
    private bool _suppressInputOnce;

    private const double FadeSeconds = 0.35;

    public GameOverState(GameContext context, GameStateManager stateManager)
    {
        _context = context;
        _stateManager = stateManager;
    }

    public void OnEnter()
    {
        _elapsed = 0;
        _isLeaving = false;
        _leaveElapsed = 0;
        _suppressInputOnce = true;

        _overlayTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _overlayTexture.SetData(new[] { new Color(0, 0, 0, 200) });

        _fadeTexture?.Dispose();
        _fadeTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _fadeTexture.SetData(new[] { Color.White });

        _font?.Dispose();
        _font = new PixelFont(_context.GraphicsDevice);

        // Pause/stop any music while on the game over screen.
        _context.SoundManager.StopSong();

        // Requested: after game over, clear all current flags.
        LevelCatalog.TryClearCurrentLevel();
    }

    public void OnExit()
    {
        _overlayTexture?.Dispose();
        _overlayTexture = null;

        _fadeTexture?.Dispose();
        _fadeTexture = null;

        _font?.Dispose();
        _font = null;
    }

    public void Update(GameTime gameTime)
    {
        var dt = gameTime.ElapsedGameTime.TotalSeconds;
        _elapsed += dt;

        if (_isLeaving)
        {
            _leaveElapsed += dt;
            if (_leaveElapsed >= FadeSeconds)
            {
                // Remove this overlay, then replace paused gameplay with the main menu.
                _stateManager.Pop();
                _stateManager.Change(new IntroMenuState(_context, _stateManager));
            }
            return;
        }

        if (_suppressInputOnce)
        {
            _suppressInputOnce = false;
            return;
        }

        // Single button: Return to main menu.
        if (_context.InputService.IsMenuSelectPressed() || _context.InputService.IsMenuBackPressed())
        {
            _isLeaving = true;
            _leaveElapsed = 0;
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        var viewport = _context.GraphicsDevice.Viewport;
        spriteBatch.Draw(
            _overlayTexture!,
            destinationRectangle: new Rectangle(0, 0, viewport.Width, viewport.Height),
            color: Color.White);

        if (_font != null)
        {
            var title = _context.Localization.T("gameover.title", "Game Over");
            var button = _context.Localization.T("gameover.returnMain", "Return to main menu");

            var titleScale = 5;
            var buttonScale = 3;

            var titleSize = _font.MeasureString(title, titleScale);
            var buttonSize = _font.MeasureString(button, buttonScale);
            var centerX = viewport.Width / 2f;
            var centerY = viewport.Height / 2f;

            var titlePos = new Vector2(centerX - titleSize.X / 2f, centerY - titleSize.Y / 2f - 40f);
            var buttonPos = new Vector2(centerX - buttonSize.X / 2f, titlePos.Y + titleSize.Y + 40f);

            _font.DrawString(spriteBatch, title, titlePos, Color.White, titleScale);

            // Button background (simple rectangle) + text.
            var pad = 10;
            var rect = new Rectangle(
                (int)buttonPos.X - pad,
                (int)buttonPos.Y - pad,
                (int)buttonSize.X + pad * 2,
                (int)buttonSize.Y + pad * 2);
            spriteBatch.Draw(_fadeTexture!, rect, Color.Black * 0.35f);
            _font.DrawString(spriteBatch, button, buttonPos, Color.Yellow, buttonScale);
        }

        DrawFade(spriteBatch, viewport);

        spriteBatch.End();
    }

    private void DrawFade(SpriteBatch spriteBatch, Viewport viewport)
    {
        if (_fadeTexture == null)
        {
            return;
        }

        var alpha = _isLeaving
            ? (float)MathHelper.Clamp((float)(_leaveElapsed / FadeSeconds), 0f, 1f)
            : (float)MathHelper.Clamp(1f - (float)(_elapsed / FadeSeconds), 0f, 1f);

        if (alpha <= 0f)
        {
            return;
        }

        spriteBatch.Draw(
            _fadeTexture,
            destinationRectangle: new Rectangle(0, 0, viewport.Width, viewport.Height),
            color: Color.Black * alpha);
    }
}
