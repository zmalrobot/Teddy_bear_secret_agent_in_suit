using System.Collections.Generic;
using BlipBlopClone.Core;
using Common.Player;

namespace BlipBlopClone.Core.Player;

public sealed class PlayerProgress
{
    public int LifePoints { get; set; } = 5;

    public int Lives { get; set; } = 5;

    public GameSettings? Settings { get; set; }

    public List<PlayerLevelProgress> Levels { get; set; } = new();

    public List<PlayerGunConfig> Guns { get; set; } = new();
}
