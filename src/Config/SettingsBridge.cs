using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;

namespace CompanionSuite.Config
{
    /// <summary>
    /// Reads the MCM settings into the mod's plain settings objects. All MCM contact is isolated
    /// behind NoInlining boundaries and guarded, so a missing or incompatible MCM degrades to the
    /// built-in defaults instead of taking the module down.
    /// </summary>
    public static class SettingsBridge
    {
        // Apply runs on every inventory open; the log line is only worth writing when a value moved.
        private static readonly ChangeDetector LastApplied = new ChangeDetector();

        /// <summary>Forget what was applied, so the first apply of a new game/load is logged once.</summary>
        public static void ResetChangeTracking()
        {
            LastApplied.Reset();
        }

        public static void Apply()
        {
            try
            {
                if (ApplyCore())
                {
                    // Notice, not Line: the change line is written whichever way proof logging is set.
                    SuiteLog.Notice("MCM settings applied (proof logging: " + (SuiteLog.ProofLogging ? "on" : "off")
                        + ", debug trace: " + (SuiteLog.DebugTrace ? "on" : "off") + ")");
                }
            }
            catch (Exception ex)
            {
                SuiteLog.Warn("MCM settings unavailable (" + ex.GetType().Name + ") - using built-in defaults");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ApplyCore()
        {
            CompanionSuiteMcmSettings settings = CompanionSuiteMcmSettings.Instance;
            if (settings == null)
            {
                SuiteLog.Warn("MCM settings instance is null - using built-in defaults");
                return false;
            }

            settings.Apply();
            List<KeyValuePair<string, string>> values = Values(settings);
            SuiteLog.WriteSettingsBlock(values); // once per session: the header's "all MCM values" block
            return LastApplied.Update(Joined(values));
        }

        /// <summary>All settings values of the class as name/value pairs (culture-invariant).</summary>
        private static List<KeyValuePair<string, string>> Values(CompanionSuiteMcmSettings settings)
        {
            var values = new List<KeyValuePair<string, string>>();
            foreach (PropertyInfo property in typeof(CompanionSuiteMcmSettings)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (property.GetIndexParameters().Length == 0 && property.CanRead)
                {
                    values.Add(new KeyValuePair<string, string>(
                        property.Name, ProofFormat.ValueText(property.GetValue(settings, null))));
                }
            }

            return values;
        }

        /// <summary>The values as one string, to detect whether anything changed since the last apply.</summary>
        private static string Joined(List<KeyValuePair<string, string>> values)
        {
            var text = new StringBuilder();
            foreach (KeyValuePair<string, string> value in values)
            {
                text.Append(value.Key).Append('=').Append(value.Value).Append(';');
            }

            return text.ToString();
        }
    }
}
