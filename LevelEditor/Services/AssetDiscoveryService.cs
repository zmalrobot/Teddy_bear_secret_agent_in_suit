namespace KillTheBrainrot.LevelEditor.Services;

public enum AssetKind
{
    Tile,
    Object,
    Background
}

public sealed record AssetItem(AssetKind Kind, string DisplayName, string RelativeTexturePath, string AbsoluteFilePath);

public sealed class AssetDiscoveryService
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp"];

    private readonly EditorPaths _paths;

    public AssetDiscoveryService(EditorPaths paths)
    {
        _paths = paths;
    }

    public (IReadOnlyList<AssetItem> Tiles, IReadOnlyList<AssetItem> Objects, IReadOnlyList<AssetItem> Backgrounds) DiscoverAssets(string levelKey)
    {
        var levelRoot = _paths.GetLevelAssetsRoot(levelKey);
        var tiles = DiscoverKind(levelRoot, "Tiles", AssetKind.Tile);
        var objects = DiscoverKind(levelRoot, "Objects", AssetKind.Object);
        var backgrounds = DiscoverBackgroundLayers(levelRoot);
        return (tiles, objects, backgrounds);
    }

    private static IReadOnlyList<AssetItem> DiscoverBackgroundLayers(string levelRoot)
    {
        var backgroundRoot = Path.Combine(levelRoot, "Background");
        if (!Directory.Exists(backgroundRoot))
            return Array.Empty<AssetItem>();

        // If Background/ has any images directly in it, use it.
        if (HasAnyImages(backgroundRoot))
            return DiscoverKindInDirectory(levelRoot, backgroundRoot, AssetKind.Background);

        // Otherwise, pick the first leaf directory (deterministic) that contains images.
        var leafs = new List<string>();
        CollectLeafsWithImages(backgroundRoot, leafs);
        if (leafs.Count == 0)
            return Array.Empty<AssetItem>();

        var chosen = leafs.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).First();
        return DiscoverKindInDirectory(levelRoot, chosen, AssetKind.Background);
    }

    private static bool HasAnyImages(string dir)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*.*", SearchOption.TopDirectoryOnly))
            {
                var ext = Path.GetExtension(file);
                if (ImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch
        {
            // ignore
        }

        return false;
    }

    private static void CollectLeafsWithImages(string dir, List<string> leafs)
    {
        string[] subDirs;
        try
        {
            subDirs = Directory.GetDirectories(dir);
        }
        catch
        {
            subDirs = Array.Empty<string>();
        }

        if (subDirs.Length == 0)
        {
            if (HasAnyImages(dir))
                leafs.Add(dir);
            return;
        }

        foreach (var sub in subDirs)
            CollectLeafsWithImages(sub, leafs);
    }

    private static IReadOnlyList<AssetItem> DiscoverKindInDirectory(string levelRoot, string absoluteDir, AssetKind kind)
    {
        var items = new List<AssetItem>();
        foreach (var file in Directory.EnumerateFiles(absoluteDir, "*.*", SearchOption.TopDirectoryOnly))
        {
            var ext = Path.GetExtension(file);
            if (!ImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                continue;

            var relFromLevelRoot = Path.GetRelativePath(levelRoot, file).Replace('\\', '/');
            var relNoExt = relFromLevelRoot[..^ext.Length];
            var display = Path.GetFileNameWithoutExtension(file);
            items.Add(new AssetItem(kind, display, relNoExt, file));
        }

        return items.OrderBy(i => i.RelativeTexturePath, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IReadOnlyList<AssetItem> DiscoverKind(string levelRoot, string subdir, AssetKind kind)
    {
        var root = Path.Combine(levelRoot, subdir);
        if (!Directory.Exists(root))
            return Array.Empty<AssetItem>();

        var items = new List<AssetItem>();
        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file);
            if (!ImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                continue;

            var relFromKindRoot = Path.GetRelativePath(levelRoot, file).Replace('\\', '/');
            var relNoExt = relFromKindRoot[..^ext.Length];

            var display = Path.GetFileNameWithoutExtension(file);
            items.Add(new AssetItem(kind, display, relNoExt, file));
        }

        return items.OrderBy(i => i.RelativeTexturePath, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
