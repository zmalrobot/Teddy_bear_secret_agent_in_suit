using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core.States;

/// <summary>
/// Stack-based state machine so pause overlays can sit above gameplay.
/// </summary>
public sealed class GameStateManager
{
    private readonly Stack<IGameState> _states = new();

    public void Push(IGameState state)
    {
        state.OnEnter();
        _states.Push(state);
    }

    public void Pop()
    {
        if (_states.Count == 0)
        {
            return;
        }

        var state = _states.Pop();
        state.OnExit();
    }

    public void Change(IGameState state)
    {
        Pop();
        Push(state);
    }

    public IGameState? Peek()
    {
        return _states.Count > 0 ? _states.Peek() : null;
    }

    public void Update(GameTime gameTime)
    {
        if (_states.Count == 0)
        {
            return;
        }

        _states.Peek().Update(gameTime);
    }

    public void Draw(GameTime gameTime)
    {
        if (_states.Count == 0)
        {
            return;
        }

        var states = _states.ToArray();
        for (var i = states.Length - 1; i >= 0; i--)
        {
            states[i].Draw(gameTime);
        }
    }
}
