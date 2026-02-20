using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core;

public enum WindowMode
{
    Windowed = 0,
    Fullscreen = 1,
    FullscreenWindow = 2
}

public enum PlayerCharacter
{
    Biker = 0,
    Punk = 1,
    Cyborg = 2
}

public enum RendererBackend
{
    Software = 0,
    OpenGL = 1,
    DirectX = 2
}

public sealed class GameSettings
{
    public RendererBackend Renderer { get; set; } = RendererBackend.OpenGL;

    public bool VSync { get; set; } = true;

    /// <summary>
    /// 0 means "uncapped" (subject to vsync/driver). Otherwise caps to the given FPS.
    /// </summary>
    public int MaxFramerate { get; set; } = 60;

    public PlayerCharacter PlayerCharacter { get; set; } = PlayerCharacter.Biker;

    /// <summary>
    /// Selected gun file name (e.g. "1_1.png") from Content/Player/Guns.
    /// Empty means "use default".
    /// </summary>
    public string PlayerGun { get; set; } = string.Empty;

    public string Locale { get; set; } = "en_EN";

    public Point Resolution { get; set; } = new(1280, 720);

    public WindowMode WindowMode { get; set; } = WindowMode.Windowed;

    /// <summary>
    /// Index into GraphicsAdapter.Adapters. Some platforms may only expose 1 adapter.
    /// </summary>
    public int PreferredAdapterIndex { get; set; } = 0;

    public bool AudioEnabled { get; set; } = true;

    /// <summary>
    /// Master volume applied to all audio (0..1).
    /// </summary>
    public float MasterVolume { get; set; } = 1f;

    /// <summary>
    /// Music-specific multiplier (0..1). Effective music volume is MasterVolume * MusicVolume.
    /// </summary>
    public float MusicVolume { get; set; } = 1f;

    public bool ShowFps { get; set; } = false;
}
