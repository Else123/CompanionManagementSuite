using CompanionSuite.Core;
using CompanionSuite.Equip;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>T-0630b: the manual equip paths never give the player the full equip; the Alt+A view's read-only lock query.</summary>
    public class PlayerArmorManualGateTests
    {
        private static readonly ArmorMark Rags = new ArmorMark("rags", "");
        private static readonly ArmorMark Plate = new ArmorMark("plate_body", "");

        [Fact]
        public void ManualEquipWithSwitchOffSkipsThePlayer()
        {
            Assert.Equal(ManualPlayerEquip.Skip, PlayerArmorRules.ManualPath(false));
        }

        [Fact]
        public void ManualEquipWithSwitchOnIsArmorOnly()
        {
            Assert.Equal(ManualPlayerEquip.ArmorOnly, PlayerArmorRules.ManualPath(true));
        }

        [Fact]
        public void ManualEquipHasNoFullEquipOutcome()
        {
            // The two outcomes are the whole decision space: a future "full" value would have to be added here on purpose.
            Assert.Equal(2, System.Enum.GetValues(typeof(ManualPlayerEquip)).Length);
        }

        [Fact]
        public void ViewShowsHandChangeBeforeThePassLocksIt()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            Assert.False(locks.IsLockedFor(EquipSlot.Body, Plate));
            Assert.True(locks.IsLockedFor(EquipSlot.Body, Rags));
            Assert.False(locks.IsLocked(EquipSlot.Body));
        }

        [Fact]
        public void ViewTreatsEmptySlotAndUntouchedSlotAsFree()
        {
            var locks = new PlayerArmorLocks();
            Assert.False(locks.IsLockedFor(EquipSlot.Head, Rags));
            locks.RecordEquipped(EquipSlot.Head, Plate);
            Assert.False(locks.IsLockedFor(EquipSlot.Head, ArmorMark.Empty));
        }

        [Fact]
        public void ViewShowsLockedSlotAndReleaseFreesIt()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            Assert.Equal(PlayerSlotCheck.LockedByHand, locks.Check(EquipSlot.Body, Rags));
            Assert.True(locks.IsLockedFor(EquipSlot.Body, Rags));
            Assert.True(locks.Release(EquipSlot.Body));
            Assert.False(locks.IsLockedFor(EquipSlot.Body, Rags));
        }
    }
}
