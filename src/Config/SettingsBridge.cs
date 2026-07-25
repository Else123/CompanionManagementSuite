using System;
using System.Runtime.CompilerServices;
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
        public static void Apply()
        {
            try
            {
                ApplyCore();
                SuiteLog.Line("MCM settings applied");
            }
            catch (Exception ex)
            {
                SuiteLog.Warn("MCM settings unavailable (" + ex.GetType().Name + ") - using built-in defaults");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyCore()
        {
            CompanionSuiteMcmSettings settings = CompanionSuiteMcmSettings.Instance;
            if (settings == null)
            {
                SuiteLog.Warn("MCM settings instance is null - using built-in defaults");
                return;
            }

            settings.Apply();
        }
    }
}
