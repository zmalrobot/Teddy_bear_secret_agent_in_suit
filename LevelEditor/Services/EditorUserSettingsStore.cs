using System.Text.Json;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorUserSettings
{
    public string? ContentRoot { get; set; }
}

public sealed class EditorUserSettingsStore
{
    private const string AppDataFolderName = "TeddyBearSecretAgentInSuit";
    private const string LegacyAppDataFolderName = "KillTheBrainrot";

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
            return Path.Combine(root, AppDataFolderName, "LevelEditor", "settings.json");
        }
    }

    private string LegacySettingsFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(root, LegacyAppDataFolderName, "LevelEditor", "settings.json");
        }
    }

    public EditorUserSettings Load()
    {
        try
        {
            var path = SettingsFilePath;
            if (!File.Exists(path) && File.Exists(LegacySettingsFilePath))
            {
                path = LegacySettingsFilePath;
            }

            if (!File.Exists(path))
            {
                return new EditorUserSettings();
            }

            var json = File.ReadAllText(path);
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
