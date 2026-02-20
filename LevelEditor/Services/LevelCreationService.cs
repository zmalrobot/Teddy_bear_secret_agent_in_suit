using KillTheBrainrot.LevelEditor.Models;
using KillTheBrainrot.LevelEditor.Serialization;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class LevelCreationService
{
    private readonly EditorPaths _paths;
    private readonly LevelJsonSerializer _serializer;

    public LevelCreationService(EditorPaths paths, LevelJsonSerializer serializer)
    {
        _paths = paths;
        _serializer = serializer;
    }

    public string CreateNextBattlegroundLevel()
    {
        Directory.CreateDirectory(_paths.LevelsRoot);
        Directory.CreateDirectory(_paths.BackgroundsRoot);

        var existing = Directory.EnumerateFiles(_paths.LevelsRoot, "Battleground*.json", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToList()!;

        var max = 0;
        foreach (var key in existing)
        {
            if (!TryParseBattlegroundNumber(key!, out var n))
                continue;
            max = Math.Max(max, n);
        }

        var next = max + 1;
        var levelKey = $"Battleground{next:00}";

        // Folder structure: Content/Backgrounds/{LevelName}/(Background|Objects|Tiles)
        var levelAssetsRoot = _paths.GetLevelAssetsRoot(levelKey);
        Directory.CreateDirectory(levelAssetsRoot);
        Directory.CreateDirectory(Path.Combine(levelAssetsRoot, "Background"));
        Directory.CreateDirectory(Path.Combine(levelAssetsRoot, "Objects"));
        Directory.CreateDirectory(Path.Combine(levelAssetsRoot, "Tiles"));

        // JSON: Content/Levels/{LevelName}.json
        var level = new LevelModel
        {
            LevelOrder = next,
            LevelName = $"Battleground {next:00}",
            LevelBackground = $"Backgrounds/{levelKey}/Background",
            LevelMusic = $"Music/{levelKey}.wav"
        };

        var jsonPath = _paths.GetLevelJsonPath(levelKey);
        _serializer.SaveToFile(level, jsonPath);

        return levelKey;
    }

    private static bool TryParseBattlegroundNumber(string key, out int number)
    {
        number = 0;
        if (!key.StartsWith("Battleground", StringComparison.OrdinalIgnoreCase))
            return false;

        var suffix = key["Battleground".Length..];
        return int.TryParse(suffix, out number);
    }
}
