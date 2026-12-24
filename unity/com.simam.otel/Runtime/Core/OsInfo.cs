using System;

namespace Simam.Otel
{
    /// <summary>
    /// Reads the operating system's type, name and version from Unity's description, and nothing else: that text can also
    /// hold a build number that is close to unique, or a name someone gave their kernel.
    /// </summary>
    internal static class OsInfo
    {
        // Prefix, os.type, os.name. The types are OpenTelemetry's.
        private static readonly string[][] Known =
        {
            new[] { "Windows", "windows", "Windows" },
            new[] { "Android OS", "linux", "Android" },
            new[] { "iPhone OS", "darwin", "iOS" },
            new[] { "iOS", "darwin", "iOS" },
            new[] { "iPadOS", "darwin", "iPadOS" },
            new[] { "tvOS", "darwin", "tvOS" },
            new[] { "visionOS", "darwin", "visionOS" },
            new[] { "Mac OS X", "darwin", "macOS" },
            new[] { "macOS", "darwin", "macOS" },
            new[] { "Linux", "linux", "Linux" },
        };

        public static bool TryParse(string description, out string type, out string name, out string version)
        {
            type = name = version = null;
            if (description == null) return false;

            foreach (var known in Known)
            {
                if (!description.StartsWith(known[0], StringComparison.OrdinalIgnoreCase)) continue;

                type = known[1];
                name = known[2];

                // "Windows 11  (10.0.26200) 64bit": the exact version is in the brackets.
                var bracket = type == "windows" ? description.IndexOf('(') : -1;
                version = ReadVersion(description, bracket >= 0 ? bracket + 1 : known[0].Length);
                return true;
            }

            return false;
        }

        private static string ReadVersion(string text, int start)
        {
            while (start < text.Length && text[start] == ' ') start++;
            var end = start;
            while (end < text.Length && ((text[end] >= '0' && text[end] <= '9') || text[end] == '.')) end++;
            var version = text.Substring(start, end - start).TrimEnd('.');
            return version.Length > 0 ? version : null;
        }
    }
}
