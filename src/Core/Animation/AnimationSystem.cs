using System.Collections.Generic;
using Microsoft.Xna.Framework;
using BlipBlopClone.Domain.Entities;

namespace BlipBlopClone.Core.Animation;

/// <summary>
/// Batched animator update keeps per-entity code simpler and enables pausing all animations with one gate.
/// </summary>
public sealed class AnimationSystem
{
    public void Update(IEnumerable<Entity> entities, GameTime gameTime)
    {
        foreach (var entity in entities)
        {
            entity.Animator?.Update(gameTime);
        }
    }
}
