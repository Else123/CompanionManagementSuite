using System;
using System.Collections.Generic;
using System.Globalization;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Engine-free formatting of the proof-log lines, so the shapes are fixed in one place and tested.
    /// One line per real event: decisions, results, clicks, skips, summaries.
    /// </summary>
    public static class ProofFormat
    {
        /// <summary>
        /// A feature decision: <c>tag who: decision [inputs] (before -> after)</c>. Empty parts are left out.
        /// </summary>
        public static string Decision(string tag, string who, string inputs, string decision, string before, string after)
        {
            string line = Join(tag, who);
            line += ": " + (decision ?? string.Empty);
            if (!string.IsNullOrEmpty(inputs))
            {
                line += " [" + inputs + "]";
            }

            if (!string.IsNullOrEmpty(before) || !string.IsNullOrEmpty(after))
            {
                line += " (" + (before ?? string.Empty) + " -> " + (after ?? string.Empty) + ")";
            }

            return line;
        }

        /// <summary><c>skip feature who: reason</c></summary>
        public static string Skip(string feature, string who, string reason)
        {
            return "skip " + Join(feature, who) + ": " + (reason ?? string.Empty);
        }

        /// <summary><c>UI click: surface button</c></summary>
        public static string UiClick(string surface, string button)
        {
            return "UI click: " + Join(surface, button);
        }

        /// <summary><c>UI window: surface opened|closed</c></summary>
        public static string UiWindow(string surface, bool opened)
        {
            return "UI window: " + surface + " " + (opened ? "opened" : "closed");
        }

        /// <summary><c>UI result: surface action: result</c></summary>
        public static string UiResult(string surface, string action, string result)
        {
            return "UI result: " + Join(surface, action) + ": " + (result ?? string.Empty);
        }

        /// <summary><c>summary scope feature: changed=N skipped=N failed=N</c></summary>
        public static string Summary(string scope, string feature, int changed, int skipped, int failed)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "summary {0} {1}: changed={2} skipped={3} failed={4}", scope, feature, changed, skipped, failed);
        }

        /// <summary>
        /// The session header: version, build commit, start time, log file name (no folder) and the
        /// loaded module ids in load order. No user name or path is included.
        /// </summary>
        public static List<string> SessionHeader(
            string moduleVersion, string commit, string started, string logFileName, IList<string> modules)
        {
            var lines = new List<string>
            {
                "========================================================================",
                "Companion Management Suite - session log",
                "Module version : " + moduleVersion,
                "Build commit   : " + (string.IsNullOrEmpty(commit) ? "unknown" : commit),
                "Started        : " + started,
                "Log file       : " + logFileName,
                "Modules (" + (modules != null ? modules.Count : 0) + ", load order): "
                    + (modules != null && modules.Count > 0 ? string.Join(", ", modules) : "(unavailable)"),
                "========================================================================",
            };
            return lines;
        }

        /// <summary>All MCM values as one block of <c>name=value</c> lines.</summary>
        public static List<string> SettingsBlock(IList<KeyValuePair<string, string>> settings)
        {
            var lines = new List<string>
            {
                "MCM settings at session start (" + (settings != null ? settings.Count : 0) + "):",
            };
            if (settings != null)
            {
                foreach (KeyValuePair<string, string> entry in settings)
                {
                    lines.Add("  " + entry.Key + "=" + entry.Value);
                }
            }

            return lines;
        }

        /// <summary>Invariant text of a settings value (floats must not follow the machine's culture).</summary>
        public static string ValueText(object value)
        {
            if (value == null)
            {
                return "(null)";
            }

            var formattable = value as IFormattable;
            return formattable != null ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
        }

        private static string Join(string first, string second)
        {
            if (string.IsNullOrEmpty(second))
            {
                return first ?? string.Empty;
            }

            return string.IsNullOrEmpty(first) ? second : first + " " + second;
        }
    }
}
