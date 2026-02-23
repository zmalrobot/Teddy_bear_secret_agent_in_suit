namespace Common.Player;

public sealed class PlayerLevelProgress
{
    public int LevelOrder { get; set; }

    // NOTE: These names intentionally match the existing JSON naming/spelling.
    public bool LevelAvaiable { get; set; }

    public bool LevelCurrent { get; set; }
}
