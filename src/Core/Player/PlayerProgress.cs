using System.Collections.Generic;

namespace BlipBlopClone.Core.Player;

public sealed class PlayerProgress
{
    public int LifePoints { get; set; } = 5;

    public int Lives { get; set; } = 5;

    public List<PlayerLevelProgress> Levels { get; set; } = new();
}

public sealed class PlayerLevelProgress
{
    public int LevelOrder { get; set; }

    // NOTE: These names intentionally match the existing JSON naming/spelling.
    public bool LevelAvaiable { get; set; }

    public bool LevelCurrent { get; set; }
}
