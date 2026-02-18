using System.Collections.Generic;
using BlipBlopClone.Core;

namespace BlipBlopClone.Core.Player;

public sealed class PlayerProgress
{
    public int LifePoints { get; set; } = 5;

    public int Lives { get; set; } = 5;

    public GameSettings? Settings { get; set; }

    public List<PlayerLevelProgress> Levels { get; set; } = new();

    public List<PlayerGunConfig> Guns { get; set; } = new();
}

public sealed class PlayerGunConfig
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Path relative to the Content root (e.g. "Player/Guns/1_1.png").
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// Seconds between shots (e.g. 0.2 = 5 shots/sec).
    /// </summary>
    public float FireRate { get; set; } = 0.2f;

    public bool Enabled { get; set; } = true;
}

public sealed class PlayerLevelProgress
{
    public int LevelOrder { get; set; }

    // NOTE: These names intentionally match the existing JSON naming/spelling.
    public bool LevelAvaiable { get; set; }

    public bool LevelCurrent { get; set; }
}
