using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorLocalizationService
{
    private sealed class TranslationFile
    {
        // NOTE: Spelling kept for backwards compat with existing JSON schema.
        public bool DefalutLanguage { get; set; }

        public bool CurrentLanguage { get; set; }

        public string LanguageName { get; set; } = string.Empty;

        public Dictionary<string, string> Strings { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);

    public string Locale { get; private set; } = "en_EN";

    public string LanguageName { get; private set; } = "English";

    public int Revision { get; private set; }

    public void LoadFromContentRoot(string contentRoot)
    {
        Revision++;

        if (string.IsNullOrWhiteSpace(contentRoot))
        {
            ResetToDefaults();
            return;
        }

        var translationsRoot = Path.Combine(contentRoot, "Translations");
        if (!Directory.Exists(translationsRoot))
        {
            ResetToDefaults();
            return;
        }

        var files = Array.Empty<string>();
        try
        {
            files = Directory.GetFiles(translationsRoot, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            ResetToDefaults();
            return;
        }

        if (files.Length == 0)
        {
            ResetToDefaults();
            return;
        }

        TranslationFile? current = null;
        string? currentLocale = null;

        TranslationFile? def = null;
        string? defLocale = null;

        TranslationFile? enEn = null;

        foreach (var file in files)
        {
            TranslationFile? t;
            try
            {
                var json = File.ReadAllText(file);
                t = JsonSerializer.Deserialize<TranslationFile>(json, JsonOptions);
            }
            catch
            {
                continue;
            }

            if (t == null)
                continue;

            t.Strings ??= new(StringComparer.OrdinalIgnoreCase);

            var locale = Path.GetFileNameWithoutExtension(file) ?? string.Empty;
            if (locale.Equals("en_EN", StringComparison.OrdinalIgnoreCase))
                enEn = t;

            if (t.CurrentLanguage && current == null)
            {
                current = t;
                currentLocale = locale;
            }

            if (t.DefalutLanguage && def == null)
            {
                def = t;
                defLocale = locale;
            }
        }

        var chosen = current ?? def ?? enEn;
        var chosenLocale = current != null ? currentLocale : (def != null ? defLocale : "en_EN");

        if (chosen == null)
        {
            ResetToDefaults();
            return;
        }

        Locale = string.IsNullOrWhiteSpace(chosenLocale) ? "en_EN" : chosenLocale!;
        LanguageName = string.IsNullOrWhiteSpace(chosen.LanguageName) ? Locale : chosen.LanguageName;
        _strings = new Dictionary<string, string>(chosen.Strings ?? new(), StringComparer.OrdinalIgnoreCase);
    }

    public string T(string key, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        return _strings.TryGetValue(key, out var value)
            ? value
            : (fallback ?? key);
    }

    public string F(string key, params object[] args)
    {
        var format = T(key, key);
        try
        {
            return string.Format(format, args);
        }
        catch
        {
            return format;
        }
    }

    public string F(string key, string fallbackFormat, params object[] args)
    {
        var format = T(key, fallbackFormat);
        try
        {
            return string.Format(format, args);
        }
        catch
        {
            return format;
        }
    }

    private void ResetToDefaults()
    {
        _strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Locale = "en_EN";
        LanguageName = "English";
    }
}
