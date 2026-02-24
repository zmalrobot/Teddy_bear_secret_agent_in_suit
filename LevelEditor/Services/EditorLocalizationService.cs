using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KillTheBrainrot.LevelEditor.Services;

public sealed class EditorLocalizationService
{
    public sealed record TranslationInfo(
        string Locale,
        string Iso2,
        string LanguageName,
        bool IsCurrent,
        bool IsDefault,
        string SourceFilePath);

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

    private string? _translationsRoot;

    private readonly List<TranslationInfo> _available = new();

    private readonly Dictionary<string, (TranslationFile File, string Path)> _loadedByLocale =
        new(StringComparer.OrdinalIgnoreCase);

    public string Locale { get; private set; } = "en_EN";

    public string Iso2 => GetIso2(Locale).ToUpperInvariant();

    public string LanguageName { get; private set; } = "English";

    public int Revision { get; private set; }

    public IReadOnlyList<TranslationInfo> AvailableTranslations => _available;

    public void LoadFromContentRoot(string contentRoot)
    {
        Revision++;

        _available.Clear();
        _loadedByLocale.Clear();
        _translationsRoot = null;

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

        _translationsRoot = translationsRoot;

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

            if (!string.IsNullOrWhiteSpace(locale))
            {
                var languageName = string.IsNullOrWhiteSpace(t.LanguageName) ? locale : t.LanguageName;
                _available.Add(
                    new TranslationInfo(
                        locale,
                        GetIso2(locale),
                        languageName,
                        t.CurrentLanguage,
                        t.DefalutLanguage,
                        file));
                _loadedByLocale[locale] = (t, file);
            }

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

        // Keep available list stable/predictable for UI.
        _available.Sort(static (a, b) =>
        {
            var isoCmp = string.Compare(a.Iso2, b.Iso2, StringComparison.OrdinalIgnoreCase);
            if (isoCmp != 0)
                return isoCmp;
            return string.Compare(a.Locale, b.Locale, StringComparison.OrdinalIgnoreCase);
        });
    }

    public bool CycleToNextLanguageByIso2()
    {
        if (_available.Count == 0)
            return false;

        var distinctIso2 = _available
            .Select(t => t.Iso2)
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(i => i, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (distinctIso2.Length == 0)
            return false;

        var currentIso2 = GetIso2(Locale);
        var currentIndex = Array.FindIndex(distinctIso2, i => string.Equals(i, currentIso2, StringComparison.OrdinalIgnoreCase));
        if (currentIndex < 0)
            currentIndex = 0;

        var nextIso2 = distinctIso2[(currentIndex + 1) % distinctIso2.Length];

        var candidateLocales = _available
            .Where(t => string.Equals(t.Iso2, nextIso2, StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.Locale, StringComparer.OrdinalIgnoreCase)
            .Select(t => t.Locale)
            .ToArray();

        if (candidateLocales.Length == 0)
            return false;

        // Prefer the locale marked default/current within that ISO2 group.
        var preferred = _available
            .Where(t => string.Equals(t.Iso2, nextIso2, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.IsCurrent)
            .ThenByDescending(t => t.IsDefault)
            .ThenBy(t => t.Locale, StringComparer.OrdinalIgnoreCase)
            .Select(t => t.Locale)
            .FirstOrDefault();

        var targetLocale = string.IsNullOrWhiteSpace(preferred) ? candidateLocales[0] : preferred;
        return TrySetCurrentLanguage(targetLocale) || TryLoadLocale(targetLocale);
    }

    public bool TrySetCurrentLanguage(string locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
            return false;

        if (string.IsNullOrWhiteSpace(_translationsRoot) || !Directory.Exists(_translationsRoot))
            return false;

        string[] files;
        try
        {
            files = Directory.GetFiles(_translationsRoot, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return false;
        }

        var allOk = true;
        foreach (var path in files)
        {
            try
            {
                var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
                if (node == null)
                {
                    allOk = false;
                    continue;
                }

                var fileLocale = Path.GetFileNameWithoutExtension(path);
                node["CurrentLanguage"] = string.Equals(fileLocale, locale, StringComparison.OrdinalIgnoreCase);

                var output = node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, output);
            }
            catch
            {
                allOk = false;
            }
        }

        // Reload so Locale/LanguageName/_strings match chosen locale.
        if (allOk)
        {
            TryLoadLocale(locale);
        }

        return allOk;
    }

    public bool TryLoadLocale(string locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
            return false;

        if (_loadedByLocale.TryGetValue(locale, out var cached))
        {
            Apply(cached.File, locale);
            return true;
        }

        if (string.IsNullOrWhiteSpace(_translationsRoot))
            return false;

        var path = Path.Combine(_translationsRoot, locale + ".json");
        if (!File.Exists(path))
            return false;

        try
        {
            var json = File.ReadAllText(path);
            var t = JsonSerializer.Deserialize<TranslationFile>(json, JsonOptions);
            if (t == null)
                return false;

            t.Strings ??= new(StringComparer.OrdinalIgnoreCase);
            _loadedByLocale[locale] = (t, path);
            Apply(t, locale);
            return true;
        }
        catch
        {
            return false;
        }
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

    private void Apply(TranslationFile t, string locale)
    {
        Revision++;
        Locale = string.IsNullOrWhiteSpace(locale) ? "en_EN" : locale;
        LanguageName = string.IsNullOrWhiteSpace(t.LanguageName) ? Locale : t.LanguageName;
        _strings = new Dictionary<string, string>(t.Strings ?? new(), StringComparer.OrdinalIgnoreCase);
    }

    private static string GetIso2(string locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
            return "en";

        var parts = locale.Split(new[] { '_', '-' }, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var iso = parts.Length > 0 ? parts[0] : locale;

        // Normalize to something ISO-2-like (letters only, 2 chars when possible).
        iso = new string(iso.Where(char.IsLetter).ToArray());
        if (iso.Length >= 2)
            return iso[..2].ToLowerInvariant();
        return iso.ToLowerInvariant();
    }
}
