using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.Camera;
using BlipBlopClone.Core.Input;
using BlipBlopClone.Core.States;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Domain.Systems;
using BlipBlopClone.Presentation.States;
using BlipBlopClone.Services.Audio;

namespace BlipBlopClone;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly GameStateManager _stateManager;
    private readonly IInputService _inputService;
    private readonly CollisionSystem _collisionSystem;
    private readonly AnimationSystem _animationSystem;
    private readonly SoundManager _soundManager;

    private SpriteBatch? _spriteBatch;
    private Camera2D? _camera;
    private GameContext? _context;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720
        };

        Content.RootDirectory = "Content";
        IsMouseVisible = true;

        _stateManager = new GameStateManager();
        _inputService = new KeyboardInputService();
        _collisionSystem = new CollisionSystem();
        _animationSystem = new AnimationSystem();
        _soundManager = new SoundManager();
    }

    protected override void Initialize()
    {
        base.Initialize();
        Window.Title = "Kill the brainrot";
        _camera = new Camera2D(GraphicsDevice.Viewport);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _camera ??= new Camera2D(GraphicsDevice.Viewport);
        _context = new GameContext(Content, GraphicsDevice, _spriteBatch, _inputService, _camera, _collisionSystem, _animationSystem, _soundManager, Exit);
        _stateManager.Push(new IntroMenuState(_context, _stateManager));
    }

    protected override void Update(GameTime gameTime)
    {
        _inputService.Update();

        if (_inputService.IsPausePressed())
        {
            if (_stateManager.Peek() is not PauseState)
            {
                _stateManager.Push(new PauseState(_context!, _stateManager));
            }
        }

        _stateManager.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        _stateManager.Draw(gameTime);
        base.Draw(gameTime);
    }
}
