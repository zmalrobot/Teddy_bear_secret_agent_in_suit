using System;
using System.Collections.Generic;
using System.Linq;

namespace BlipBlopClone.Core.Localization;

public sealed class LocalizationService
{
    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);

    public string Locale { get; private set; } = "en_EN";
    public string LanguageName { get; private set; } = "English";

    public void LoadStartup()
    {
        var t = TranslationCatalog.LoadStartupTranslation();
        if (t == null)
        {
            _strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Locale = "en_EN";
            LanguageName = "English";
            return;
        }

        Locale = string.IsNullOrWhiteSpace(t.Locale) ? "en_EN" : t.Locale;
        LanguageName = string.IsNullOrWhiteSpace(t.LanguageName) ? Locale : t.LanguageName;
        _strings = new Dictionary<string, string>(t.Strings ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<TranslationFile> GetLanguagesOrderedByName()
    {
        return TranslationCatalog.LoadAll();
    }

    public bool TrySetLanguage(string locale)
    {
        var ok = TranslationCatalog.TrySetCurrentLanguage(locale);
        LoadStartup();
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
        catch
        {
            return format;
        }
    }
}
