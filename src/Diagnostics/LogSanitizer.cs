using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Keeps the user's profile folder out of the log: exception messages and stack traces carry full
    /// paths ("C:\Users\name\...") that identify the player. Engine-free so it can be unit-tested.
    /// </summary>
    public static class LogSanitizer
    {
        private static readonly Regex FramePath = new Regex(@" in (?<path>[^\r\n]+?):line (?<line>\d+)", RegexOptions.Compiled);

        /// <summary>Cleans <paramref name="text"/> with the current user's profile and Documents folders.</summary>
        public static string Clean(string text)
        {
            return Clean(text, new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            });
        }

        /// <summary>
        /// " in &lt;full path&gt;:line N" becomes " in &lt;file name&gt;:line N"; each of <paramref name="homePaths"/>
        /// (either slash style, any case) becomes "~". Longer paths are replaced first.
        /// </summary>
        public static string Clean(string text, IEnumerable<string> homePaths)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            string result = FramePath.Replace(text, m => " in " + FileName(m.Groups["path"].Value) + ":line " + m.Groups["line"].Value);

            var paths = new List<string>();
            if (homePaths != null)
            {
                foreach (string path in homePaths)
                {
                    if (!string.IsNullOrWhiteSpace(path) && path.Length > 3)
                    {
                        paths.Add(path.TrimEnd('\\', '/'));
                    }
                }
            }

            paths.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (string path in paths)
            {
                result = Regex.Replace(result, SlashInsensitive(path), "~", RegexOptions.IgnoreCase);
            }

            return result;
        }

        private static string FileName(string path)
        {
            int cut = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
            return cut >= 0 ? path.Substring(cut + 1) : path;
        }

        private static string SlashInsensitive(string path)
        {
            return Regex.Escape(path.Replace('/', '\\')).Replace("\\\\", "[\\\\/]");
        }
    }
}
