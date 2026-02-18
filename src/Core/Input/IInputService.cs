using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.Input;

public interface IInputService
{
    void Update();
    Vector2 ReadMovement();
    bool IsJumpPressed();
    bool IsFireDown();
    bool IsFirePressed();
    bool IsPausePressed();
}
