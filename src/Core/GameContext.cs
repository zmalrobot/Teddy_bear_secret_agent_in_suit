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
        GraphicsDeviceManager graphics,
        GraphicsDevice graphicsDevice,
        GameWindow window,
        SpriteBatch spriteBatch,
        IInputService inputService,
        Camera2D camera,
        CollisionSystem collisionSystem,
        AnimationSystem animationSystem,
        SoundManager soundManager,
        System.Action exitGame,
        GameSettings settings)
    {
        Content = content;
        Graphics = graphics;
        GraphicsDevice = graphicsDevice;
        Window = window;
        SpriteBatch = spriteBatch;
        InputService = inputService;
        Camera = camera;
        CollisionSystem = collisionSystem;
        AnimationSystem = animationSystem;
        SoundManager = soundManager;
        ExitGame = exitGame;
        Settings = settings;
    }

    public ContentManager Content { get; }
    public GraphicsDeviceManager Graphics { get; }
    public GraphicsDevice GraphicsDevice { get; }
    public GameWindow Window { get; }
    public SpriteBatch SpriteBatch { get; }
    public IInputService InputService { get; }
    public Camera2D Camera { get; }
    public CollisionSystem CollisionSystem { get; }
    public AnimationSystem AnimationSystem { get; }
    public SoundManager SoundManager { get; }
    public System.Action ExitGame { get; }
    public GameSettings Settings { get; }
}
