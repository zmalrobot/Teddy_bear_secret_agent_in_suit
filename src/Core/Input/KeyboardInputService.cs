using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BlipBlopClone.Core.Input;

/// <summary>
/// Concrete keyboard/gamepad adapter. Keeping this isolated lets us unit test gameplay without MonoGame input types.
/// </summary>
public sealed class KeyboardInputService : IInputService
{
    private KeyboardState _currentKeyboard;
    private KeyboardState _previousKeyboard;

    public void Update()
    {
        _previousKeyboard = _currentKeyboard;
        _currentKeyboard = Keyboard.GetState();
    }

    public Vector2 ReadMovement()
    {
        var direction = Vector2.Zero;

        if (_currentKeyboard.IsKeyDown(Keys.Left) || _currentKeyboard.IsKeyDown(Keys.A))
        {
            direction.X -= 1f;
        }

        if (_currentKeyboard.IsKeyDown(Keys.Right) || _currentKeyboard.IsKeyDown(Keys.D))
        {
            direction.X += 1f;
        }

        return direction;
    }

    public bool IsRunHeld() => IsKeyDown(Keys.LeftShift) || IsKeyDown(Keys.RightShift);

    public bool IsJumpPressed() => IsNewKeyPress(Keys.W) || IsNewKeyPress(Keys.Up);

    public bool IsFireDown() => IsKeyDown(Keys.Space) || IsKeyDown(Keys.LeftControl) || IsKeyDown(Keys.Z) || IsKeyDown(Keys.LeftAlt);

    public bool IsFirePressed() => IsNewKeyPress(Keys.Space) || IsNewKeyPress(Keys.LeftControl) || IsNewKeyPress(Keys.Z) || IsNewKeyPress(Keys.LeftAlt);

    public bool IsPausePressed() => IsNewKeyPress(Keys.Escape);

    public bool IsMenuUpPressed() => IsNewKeyPress(Keys.Up) || IsNewKeyPress(Keys.W);

    public bool IsMenuDownPressed() => IsNewKeyPress(Keys.Down) || IsNewKeyPress(Keys.S);

    public bool IsMenuLeftPressed() => IsNewKeyPress(Keys.Left) || IsNewKeyPress(Keys.A);

    public bool IsMenuRightPressed() => IsNewKeyPress(Keys.Right) || IsNewKeyPress(Keys.D);

    public bool IsMenuSelectPressed() => IsNewKeyPress(Keys.Enter) || IsNewKeyPress(Keys.Space) || IsFirePressed();

    public bool IsMenuBackPressed() => IsNewKeyPress(Keys.Escape);

    private bool IsKeyDown(Keys key) => _currentKeyboard.IsKeyDown(key);

    private bool IsNewKeyPress(Keys key) => _currentKeyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);
}
