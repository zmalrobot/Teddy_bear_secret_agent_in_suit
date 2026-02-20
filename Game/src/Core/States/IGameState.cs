using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.States;

public interface IGameState
{
    void OnEnter();
    void OnExit();
    void Update(GameTime gameTime);
    void Draw(GameTime gameTime);
}
