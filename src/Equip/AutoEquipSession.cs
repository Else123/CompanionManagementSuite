namespace CompanionSuite.Equip
{
    /// <summary>Which message the player should see for the automatic equip pass of one inventory visit.</summary>
    public enum AutoEquipNotice
    {
        None,
        /// <summary>The inventory was closed normally; the changes stand.</summary>
        Applied,
        /// <summary>The player cancelled; vanilla restored the pre-open state, so the changes are gone.</summary>
        RevertedByCancel,
        /// <summary>The player pressed Reset; vanilla restored the pre-open state, so the changes are gone.</summary>
        RevertedByReset,
    }

    /// <summary>
    /// Tracks one inventory visit after the automatic equip pass and decides which message to show.
    /// Vanilla snapshots the state before the screen opens and restores it on Reset/Cancel, which
    /// silently discards the pass; the success message is therefore held back until a regular close.
    /// </summary>
    public sealed class AutoEquipSession
    {
        private bool _reverted;

        public AutoEquipSession(int changedSlots)
        {
            ChangedSlots = changedSlots;
        }

        public int ChangedSlots { get; }

        /// <summary>Called when vanilla resets the inventory (Reset button or cancel).</summary>
        public AutoEquipNotice OnReset(bool fromCancel)
        {
            if (ChangedSlots <= 0 || _reverted)
            {
                return AutoEquipNotice.None;
            }

            _reverted = true;
            return fromCancel ? AutoEquipNotice.RevertedByCancel : AutoEquipNotice.RevertedByReset;
        }

        /// <summary>Called when the inventory state is popped.</summary>
        public AutoEquipNotice OnClosed()
        {
            return ChangedSlots > 0 && !_reverted ? AutoEquipNotice.Applied : AutoEquipNotice.None;
        }
    }
}
