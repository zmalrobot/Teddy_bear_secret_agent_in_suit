using Microsoft.Xna.Framework;

namespace BlipBlopClone.Core;

public enum WindowMode
{
    Windowed = 0,
    Fullscreen = 1,
    FullscreenWindow = 2
}

public sealed class GameSettings
{
    public Point Resolution { get; set; } = new(1280, 720);

    public WindowMode WindowMode { get; set; } = WindowMode.Windowed;

    /// <summary>
    /// Index into GraphicsAdapter.Adapters. Some platforms may only expose 1 adapter.
    /// </summary>
    public int PreferredAdapterIndex { get; set; } = 0;

    public bool AudioEnabled { get; set; } = true;

    public bool ShowFps { get; set; } = false;
}
