namespace CompanionSuite.Core
{
    /// <summary>
    /// Bookkeeping for undoing the player's armor memory when vanilla rolls an inventory pass back
    /// (Reset/Cancel). A snapshot is only valid for the inventory session that took it: every pass
    /// starts with <see cref="Begin"/>, which drops whatever an earlier pass left, so a skipped or
    /// failed pass leaves nothing to roll back. Engine-free.
    /// </summary>
    public sealed class PlayerArmorRollback
    {
        private string _snapshot;

        /// <summary>A new inventory pass starts: forget any snapshot from an earlier one.</summary>
        public void Begin()
        {
            _snapshot = null;
        }

        /// <summary>Remember the lock state as it was before this pass changed the player's armor.</summary>
        public void Capture(string serialized)
        {
            _snapshot = serialized;
        }

        /// <summary>The snapshot to restore, or null if this session took none; hands it out once.</summary>
        public string TakeForRollback()
        {
            string snapshot = _snapshot;
            _snapshot = null;
            return snapshot;
        }
    }
}
