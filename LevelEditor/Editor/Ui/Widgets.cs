using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KillTheBrainrot.LevelEditor.Editor.Ui;

public static class Widgets
{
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

    public static bool Checkbox(SpriteBatch sb, UiContext ui, Rectangle rect, string label, bool value)
    {
        var box = new Rectangle(rect.X, rect.Y + 2, 18, 18);
        var hovered = ui.Input.IsMouseOver(box) || ui.Input.IsMouseOver(rect);

        ui.Primitives.FillRect(sb, box, hovered ? new Color(60, 60, 66) : new Color(44, 44, 50));
        ui.Primitives.DrawRect(sb, box, new Color(90, 90, 98));

        if (value)
        {
            ui.Primitives.FillRect(sb, new Rectangle(box.X + 4, box.Y + 4, box.Width - 8, box.Height - 8), new Color(190, 190, 210));
        }

        sb.DrawString(ui.Font, label, new Vector2(rect.X + 24, rect.Y), new Color(220, 220, 220));

        if (ui.Input.LeftPressed && hovered)
            return !value;

        return value;
    }

    public static bool TextBox(SpriteBatch sb, UiContext ui, Rectangle rect, ref string text, out bool committed)
    {
        committed = false;
        var hovered = ui.Input.IsMouseOver(rect);
        var focused = ui.FocusedControl is Rectangle r && r.Equals(rect);

        var bg = focused ? new Color(55, 55, 62) : (hovered ? new Color(50, 50, 56) : new Color(42, 42, 48));
        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, focused ? new Color(150, 150, 170) : new Color(90, 90, 98));

        if (ui.Input.LeftPressed && hovered)
            ui.FocusedControl = rect;

        // Basic keyboard input while focused.
        if (focused)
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
        if (focused && (DateTime.UtcNow.Millisecond / 500) % 2 == 0)
            drawText += "|";

        sb.DrawString(ui.Font, drawText, new Vector2(rect.X + 6, rect.Y + 4), new Color(230, 230, 230));
        return focused;
    }

    public static int ListBox(SpriteBatch sb, UiContext ui, Rectangle rect, IReadOnlyList<string> items, int selectedIndex, ref int scroll, int itemHeight = 22)
    {
        ui.Primitives.FillRect(sb, rect, new Color(34, 34, 38));
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        if (ui.Input.ScrollWheelDelta != 0 && ui.Input.IsMouseOver(rect))
        {
            scroll -= Math.Sign(ui.Input.ScrollWheelDelta) * itemHeight * 2;
        }

        scroll = Math.Clamp(scroll, 0, Math.Max(0, items.Count * itemHeight - rect.Height));

        var startIndex = scroll / itemHeight;
        var y = rect.Y - (scroll % itemHeight);

        for (var i = startIndex; i < items.Count && y < rect.Bottom; i++)
        {
            var itemRect = new Rectangle(rect.X + 1, y, rect.Width - 2, itemHeight);
            var hovered = ui.Input.IsMouseOver(itemRect);
            var selected = i == selectedIndex;

            if (selected)
                ui.Primitives.FillRect(sb, itemRect, new Color(70, 70, 78));
            else if (hovered)
                ui.Primitives.FillRect(sb, itemRect, new Color(50, 50, 56));

            sb.DrawString(ui.Font, items[i], new Vector2(itemRect.X + 6, itemRect.Y + 3), new Color(230, 230, 230));

            if (ui.Input.LeftPressed && hovered)
                selectedIndex = i;

            y += itemHeight;
        }

        return selectedIndex;
    }

    public static bool Dropdown(SpriteBatch sb, UiContext ui, Rectangle rect, IReadOnlyList<string> items, ref int selectedIndex, ref bool open, ref int scroll, int maxVisible = 10)
    {
        var changed = false;
        var hovered = ui.Input.IsMouseOver(rect);
        ui.Primitives.FillRect(sb, rect, hovered ? new Color(50, 50, 56) : new Color(42, 42, 48));
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98));

        var label = items.Count > 0 && selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : "(none)";
        sb.DrawString(ui.Font, label, new Vector2(rect.X + 6, rect.Y + 4), new Color(230, 230, 230));

        // Toggle open.
        if (ui.Input.LeftPressed && hovered)
        {
            open = !open;
            ui.FocusedControl = rect;
        }

        if (open)
        {
            var itemHeight = 22;
            var visible = Math.Min(maxVisible, items.Count);
            var listRect = new Rectangle(rect.X, rect.Bottom + 2, rect.Width, visible * itemHeight + 2);

            if (ui.Input.ScrollWheelDelta != 0 && ui.Input.IsMouseOver(listRect))
                scroll -= Math.Sign(ui.Input.ScrollWheelDelta) * itemHeight * 2;

            scroll = Math.Clamp(scroll, 0, Math.Max(0, items.Count * itemHeight - (visible * itemHeight)));
            var firstIndex = scroll / itemHeight;

            ui.Primitives.FillRect(sb, listRect, new Color(34, 34, 38));
            ui.Primitives.DrawRect(sb, listRect, new Color(90, 90, 98));

            var y = listRect.Y + 1;
            for (var i = 0; i < visible; i++)
            {
                var idx = firstIndex + i;
                if (idx >= items.Count)
                    break;
                var r = new Rectangle(listRect.X + 1, y, listRect.Width - 2, itemHeight);
                var over = ui.Input.IsMouseOver(r);

                if (idx == selectedIndex)
                    ui.Primitives.FillRect(sb, r, new Color(70, 70, 78));
                else if (over)
                    ui.Primitives.FillRect(sb, r, new Color(50, 50, 56));

                sb.DrawString(ui.Font, items[idx], new Vector2(r.X + 6, r.Y + 3), new Color(230, 230, 230));

                if (ui.Input.LeftPressed && over)
                {
                    selectedIndex = idx;
                    open = false;
                    changed = true;
                }

                y += itemHeight;
            }

            // Click outside closes.
            if (ui.Input.LeftPressed && !rect.Contains(ui.Input.MousePosition) && !listRect.Contains(ui.Input.MousePosition))
                open = false;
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
            Keys.OemQuestion => shift ? '?' : '/',
            Keys.OemSemicolon => shift ? ':' : ';',
            Keys.OemQuotes => shift ? '"' : '\'',
            Keys.OemOpenBrackets => shift ? '{' : '[',
            Keys.OemCloseBrackets => shift ? '}' : ']',
            Keys.Space => ' ',
            _ => '\0'
        };
    }
}
