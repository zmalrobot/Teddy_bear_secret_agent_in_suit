namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorPaths
{
    public EditorPaths(string? contentRoot = null)
    {
        if (string.IsNullOrWhiteSpace(contentRoot))
        {
            ContentRoot = Path.Combine(AppContext.BaseDirectory, "Content");
        }
        else
        {
            // Allow relative paths; resolve against the editor executable folder.
            ContentRoot = Path.GetFullPath(contentRoot, AppContext.BaseDirectory);
        }

        LevelsRoot = Path.Combine(ContentRoot, "Levels");
        BackgroundsRoot = Path.Combine(ContentRoot, "Backgrounds");
    }

    public string ContentRoot { get; }
    public string LevelsRoot { get; }
    public string BackgroundsRoot { get; }

    public string GetLevelJsonPath(string levelKey) => Path.Combine(LevelsRoot, levelKey + ".json");
    public string GetLevelAssetsRoot(string levelKey) => Path.Combine(BackgroundsRoot, levelKey);
}
