using System;
using System.Collections.Generic;
using System.Linq;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Core.Localization;

public sealed class LocalizationService
{
    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);

    public string Locale { get; private set; } = "en_EN";
    public string LanguageName { get; private set; } = "English";

    public void LoadStartup()
    {
        using var _ = StructuredLog.Measure("Localization", nameof(LocalizationService), nameof(LoadStartup), "LoadStartup", new { currentLocale = Locale });
        var t = TranslationCatalog.LoadStartupTranslation();
        if (t == null)
        {
            _strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Locale = "en_EN";
            LanguageName = "English";
            StructuredLog.Warn("Localization", nameof(LocalizationService), nameof(LoadStartup), "No startup translation found; using defaults", new { locale = Locale, languageName = LanguageName });
            return;
        }

        Locale = string.IsNullOrWhiteSpace(t.Locale) ? "en_EN" : t.Locale;
        LanguageName = string.IsNullOrWhiteSpace(t.LanguageName) ? Locale : t.LanguageName;
        _strings = new Dictionary<string, string>(t.Strings ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);

        StructuredLog.Info("Localization", nameof(LocalizationService), nameof(LoadStartup), "Startup translation loaded", new
        {
            locale = Locale,
            languageName = LanguageName,
            stringCount = _strings.Count,
            source = t.SourceFilePath
        });
    }

    public IReadOnlyList<TranslationFile> GetLanguagesOrderedByName()
    {
        return TranslationCatalog.LoadAll();
    }

    public bool TrySetLanguage(string locale)
    {
        StructuredLog.Info("Localization", nameof(LocalizationService), nameof(TrySetLanguage), "Set language requested", new { locale });
        var ok = TranslationCatalog.TrySetCurrentLanguage(locale);
        LoadStartup();
        StructuredLog.Info("Localization", nameof(LocalizationService), nameof(TrySetLanguage), "Set language result", new { locale, success = ok, current = Locale });
        return ok;
    }

    public string T(string key, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return fallback ?? string.Empty;
        }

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
        catch (Exception ex)
        {
            StructuredLog.Error("Localization", nameof(LocalizationService), nameof(F), "String format failed", ex, new { key, format, argCount = args?.Length ?? 0 });
            return format;
        }
    }
}
