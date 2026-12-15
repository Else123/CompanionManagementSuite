using System;
using System.Runtime.CompilerServices;
using Bannerlord.UIExtenderEx;
using CompanionSuite.Diagnostics;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Registers the vanilla-UI mixins with UIExtenderEx. All contact with that library is isolated
    /// behind a guarded, non-inlined boundary so a missing or incompatible UIExtenderEx costs only the
    /// inline badges - the rest of the suite keeps working.
    /// </summary>
    public static class UiExtensionBridge
    {
        private const string ModuleName = "CompanionManagementSuite";

        public static void Register()
        {
            try
            {
                RegisterCore();
                SuiteLog.Line("UIExtenderEx mixins registered - role badges and allowance panel active in the clan screen");
            }
            catch (Exception ex)
            {
                SuiteLog.Warn("UIExtenderEx unavailable (" + ex.GetType().Name
                    + ") - inline role badges and allowance panel disabled, everything else unaffected");
                SuiteLog.Count("ui", ProofOutcome.Failed);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterCore()
        {
            UIExtender extender = UIExtender.Create(ModuleName);
            extender.Register(typeof(UiExtensionBridge).Assembly);
            extender.Enable();
        }
    }
}
