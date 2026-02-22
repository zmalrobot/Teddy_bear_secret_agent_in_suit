using System;
using System.Reflection;

namespace KillTheBrainrot.LevelEditor;

public static class EditorVersion
{
    public static string GetDisplayVersion()
    {
        try
        {
            var assembly = typeof(EditorVersion).Assembly;

            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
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
