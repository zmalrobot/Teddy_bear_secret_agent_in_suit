using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.Input;

public interface IInputService
{
    void Update();
    Vector2 ReadMovement();
    bool IsRunHeld();
    bool IsJumpPressed();
    bool IsFireDown();
    bool IsFirePressed();
    bool IsPausePressed();
    bool IsMenuUpPressed();
    bool IsMenuDownPressed();
    bool IsMenuLeftPressed();
    bool IsMenuRightPressed();
    bool IsMenuSelectPressed();
    bool IsMenuBackPressed();
}
