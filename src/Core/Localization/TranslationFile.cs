using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BlipBlopClone.Core.Localization;

public sealed class TranslationFile
{
    // NOTE: The name is intentionally spelled to match the requested JSON schema.
    public bool DefalutLanguage { get; set; }

    public bool CurrentLanguage { get; set; }

    public string LanguageName { get; set; } = string.Empty;

    public Dictionary<string, string> Strings { get; set; } = new();

    [JsonIgnore]
    public string? Locale { get; set; }

    [JsonIgnore]
    public string? SourceFilePath { get; set; }
}
