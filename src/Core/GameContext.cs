using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Core.Camera;
using BlipBlopClone.Core.Input;
using BlipBlopClone.Domain.Systems;
using BlipBlopClone.Services.Audio;

namespace BlipBlopClone.Core;

/// <summary>
/// Centralized dependency bucket shared across states to keep MonoGame plumbing isolated.
/// </summary>
public sealed class GameContext
{
    public GameContext(
        ContentManager content,
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        IInputService inputService,
        Camera2D camera,
        CollisionSystem collisionSystem,
        AnimationSystem animationSystem,
        SoundManager soundManager,
        System.Action exitGame)
    {
        Content = content;
        GraphicsDevice = graphicsDevice;
        SpriteBatch = spriteBatch;
        InputService = inputService;
        Camera = camera;
        CollisionSystem = collisionSystem;
        AnimationSystem = animationSystem;
        SoundManager = soundManager;
        ExitGame = exitGame;
    }

    public ContentManager Content { get; }
    public GraphicsDevice GraphicsDevice { get; }
    public SpriteBatch SpriteBatch { get; }
    public IInputService InputService { get; }
    public Camera2D Camera { get; }
    public CollisionSystem CollisionSystem { get; }
    public AnimationSystem AnimationSystem { get; }
    public SoundManager SoundManager { get; }
    public System.Action ExitGame { get; }
}
