using FontStashSharp;
using FontStashSharp.Interfaces;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace KillTheBrainrot.LevelEditor;

public sealed class LevelEditorGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private SpriteBatch? _spriteBatch;

    private readonly Editor.EditorApp _app;

    public LevelEditorGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1600,
            PreferredBackBufferHeight = 900,
            SynchronizeWithVerticalRetrace = true
        };

        IsMouseVisible = true;
        Window.AllowUserResizing = true;

        // We ship Content/ next to the executable; editor reads JSON and images from disk.
        Content.RootDirectory = "Content";

        _app = new Editor.EditorApp();
    }

    protected override void Initialize()
    {
        base.Initialize();
        BlipBlopClone.Services.Platform.WindowsNativeWindowIcon.TryApplyFromExe(Window);
        _app.Initialize(Window);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _app.LoadContent(GraphicsDevice, Content);

        BlipBlopClone.Services.Platform.WindowsNativeWindowIcon.TryApplyFromExe(Window);
    }

    protected override void Update(GameTime gameTime)
    {
        if (Keyboard.GetState().IsKeyDown(Keys.Escape))
        {
            Exit();
            return;
        }

        _app.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(18, 18, 20));

        if (_spriteBatch is null)
            return;

        _app.Draw(gameTime, _spriteBatch);
        base.Draw(gameTime);
    }
}
