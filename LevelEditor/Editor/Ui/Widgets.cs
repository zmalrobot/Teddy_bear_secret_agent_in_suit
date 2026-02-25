using System;
using System.Collections.Generic;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KillTheBrainrot.LevelEditor.Editor.Ui;

public static class Widgets
{
    private static readonly List<Action<SpriteBatch, UiContext>> _popupDrawQueue = new();

    public static void BeginFrame()
    {
        _popupDrawQueue.Clear();
    }

    public static void FlushPopups(SpriteBatch sb, UiContext ui)
    {
        if (_popupDrawQueue.Count == 0)
            return;

        foreach (var draw in _popupDrawQueue)
            draw(sb, ui);

        _popupDrawQueue.Clear();
    }

    public static bool Button(SpriteBatch sb, UiContext ui, Rectangle rect, string text, bool enabled = true)
    {
        var hovered = ui.Input.IsMouseOver(rect);
        var bg = enabled
            ? (hovered ? new Color(65, 65, 72) : new Color(48, 48, 54))
            : new Color(34, 34, 38);

        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        var size = ui.Font.MeasureString(text);
        var pos = new Vector2(rect.X + (rect.Width - size.X) / 2f, rect.Y + (rect.Height - size.Y) / 2f);
        sb.DrawString(ui.Font, text, pos, enabled ? Color.White : new Color(160, 160, 160));

        if (!enabled)
            return false;

        return ui.Input.LeftPressed && hovered;
    }

    public static void Label(SpriteBatch sb, UiContext ui, Vector2 pos, string text, Color? color = null)
    {
        sb.DrawString(ui.Font, text, pos, color ?? new Color(220, 220, 220));
    }

    public static bool Checkbox(SpriteBatch sb, UiContext ui, Rectangle rect, string label, bool value, bool enabled = true)
    {
        var boxSize = ui.S(18);
        var box = new Rectangle(rect.X, rect.Y + ui.S(2), boxSize, boxSize);
        var hovered = ui.Input.IsMouseOver(box) || ui.Input.IsMouseOver(rect);
        var interactive = enabled;

        var boxBg = interactive
            ? (hovered ? new Color(60, 60, 66) : new Color(44, 44, 50))
            : new Color(34, 34, 38);

        ui.Primitives.FillRect(sb, box, boxBg);
        ui.Primitives.DrawRect(sb, box, new Color(90, 90, 98));

        if (value)
        {
            var inset = Math.Max(1, ui.S(4));
            ui.Primitives.FillRect(
                sb,
                new Rectangle(box.X + inset, box.Y + inset, box.Width - inset * 2, box.Height - inset * 2),
                interactive ? new Color(190, 190, 210) : new Color(120, 120, 135));
        }

        sb.DrawString(ui.Font, label, new Vector2(rect.X + ui.S(24), rect.Y), interactive ? new Color(220, 220, 220) : new Color(150, 150, 150));

        if (interactive && ui.Input.LeftPressed && hovered)
            return !value;

        return value;
    }

    public static bool TextBox(SpriteBatch sb, UiContext ui, Rectangle rect, ref string text, out bool committed, bool enabled = true)
    {
        committed = false;
        var hovered = ui.Input.IsMouseOver(rect);
        var focused = ui.FocusedControl is Rectangle r && r.Equals(rect);

        if (!enabled && focused)
        {
            ui.FocusedControl = null;
            focused = false;
        }

        var bg = enabled
            ? (focused ? new Color(55, 55, 62) : (hovered ? new Color(50, 50, 56) : new Color(42, 42, 48)))
            : new Color(34, 34, 38);

        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, (enabled && focused) ? new Color(150, 150, 170) : new Color(90, 90, 98));

        if (enabled && ui.Input.LeftPressed && hovered)
            ui.FocusedControl = rect;

        // Basic keyboard input while focused.
        if (enabled && focused)
        {
            var keys = Keyboard.GetState().GetPressedKeys();
            foreach (var key in keys)
            {
                // Only react to edge (pressed) in a naive way by using InputState.
                if (!ui.Input.IsKeyPressed(key))
                    continue;

                if (key == Keys.Enter)
                {
                    committed = true;
                    ui.FocusedControl = null;
                }
                else if (key == Keys.Escape)
                {
                    ui.FocusedControl = null;
                }
                else if (key == Keys.Back)
                {
                    if (text.Length > 0)
                        text = text[..^1];
                }
                else
                {
                    var c = KeyToChar(key, ui.Input.Shift);
                    if (c != '\0')
                        text += c;
                }
            }
        }

        var drawText = text;
        if (enabled && focused && (DateTime.UtcNow.Millisecond / 500) % 2 == 0)
            drawText += "|";

        sb.DrawString(ui.Font, drawText, new Vector2(rect.X + ui.S(6), rect.Y + ui.S(4)), enabled ? new Color(230, 230, 230) : new Color(150, 150, 150));
        return focused;
    }

    public static bool MultiLineTextBox(SpriteBatch sb, UiContext ui, Rectangle rect, string text)
    {
        var hovered = ui.Input.IsMouseOver(rect);

        var bg = hovered ? new Color(50, 50, 56) : new Color(42, 42, 48);
        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        var paddingX = ui.S(6);
        var paddingY = ui.S(4);
        var maxWidth = Math.Max(1, rect.Width - paddingX * 2);

        var y = rect.Y + paddingY;
        foreach (var line in WrapText(ui, text ?? string.Empty, maxWidth))
        {
            if (y >= rect.Bottom - paddingY)
                break;

            sb.DrawString(ui.Font, line, new Vector2(rect.X + paddingX, y), new Color(230, 230, 230));
            y += (int)Math.Ceiling(ui.Measure("Ay").Y);
        }

        return ui.Input.LeftPressed && hovered;
    }

    public static void ScrollTextArea(SpriteBatch sb, UiContext ui, Rectangle rect, string text, ref int scrollY)
    {
        var hovered = ui.Input.IsMouseOver(rect);

        var bg = hovered ? new Color(50, 50, 56) : new Color(42, 42, 48);
        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        var paddingX = ui.S(8);
        var paddingY = ui.S(6);

        var scrollbarW = ui.S(12);
        var scrollbarGap = ui.S(6);

        var inner = new Rectangle(rect.X + 1, rect.Y + 1, Math.Max(0, rect.Width - 2), Math.Max(0, rect.Height - 2));
        var barRect = new Rectangle(inner.Right - scrollbarW - 1, inner.Y + 1, scrollbarW, Math.Max(0, inner.Height - 2));
        var textInner = new Rectangle(inner.X, inner.Y, Math.Max(0, inner.Width - scrollbarW - scrollbarGap), inner.Height);
        var maxWidth = Math.Max(1, textInner.Width - paddingX * 2);
        var lineHeight = (int)Math.Ceiling(ui.Measure("Ay").Y);
        lineHeight = Math.Max(1, lineHeight);

        var lines = WrapTextParagraphs(ui, text ?? string.Empty, maxWidth);
        var totalHeight = Math.Max(0, lines.Count * lineHeight);
        var maxScroll = Math.Max(0, totalHeight - textInner.Height);
        var canScroll = maxScroll > 0;

        if (ui.Input.ScrollWheelDelta != 0 && hovered)
        {
            scrollY -= Math.Sign(ui.Input.ScrollWheelDelta) * lineHeight * 3;
        }

        scrollY = Math.Clamp(scrollY, 0, maxScroll);

        // Avoid drawing partially visible lines (no per-widget scissor; scissor is captured at Begin()).
        var startIndex = scrollY / lineHeight;
        var y = textInner.Y + paddingY - (scrollY % lineHeight);

        for (var i = startIndex; i < lines.Count && y < textInner.Bottom; i++)
        {
            var lineRect = new Rectangle(textInner.X, y, textInner.Width, lineHeight);
            var fullyVisible = lineRect.Y >= textInner.Y && lineRect.Bottom <= textInner.Bottom;
            if (fullyVisible)
            {
                sb.DrawString(ui.Font, lines[i], new Vector2(textInner.X + paddingX, y), new Color(230, 230, 230));
            }

            y += lineHeight;
        }

        // Scrollbar (visual only)
        var barBg = canScroll ? new Color(30, 30, 36) : new Color(26, 26, 30);
        var barBorder = canScroll ? new Color(90, 90, 98) : new Color(60, 60, 66);
        ui.Primitives.FillRect(sb, barRect, barBg);
        ui.Primitives.DrawRect(sb, barRect, barBorder);

        var thumbMargin = ui.S(2);
        var thumbArea = new Rectangle(barRect.X + thumbMargin, barRect.Y + thumbMargin, Math.Max(1, barRect.Width - thumbMargin * 2), Math.Max(1, barRect.Height - thumbMargin * 2));

        int thumbH;
        int thumbY;
        if (!canScroll)
        {
            thumbH = thumbArea.Height;
            thumbY = thumbArea.Y;
        }
        else
        {
            var ratio = totalHeight <= 0 ? 1f : Math.Clamp(textInner.Height / (float)totalHeight, 0.05f, 1f);
            thumbH = (int)MathF.Round(thumbArea.Height * ratio);
            thumbH = Math.Clamp(thumbH, ui.S(18), thumbArea.Height);

            var t = maxScroll <= 0 ? 0f : Math.Clamp(scrollY / (float)maxScroll, 0f, 1f);
            thumbY = thumbArea.Y + (int)MathF.Round((thumbArea.Height - thumbH) * t);
        }

        var thumbRect = new Rectangle(thumbArea.X, thumbY, thumbArea.Width, thumbH);
        var thumb = canScroll
            ? (ui.Input.IsMouseOver(barRect) ? new Color(120, 120, 132) : new Color(100, 100, 110))
            : new Color(55, 55, 62);

        ui.Primitives.FillRect(sb, thumbRect, thumb);
        ui.Primitives.DrawRect(sb, thumbRect, canScroll ? new Color(90, 90, 98) : new Color(60, 60, 66));
    }

    public static int ListBox(SpriteBatch sb, UiContext ui, Rectangle rect, IReadOnlyList<string> items, int selectedIndex, ref int scroll, int itemHeight = 22)
    {
        ui.Primitives.FillRect(sb, rect, new Color(34, 34, 38));
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        itemHeight = Math.Max(1, ui.S(itemHeight));

        // We don't have per-widget scissor clipping here (MonoGame scissor state is captured at Begin()),
        // so avoid drawing partially visible rows that would otherwise spill into surrounding UI.
        var innerRect = new Rectangle(rect.X + 1, rect.Y + 1, Math.Max(0, rect.Width - 2), Math.Max(0, rect.Height - 2));

        if (ui.Input.ScrollWheelDelta != 0 && ui.Input.IsMouseOver(rect))
        {
            scroll -= Math.Sign(ui.Input.ScrollWheelDelta) * itemHeight * 2;
        }

        scroll = Math.Clamp(scroll, 0, Math.Max(0, items.Count * itemHeight - rect.Height));

        var startIndex = scroll / itemHeight;
        var y = innerRect.Y - (scroll % itemHeight);

        for (var i = startIndex; i < items.Count && y < rect.Bottom; i++)
        {
            var itemRect = new Rectangle(innerRect.X, y, innerRect.Width, itemHeight);
            var hoverRect = Rectangle.Intersect(itemRect, innerRect);
            var hovered = hoverRect.Width > 0 && hoverRect.Height > 0 && ui.Input.IsMouseOver(hoverRect);
            var selected = i == selectedIndex;

            var fullyVisible = itemRect.Y >= innerRect.Y && itemRect.Bottom <= innerRect.Bottom;

            if (fullyVisible)
            {
                if (selected)
                    ui.Primitives.FillRect(sb, itemRect, new Color(70, 70, 78));
                else if (hovered)
                    ui.Primitives.FillRect(sb, itemRect, new Color(50, 50, 56));

                var maxTextWidth = Math.Max(1, itemRect.Width - ui.S(12));
                var label = Ellipsize(ui, items[i], maxTextWidth);
                sb.DrawString(ui.Font, label, new Vector2(itemRect.X + ui.S(6), itemRect.Y + ui.S(3)), new Color(230, 230, 230));
            }

            if (ui.Input.LeftPressed && hovered)
                selectedIndex = i;

            y += itemHeight;
        }

        return selectedIndex;
    }

    private static string Ellipsize(UiContext ui, string text, int maxWidth)
    {
        text ??= string.Empty;
        if (maxWidth <= 1)
        {
            return string.Empty;
        }

        if (ui.Measure(text).X <= maxWidth)
        {
            return text;
        }

        const string ellipsis = "...";
        if (ui.Measure(ellipsis).X > maxWidth)
        {
            return string.Empty;
        }

        var lo = 0;
        var hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            var candidate = text[..mid] + ellipsis;
            if (ui.Measure(candidate).X <= maxWidth)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return text[..lo] + ellipsis;
    }

    public static bool Dropdown(SpriteBatch sb, UiContext ui, Rectangle rect, IReadOnlyList<string> items, ref int selectedIndex, ref bool open, ref int scroll, int maxVisible = 10)
    {
        var changed = false;
        var hovered = ui.Input.IsMouseOver(rect);
        ui.Primitives.FillRect(sb, rect, hovered ? new Color(50, 50, 56) : new Color(42, 42, 48));
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        var label = items.Count > 0 && selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : "(none)";
        sb.DrawString(ui.Font, label, new Vector2(rect.X + ui.S(6), rect.Y + ui.S(4)), new Color(230, 230, 230));

        // Toggle open.
        if (ui.Input.LeftPressed && hovered)
        {
            open = !open;
            ui.FocusedControl = rect;
        }

        if (open)
        {
            var itemHeight = Math.Max(1, ui.S(22));
            var visible = Math.Min(maxVisible, items.Count);
            var listRect = new Rectangle(rect.X, rect.Bottom + ui.S(2), rect.Width, visible * itemHeight + ui.S(2));

            if (ui.Input.ScrollWheelDelta != 0 && ui.Input.IsMouseOver(listRect))
                scroll -= Math.Sign(ui.Input.ScrollWheelDelta) * itemHeight * 2;

            scroll = Math.Clamp(scroll, 0, Math.Max(0, items.Count * itemHeight - (visible * itemHeight)));
            var firstIndex = scroll / itemHeight;

            // Handle input against the list even though we draw it later in the popup overlay pass.
            var hitY = listRect.Y + 1;
            for (var i = 0; i < visible; i++)
            {
                var idx = firstIndex + i;
                if (idx >= items.Count)
                    break;

                var r = new Rectangle(listRect.X + 1, hitY, listRect.Width - 2, itemHeight);
                var over = ui.Input.IsMouseOver(r);

                if (ui.Input.LeftPressed && over)
                {
                    selectedIndex = idx;
                    open = false;
                    changed = true;
                    break;
                }

                hitY += itemHeight;
            }

            // Click outside closes.
            if (ui.Input.LeftPressed && !rect.Contains(ui.Input.MousePosition) && !listRect.Contains(ui.Input.MousePosition))
                open = false;

            if (open)
            {
                var drawSelectedIndex = selectedIndex;
                var drawScroll = scroll;
                _popupDrawQueue.Add((popupSb, popupUi) =>
                {
                    var drawVisible = Math.Min(maxVisible, items.Count);
                    if (drawVisible <= 0)
                        return;

                    var drawItemHeight = Math.Max(1, popupUi.S(22));
                    var drawListRect = new Rectangle(rect.X, rect.Bottom + popupUi.S(2), rect.Width, drawVisible * drawItemHeight + popupUi.S(2));
                    var drawFirstIndex = Math.Clamp(drawScroll, 0, Math.Max(0, items.Count * drawItemHeight - (drawVisible * drawItemHeight))) / drawItemHeight;

                    popupUi.Primitives.FillRect(popupSb, drawListRect, new Color(34, 34, 38));
                    popupUi.Primitives.DrawRect(popupSb, drawListRect, new Color(90, 90, 98));

                    var yy = drawListRect.Y + 1;
                    for (var i = 0; i < drawVisible; i++)
                    {
                        var idx = drawFirstIndex + i;
                        if (idx >= items.Count)
                            break;

                        var r = new Rectangle(drawListRect.X + 1, yy, drawListRect.Width - 2, drawItemHeight);
                        var over = popupUi.Input.IsMouseOver(r);

                        if (idx == drawSelectedIndex)
                            popupUi.Primitives.FillRect(popupSb, r, new Color(70, 70, 78));
                        else if (over)
                            popupUi.Primitives.FillRect(popupSb, r, new Color(50, 50, 56));

                        popupSb.DrawString(popupUi.Font, items[idx], new Vector2(r.X + popupUi.S(6), r.Y + popupUi.S(3)), new Color(230, 230, 230));
                        yy += drawItemHeight;
                    }
                });
            }
        }

        return changed;
    }

    private static char KeyToChar(Keys key, bool shift)
    {
        if (key >= Keys.A && key <= Keys.Z)
        {
            var c = (char)('a' + (key - Keys.A));
            return shift ? char.ToUpperInvariant(c) : c;
        }

        if (key >= Keys.D0 && key <= Keys.D9)
        {
            var c = (char)('0' + (key - Keys.D0));
            return c;
        }

        if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
        {
            var c = (char)('0' + (key - Keys.NumPad0));
            return c;
        }

        return key switch
        {
            Keys.OemMinus => shift ? '_' : '-',
            Keys.OemPlus => shift ? '+' : '=',
            Keys.OemPeriod => shift ? '>' : '.',
            Keys.OemComma => shift ? '<' : ',',
            Keys.Decimal => '.',
            Keys.OemQuestion => shift ? '?' : '/',
            Keys.OemSemicolon => shift ? ':' : ';',
            Keys.OemQuotes => shift ? '"' : '\'',
            Keys.OemOpenBrackets => shift ? '{' : '[',
            Keys.OemCloseBrackets => shift ? '}' : ']',
            // Common for Windows paths.
            Keys.OemPipe => shift ? '|' : '\\',
            Keys.Space => ' ',
            _ => '\0'
        };
    }

    private static IReadOnlyList<string> WrapText(UiContext ui, string text, int maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        // Prefer wrapping on path separators for readability.
        var tokens = text
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.None);

        var lines = new List<string>();
        var current = "";

        foreach (var token in tokens)
        {
            var piece = (current.Length == 0 ? token : current + "/" + token);
            if (ui.Measure(piece).X <= maxWidth)
            {
                current = piece;
                continue;
            }

            if (!string.IsNullOrEmpty(current))
            {
                lines.Add(current);
                current = token;
                continue;
            }

            // Single segment is too long; hard-wrap by character count.
            var hard = token;
            while (hard.Length > 0)
            {
                var take = Math.Min(hard.Length, 32);
                var part = hard[..take];
                while (take > 1 && ui.Measure(part).X > maxWidth)
                {
                    take--;
                    part = hard[..take];
                }
                lines.Add(part);
                hard = hard[take..];
            }
            current = "";
        }

        if (!string.IsNullOrEmpty(current))
            lines.Add(current);

        // Convert back to Windows separators for display.
        for (var i = 0; i < lines.Count; i++)
            lines[i] = lines[i].Replace('/', '\\');

        return lines;
    }

    private static List<string> WrapTextParagraphs(UiContext ui, string text, int maxWidth)
    {
        // Word-wrap with explicit newlines preserved.
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
            return result;

        var rawLines = text.Replace("\r\n", "\n").Split('\n');
        foreach (var raw in rawLines)
        {
            var line = raw ?? string.Empty;
            if (line.Length == 0)
            {
                result.Add(string.Empty);
                continue;
            }

            // Keep a small amount of indentation if present.
            var indentCount = 0;
            while (indentCount < line.Length && line[indentCount] == ' ')
                indentCount++;
            var indent = indentCount > 0 ? new string(' ', Math.Min(indentCount, 8)) : string.Empty;

            var words = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                result.Add(string.Empty);
                continue;
            }

            var current = indent;
            foreach (var word in words)
            {
                var candidate = current.Length == indent.Length ? (current + word) : (current + " " + word);
                if (ui.Measure(candidate).X <= maxWidth)
                {
                    current = candidate;
                    continue;
                }

                if (current.Length > indent.Length)
                {
                    result.Add(current);
                    current = indent + word;
                    continue;
                }

                // Hard wrap a single long word.
                var remaining = word;
                while (remaining.Length > 0)
                {
                    var take = Math.Min(remaining.Length, 64);
                    var part = remaining[..take];
                    while (take > 1 && ui.Measure(indent + part).X > maxWidth)
                    {
                        take--;
                        part = remaining[..take];
                    }
                    result.Add(indent + part);
                    remaining = remaining[take..];
                }
                current = indent;
            }

            if (current.Length > 0)
                result.Add(current);
        }

        return result;
    }
}
