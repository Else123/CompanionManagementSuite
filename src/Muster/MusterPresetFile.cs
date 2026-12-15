using System;
using System.Collections.Generic;

namespace CompanionSuite.Muster
{
    /// <summary>
    /// Read-modify-write on the raw text of the presets file. Only the line of the touched preset changes:
    /// comments, blank lines, malformed lines and troop ids the running game does not know (removed mods)
    /// stay exactly as they were. The result always uses '\n' line breaks and ends with one.
    /// </summary>
    public static class MusterPresetFile
    {
        /// <summary>
        /// Replaces the line of the preset with the same name (at its position; later duplicates are removed) or
        /// appends a new line. Empty or null text starts a new file with the header comment.
        /// </summary>
        public static string Upsert(string text, MusterPreset preset)
        {
            if (preset == null)
            {
                return text ?? string.Empty;
            }

            List<string> lines = SplitLines(text);
            if (lines.Count == 0)
            {
                lines.Add(MusterPresetFormat.HeaderLine);
            }

            string newLine = MusterPresetFormat.SerializeLine(preset);
            bool replaced = false;
            var result = new List<string>(lines.Count + 1);
            foreach (string line in lines)
            {
                if (!SameName(line, preset.Name))
                {
                    result.Add(line);
                }
                else if (!replaced)
                {
                    result.Add(newLine);
                    replaced = true;
                }
            }

            if (!replaced)
            {
                result.Add(newLine);
            }

            return Join(result);
        }

        /// <summary>Removes the preset's line(s). False (and the text unchanged) when no preset has that name.</summary>
        public static bool Delete(string text, string name, out string result)
        {
            result = text ?? string.Empty;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            var kept = new List<string>();
            bool removed = false;
            foreach (string line in SplitLines(text))
            {
                if (SameName(line, name))
                {
                    removed = true;
                }
                else
                {
                    kept.Add(line);
                }
            }

            if (removed)
            {
                result = Join(kept);
            }

            return removed;
        }

        private static bool SameName(string line, string name)
        {
            // A line is a preset only when it parses on its own; the id filter is off so unknown troops count.
            MusterPresetParseResult parsed = MusterPresetFormat.Parse(line, null);
            return parsed.Presets.Count == 1 && string.Equals(parsed.Presets[0].Name, name, StringComparison.Ordinal);
        }

        private static List<string> SplitLines(string text)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            if (text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }

            foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                lines.Add(line);
            }

            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            return lines;
        }

        private static string Join(List<string> lines)
        {
            return lines.Count == 0 ? string.Empty : string.Join("\n", lines) + "\n";
        }
    }
}
