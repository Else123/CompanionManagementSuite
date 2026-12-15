namespace CompanionSuite.Core
{
    /// <summary>
    /// Remembers the last snapshot string it saw, so a caller can act (e.g. log) only when
    /// something actually changed. The first snapshot always counts as a change.
    /// </summary>
    public sealed class ChangeDetector
    {
        private string _last;

        /// <summary>Stores the snapshot; returns true if it differs from the previous one (or none was stored yet).</summary>
        public bool Update(string snapshot)
        {
            if (_last != null && string.Equals(_last, snapshot, System.StringComparison.Ordinal))
            {
                return false;
            }

            _last = snapshot ?? string.Empty;
            return true;
        }

        /// <summary>Forgets the stored snapshot, so the next one counts as a change again (e.g. after a game load).</summary>
        public void Reset()
        {
            _last = null;
        }
    }
}
