using System;
using System.Collections.Generic;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Lets a skip line through only when the reason for a (feature, hero) pair differs from the last
    /// reason written for it. A steady state ("not Auto" every day) is written once and from then on only
    /// shows as Skipped counts in the daily summary; going back to an earlier reason is news again.
    /// Memory is bounded by the number of feature/hero pairs.
    /// </summary>
    public sealed class SkipDedupe
    {
        private readonly Dictionary<string, string> _lastReason = new Dictionary<string, string>();

        /// <summary>True the first time, and whenever the reason differs from the last one written for this pair.</summary>
        public bool ShouldLog(string feature, string who, string reason)
        {
            string key = feature + "\u001f" + who;
            string current = reason ?? string.Empty;
            if (_lastReason.TryGetValue(key, out string last) && string.Equals(last, current, StringComparison.Ordinal))
            {
                return false;
            }

            _lastReason[key] = current;
            return true;
        }

        public void Reset()
        {
            _lastReason.Clear();
        }
    }
}
