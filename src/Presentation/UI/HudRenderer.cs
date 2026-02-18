using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Core.Localization;

namespace BlipBlopClone.Presentation.UI;

public sealed class HudRenderer
{
    private readonly PixelFont _font;
    private readonly LocalizationService _loc;

    public HudRenderer(PixelFont font, LocalizationService localization)
    {
        _font = font;
        _loc = localization;
    }

    public void Draw(
        SpriteBatch spriteBatch,
        Player player,
        int lives,
        string levelName,
        int progressPercent,
        string pauseHint)
    {
        var viewport = spriteBatch.GraphicsDevice.Viewport;
        var padding = 20f;
        var topY = padding;
        const int scale = 2;

        // Top-left: pause indicator.
        _font.DrawString(spriteBatch, pauseHint, new Vector2(padding, topY), Color.LightGray, scale);

        // Top-center: player life + available lives.
        var hpFormat = _loc.T("hud.hp", "HP: {0}/{1}");
        var hpText = SafeFormat(hpFormat, player.Health, player.MaxHitPoints);

        var livesFormat = _loc.T("hud.lives", "Lives: {0}");
        var livesText = SafeFormat(livesFormat, lives);

        var centerText = $"{hpText}  {livesText}";
        var centerSize = _font.MeasureString(centerText, scale);
        _font.DrawString(spriteBatch, centerText, new Vector2((viewport.Width - centerSize.X) / 2f, topY), Color.White, scale);

        // Top-right: current level name.
        var levelSize = _font.MeasureString(levelName, scale);
        _font.DrawString(
            spriteBatch,
            levelName,
            new Vector2(viewport.Width - padding - levelSize.X, topY),
            Color.White,
            scale);

        // Bottom-left: level progression percentage.
        var progressFormat = _loc.T("hud.progress", "Progress: {0}%");
        var progressText = SafeFormat(progressFormat, progressPercent);
        var progressSize = _font.MeasureString(progressText, scale);
        _font.DrawString(
            spriteBatch,
            progressText,
            new Vector2(padding, viewport.Height - padding - progressSize.Y),
            Color.LightGray,
            scale);
    }

    private static string SafeFormat(string format, params object[] args)
    {
        try
        {
            return string.Format(format, args);
        }
        catch
        {
            return format;
        }
    }
}
