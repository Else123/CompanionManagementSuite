using System;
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
                    SuiteLog.Line("MCM settings applied (verbose log: " + (SuiteLog.Verbose ? "on" : "off") + ")");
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
            return LastApplied.Update(Snapshot(settings));
        }

        /// <summary>All settings values of the class as one string, to detect whether anything changed since the last apply.</summary>
        private static string Snapshot(CompanionSuiteMcmSettings settings)
        {
            var text = new StringBuilder();
            foreach (PropertyInfo property in typeof(CompanionSuiteMcmSettings)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (property.GetIndexParameters().Length == 0 && property.CanRead)
                {
                    text.Append(property.Name).Append('=').Append(property.GetValue(settings, null)).Append(';');
                }
            }

            return text.ToString();
        }
    }
}
