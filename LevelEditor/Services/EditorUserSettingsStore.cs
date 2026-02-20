using System.Text.Json;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorUserSettings
{
    public string? ContentRoot { get; set; }
}

public sealed class EditorUserSettingsStore
{
    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = null
    };

    public string SettingsFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(root, "KillTheBrainrot", "LevelEditor", "settings.json");
        }
    }

    public EditorUserSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
                return new EditorUserSettings();

            var json = File.ReadAllText(SettingsFilePath);
            return JsonSerializer.Deserialize<EditorUserSettings>(json, _options) ?? new EditorUserSettings();
        }
        catch
        {
            return new EditorUserSettings();
        }
    }

    public void Save(EditorUserSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath) ?? ".");
        var json = JsonSerializer.Serialize(settings, _options);
        File.WriteAllText(SettingsFilePath, json);
    }
}
