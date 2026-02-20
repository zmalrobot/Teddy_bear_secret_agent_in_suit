namespace KillTheBrainrot.LevelEditor.Services;

public sealed class LevelDiscoveryService
{
    private readonly EditorPaths _paths;

    public LevelDiscoveryService(EditorPaths paths)
    {
        _paths = paths;
    }

    public IReadOnlyList<string> DiscoverLevelKeys()
    {
        if (!Directory.Exists(_paths.LevelsRoot))
            return Array.Empty<string>();

        var keys = Directory.EnumerateFiles(_paths.LevelsRoot, "*.json", SearchOption.TopDirectoryOnly)
            .Select(p => Path.GetFileNameWithoutExtension(p) ?? string.Empty)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .OrderBy(NaturalSortKey)
            .ToList();

        return keys;
    }

    private static string NaturalSortKey(string key)
    {
        // Optimized for BattlegroundXX style keys.
        var digits = new string(key.SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
        if (int.TryParse(digits, out var n))
            return key[..Math.Min(key.Length, key.Length - digits.Length)] + n.ToString("D8");

        return key;
    }
}
