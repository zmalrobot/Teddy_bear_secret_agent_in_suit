using System;
using System.Reflection;

namespace BlipBlopClone.Core;

public static class GameVersion
{
    public static string GetDisplayVersion()
    {
        try
        {
            var assembly = typeof(GameVersion).Assembly;

            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                // Informational version can include build metadata (e.g. 1.2.3+sha). Keep it simple for UI.
                var plus = informational.IndexOf('+');
                return plus >= 0 ? informational[..plus] : informational;
            }

            var fileVersion = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            if (!string.IsNullOrWhiteSpace(fileVersion))
            {
                return fileVersion;
            }

            var nameVersion = assembly.GetName().Version;
            if (nameVersion != null)
            {
                return nameVersion.ToString();
            }
        }
        catch
        {
            // Ignore and fall back below.
        }

        return "0.0.0";
    }
}
