using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BlipBlopClone.Core.Localization;

public static class TranslationCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<TranslationFile> LoadAll()
    {
        var root = FileContentLocator.TryGetTranslationsRoot();
        if (root == null)
        {
            return Array.Empty<TranslationFile>();
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(root, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            return Array.Empty<TranslationFile>();
        }

        var list = new List<TranslationFile>();
        foreach (var file in files)
        {
            var t = TryLoad(file);
            if (t != null)
            {
                list.Add(t);
            }
        }

        return list
            .OrderBy(t => t.LanguageName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Locale, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static TranslationFile? LoadStartupTranslation()
    {
        var all = LoadAll();
        if (all.Count == 0)
        {
            return TryLoadEnEn();
        }

        var current = all.FirstOrDefault(t => t.CurrentLanguage);
        if (current != null)
        {
            return current;
        }

        var def = all.FirstOrDefault(t => t.DefalutLanguage);
        if (def != null)
        {
            return def;
        }

        return TryLoadEnEn() ?? all[0];
    }

    public static bool TrySetCurrentLanguage(string locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return false;
        }

        var root = FileContentLocator.TryGetTranslationsRoot();
        if (root == null)
        {
            return false;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(root, "*.json", SearchOption.TopDirectoryOnly);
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

        return allOk;
    }

    private static TranslationFile? TryLoad(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath);
            var t = JsonSerializer.Deserialize<TranslationFile>(json, JsonOptions);
            if (t == null)
            {
                return null;
            }

            t.Locale = Path.GetFileNameWithoutExtension(filePath);
            t.SourceFilePath = filePath;

            if (string.IsNullOrWhiteSpace(t.LanguageName))
            {
                t.LanguageName = t.Locale ?? string.Empty;
            }

            if (t.Strings == null)
            {
                t.Strings = new Dictionary<string, string>();
            }

            return t;
        }
        catch
        {
            return null;
        }
    }

    private static TranslationFile? TryLoadEnEn()
    {
        var root = FileContentLocator.TryGetTranslationsRoot();
        if (root == null)
        {
            return null;
        }

        var path = Path.Combine(root, "en_EN.json");
        return File.Exists(path) ? TryLoad(path) : null;
    }
}
