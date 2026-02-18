using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Core.Localization;

namespace BlipBlopClone.Presentation.UI;

public sealed class HudRenderer
{
    private readonly SpriteFont _font;
    private readonly Texture2D _pixel;
    private readonly LocalizationService _loc;

    public HudRenderer(SpriteFont font, Texture2D pixel, LocalizationService localization)
    {
        _font = font;
        _pixel = pixel;
        _loc = localization;
    }

    public void Draw(SpriteBatch spriteBatch, Player player, int score, int lives, int wave, float waveCountdown)
    {
        var viewport = spriteBatch.GraphicsDevice.Viewport;
        var padding = new Vector2(20f, 20f);
        var textColor = Color.White;
        spriteBatch.DrawString(_font, _loc.F("hud.hp", player.Health, player.MaxHitPoints), padding, textColor);
        spriteBatch.DrawString(_font, _loc.F("hud.score", score), padding + new Vector2(0f, 24f), Color.Yellow);
        spriteBatch.DrawString(_font, _loc.F("hud.lives", lives), padding + new Vector2(0f, 48f), Color.LightGreen);
        var waveText = wave > 0 ? _loc.F("hud.wave", wave) : _loc.T("hud.preparing", "Preparing...");
        spriteBatch.DrawString(_font, waveText, new Vector2(viewport.Width - 200f, padding.Y), Color.Cyan);
        spriteBatch.DrawString(_font, _loc.F("hud.nextIn", waveCountdown), new Vector2(viewport.Width - 220f, padding.Y + 24f), Color.Cyan * 0.75f);

        DrawHealthBar(spriteBatch, player, padding + new Vector2(0f, 70f));
    }

    private void DrawHealthBar(SpriteBatch spriteBatch, Player player, Vector2 position)
    {
        const int width = 200;
        const int height = 12;
        var backgroundRect = new Rectangle((int)position.X, (int)position.Y, width, height);
        spriteBatch.Draw(_pixel, backgroundRect, Color.Black * 0.4f);
        var percentage = player.Health / (float)player.MaxHitPoints;
        var fillRect = new Rectangle(backgroundRect.X, backgroundRect.Y, (int)(width * percentage), height);
        spriteBatch.Draw(_pixel, fillRect, Color.Red);
    }
}
