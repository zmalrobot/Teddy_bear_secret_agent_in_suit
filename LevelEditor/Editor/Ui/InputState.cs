using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace KillTheBrainrot.LevelEditor.Editor.Ui;

public sealed class InputState
{
    private MouseState _prevMouse;
    private MouseState _mouse;
    private KeyboardState _prevKeyboard;
    private KeyboardState _keyboard;

    public void Update()
    {
        _prevMouse = _mouse;
        _mouse = Mouse.GetState();

        _prevKeyboard = _keyboard;
        _keyboard = Keyboard.GetState();
    }

    public Point MousePosition => _mouse.Position;
    public int ScrollWheelValue => _mouse.ScrollWheelValue;
    public int ScrollWheelDelta => _mouse.ScrollWheelValue - _prevMouse.ScrollWheelValue;

    public bool LeftDown => _mouse.LeftButton == ButtonState.Pressed;
    public bool LeftPressed => _mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released;
    public bool LeftReleased => _mouse.LeftButton == ButtonState.Released && _prevMouse.LeftButton == ButtonState.Pressed;

    public bool RightDown => _mouse.RightButton == ButtonState.Pressed;
    public bool RightPressed => _mouse.RightButton == ButtonState.Pressed && _prevMouse.RightButton == ButtonState.Released;

    public bool MiddleDown => _mouse.MiddleButton == ButtonState.Pressed;
    public bool MiddlePressed => _mouse.MiddleButton == ButtonState.Pressed && _prevMouse.MiddleButton == ButtonState.Released;

    public bool IsKeyDown(Keys key) => _keyboard.IsKeyDown(key);
    public bool IsKeyPressed(Keys key) => _keyboard.IsKeyDown(key) && !_prevKeyboard.IsKeyDown(key);

    public bool Ctrl => _keyboard.IsKeyDown(Keys.LeftControl) || _keyboard.IsKeyDown(Keys.RightControl);
    public bool Shift => _keyboard.IsKeyDown(Keys.LeftShift) || _keyboard.IsKeyDown(Keys.RightShift);

    public bool IsMouseOver(Rectangle rect) => rect.Contains(_mouse.Position);

    public Vector2 MousePositionVector2() => new Vector2(_mouse.X, _mouse.Y);
}
