using System.Collections.Generic;
using Microsoft.Xna.Framework;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Core.States;

/// <summary>
/// Stack-based state machine so pause overlays can sit above gameplay.
/// </summary>
public sealed class GameStateManager
{
    private readonly Stack<IGameState> _states = new();

    public void Push(IGameState state)
    {
        var stateName = state.GetType().Name;
        StructuredLog.Info("State", nameof(GameStateManager), nameof(Push), "Push state", new { state = stateName, stackDepthBefore = _states.Count });

        StructuredLog.SetScene(stateName);

        using var _ = StructuredLog.Measure("State", nameof(GameStateManager), nameof(Push), "OnEnter", new { state = stateName });
        try
        {
            state.OnEnter();
        }
        catch (System.Exception ex)
        {
            StructuredLog.Error("State", nameof(GameStateManager), nameof(Push), "State OnEnter threw", ex, new { state = stateName });
            throw;
        }

        _states.Push(state);
        StructuredLog.Info("State", nameof(GameStateManager), nameof(Push), "Push complete", new { state = stateName, stackDepthAfter = _states.Count });
    }

    public void Pop()
    {
        if (_states.Count == 0)
        {
            return;
        }

        var state = _states.Pop();
        var stateName = state.GetType().Name;
        StructuredLog.Info("State", nameof(GameStateManager), nameof(Pop), "Pop state", new { state = stateName, stackDepthAfterPop = _states.Count });

        using var _ = StructuredLog.Measure("State", nameof(GameStateManager), nameof(Pop), "OnExit", new { state = stateName });
        try
        {
            state.OnExit();
        }
        catch (System.Exception ex)
        {
            StructuredLog.Error("State", nameof(GameStateManager), nameof(Pop), "State OnExit threw", ex, new { state = stateName });
            throw;
        }

        var top = Peek()?.GetType().Name;
        StructuredLog.SetScene(top);
    }

    public void Change(IGameState state)
    {
        var stateName = state.GetType().Name;
        StructuredLog.Info("State", nameof(GameStateManager), nameof(Change), "Change state", new { to = stateName, stackDepthBefore = _states.Count });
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

        var state = _states.Peek();
        var stateName = state.GetType().Name;
        StructuredLog.SetScene(stateName);
        try
        {
            state.Update(gameTime);
        }
        catch (System.Exception ex)
        {
            StructuredLog.Error("State", nameof(GameStateManager), nameof(Update), "State Update threw", ex, new
            {
                state = stateName,
                dtMs = gameTime.ElapsedGameTime.TotalMilliseconds,
                stackDepth = _states.Count
            });
            throw;
        }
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
            try
            {
                states[i].Draw(gameTime);
            }
            catch (System.Exception ex)
            {
                StructuredLog.Error("State", nameof(GameStateManager), nameof(Draw), "State Draw threw", ex, new
                {
                    state = states[i].GetType().Name,
                    index = i,
                    stackDepth = states.Length
                });
                throw;
            }
        }
    }
}
