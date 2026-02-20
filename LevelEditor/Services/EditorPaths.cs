namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorPaths
{
    public EditorPaths(string? contentRoot = null)
    {
        ContentRoot = contentRoot ?? Path.Combine(AppContext.BaseDirectory, "Content");
        LevelsRoot = Path.Combine(ContentRoot, "Levels");
        BackgroundsRoot = Path.Combine(ContentRoot, "Backgrounds");
    }

    public string ContentRoot { get; }
    public string LevelsRoot { get; }
    public string BackgroundsRoot { get; }

    public string GetLevelJsonPath(string levelKey) => Path.Combine(LevelsRoot, levelKey + ".json");
    public string GetLevelAssetsRoot(string levelKey) => Path.Combine(BackgroundsRoot, levelKey);
}
