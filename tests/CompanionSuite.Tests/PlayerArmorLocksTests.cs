using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>T-0630: hand-lock transitions, skip reasons, no-downgrade rule, saved form of the player's armor.</summary>
    public class PlayerArmorLocksTests
    {
        private static readonly ArmorMark Plate = new ArmorMark("plate_body", "");
        private static readonly ArmorMark FinePlate = new ArmorMark("plate_body", "fine");
        private static readonly ArmorMark Rags = new ArmorMark("rags", "");

        private static ItemView View(string id, float effectiveness, int tier)
        {
            return new ItemView(id, ItemCategory.BodyArmor, effectiveness, tier, null, 0);
        }

        [Fact]
        public void NeverTouchedSlotMayBeEquipped()
        {
            var locks = new PlayerArmorLocks();
            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Body, Rags));
            Assert.False(locks.IsLocked(EquipSlot.Body));
        }

        [Fact]
        public void SlotHoldingWhatTheModPlacedStaysFree()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Body, Plate));
            Assert.False(locks.IsLocked(EquipSlot.Body));
        }

        [Fact]
        public void SomethingElseInTheSlotMeansChangedByHandAndLocks()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            Assert.Equal(PlayerSlotCheck.LockedByHand, locks.Check(EquipSlot.Body, Rags));
            Assert.True(locks.IsLocked(EquipSlot.Body));
        }

        [Fact]
        public void SameItemOtherModifierCountsAsHandChange()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            Assert.Equal(PlayerSlotCheck.LockedByHand, locks.Check(EquipSlot.Body, FinePlate));
        }

        [Fact]
        public void LockStaysEvenIfTheModsPieceIsPutBack()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.Check(EquipSlot.Body, Rags);
            Assert.Equal(PlayerSlotCheck.LockedByHand, locks.Check(EquipSlot.Body, Plate));
        }

        [Fact]
        public void EmptySlotUnlocksAndForgets()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.Check(EquipSlot.Body, Rags);

            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Body, ArmorMark.Empty));
            Assert.False(locks.IsLocked(EquipSlot.Body));
            Assert.Null(locks.Remembered(EquipSlot.Body));
            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Body, Rags));
        }

        [Fact]
        public void ReleaseOpensOneSlotOnly()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.RecordEquipped(EquipSlot.Head, Plate);
            locks.Check(EquipSlot.Body, Rags);
            locks.Check(EquipSlot.Head, Rags);

            Assert.True(locks.Release(EquipSlot.Body));
            Assert.False(locks.Release(EquipSlot.Body));
            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Body, Rags));
            Assert.Equal(new[] { EquipSlot.Head }, locks.LockedSlots().ToArray());
        }

        [Fact]
        public void ReleaseAllClearsEverythingAndCounts()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.RecordEquipped(EquipSlot.Cape, Plate);
            Assert.Equal(2, locks.ReleaseAll());
            Assert.Empty(locks.LockedSlots());
            Assert.Equal(string.Empty, locks.Serialize());
        }

        [Fact]
        public void SlotsAreIndependent()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.Check(EquipSlot.Body, Rags);
            Assert.Equal(PlayerSlotCheck.MayEquip, locks.Check(EquipSlot.Head, Rags));
        }

        [Theory]
        [InlineData(EquipSlot.Mount)]
        [InlineData(EquipSlot.MountHarness)]
        public void HorseSlotsAreNotPlayerArmorSlots(EquipSlot slot)
        {
            var locks = new PlayerArmorLocks();
            Assert.False(PlayerArmorLocks.IsArmorSlot(slot));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => locks.Check(slot, Rags));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => locks.RecordEquipped(slot, Rags));
        }

        [Fact]
        public void ArmorSlotsAreExactlyTheFive()
        {
            Assert.Equal(
                new[] { EquipSlot.Head, EquipSlot.Body, EquipSlot.Gloves, EquipSlot.Leg, EquipSlot.Cape },
                PlayerArmorLocks.Slots);
        }

        // --- skip reasons -------------------------------------------------------

        [Fact]
        public void SwitchOffBeatsEveryOtherReason()
        {
            Assert.Equal("switch off", PlayerArmorRules.SkipReason(false, true, true, true));
        }

        [Fact]
        public void SkipReasonOrderIsHandLockThenInventoryLockThenNothingBetter()
        {
            Assert.Equal("locked: changed by hand", PlayerArmorRules.SkipReason(true, true, true, true));
            Assert.Equal("item locked in inventory", PlayerArmorRules.SkipReason(true, false, true, true));
            Assert.Equal("nothing better", PlayerArmorRules.SkipReason(true, false, false, false));
            Assert.Null(PlayerArmorRules.SkipReason(true, false, false, true));
        }

        [Fact]
        public void SwitchIsOffByDefault()
        {
            Assert.False(PlayerArmorSettings.Enabled);
        }

        // --- no downgrade -------------------------------------------------------

        [Fact]
        public void EmptySlotTakesAnyPiece()
        {
            Assert.True(PlayerArmorRules.IsUpgrade(null, 1f, View("rags", 1f, 0), 1f));
        }

        [Fact]
        public void LowerEffectivenessIsNeverAnUpgrade()
        {
            Assert.False(PlayerArmorRules.IsUpgrade(View("plate", 50f, 5), 1f, View("rags", 10f, 0), 1f));
        }

        [Fact]
        public void HigherEffectivenessIsAnUpgrade()
        {
            Assert.True(PlayerArmorRules.IsUpgrade(View("rags", 10f, 0), 1f, View("plate", 50f, 5), 1f));
        }

        [Fact]
        public void EqualPiecesNeverChurnNotEvenByIdOrder()
        {
            Assert.False(PlayerArmorRules.IsUpgrade(View("b", 20f, 2), 1f, View("a", 20f, 2), 1f));
            Assert.False(PlayerArmorRules.IsUpgrade(View("a", 20f, 2), 1f, View("b", 20f, 2), 1f));
        }

        [Fact]
        public void EqualEffectivenessHigherTierIsAnUpgrade()
        {
            Assert.True(PlayerArmorRules.IsUpgrade(View("a", 20f, 2), 1f, View("b", 20f, 3), 1f));
        }

        [Fact]
        public void SameItemOnlyReplacesAsStrictlyBetterModifier()
        {
            ItemView plate = View("plate", 50f, 5);
            Assert.True(PlayerArmorRules.IsUpgrade(plate, 1f, plate, 1.3f));
            Assert.False(PlayerArmorRules.IsUpgrade(plate, 1.3f, plate, 1f));
            Assert.False(PlayerArmorRules.IsUpgrade(plate, 1f, plate, 1f));
        }

        [Fact]
        public void NoChosenPieceIsNoUpgrade()
        {
            Assert.False(PlayerArmorRules.IsUpgrade(View("a", 1f, 0), 1f, null, 1f));
        }

        // --- saved form ---------------------------------------------------------

        [Fact]
        public void SaveRoundTripKeepsMemoryAndLocks()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Head, new ArmorMark("helm", "fine"));
            locks.RecordEquipped(EquipSlot.Body, Plate);
            locks.Check(EquipSlot.Body, Rags);

            PlayerArmorLocks loaded = PlayerArmorLocks.Parse(locks.Serialize());

            Assert.Equal(new ArmorMark("helm", "fine"), loaded.Remembered(EquipSlot.Head));
            Assert.False(loaded.IsLocked(EquipSlot.Head));
            Assert.True(loaded.IsLocked(EquipSlot.Body));
            Assert.Equal(Plate, loaded.Remembered(EquipSlot.Body));
            Assert.Equal(locks.Serialize(), loaded.Serialize());
        }

        [Fact]
        public void IdsWithSeparatorsSurviveTheRoundTrip()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Cape, new ArmorMark("odd,id;with=chars %", "mod;1"));
            PlayerArmorLocks loaded = PlayerArmorLocks.Parse(locks.Serialize());
            Assert.Equal(new ArmorMark("odd,id;with=chars %", "mod;1"), loaded.Remembered(EquipSlot.Cape));
        }

        [Fact]
        public void OldSaveWithoutTheKeyMeansNoLocksNothingRemembered()
        {
            foreach (string missing in new string[] { null, string.Empty })
            {
                PlayerArmorLocks loaded = PlayerArmorLocks.Parse(missing);
                Assert.Empty(loaded.LockedSlots());
                Assert.Equal(string.Empty, loaded.Serialize());
                foreach (EquipSlot slot in PlayerArmorLocks.Slots)
                {
                    Assert.Null(loaded.Remembered(slot));
                    Assert.Equal(PlayerSlotCheck.MayEquip, loaded.Check(slot, Rags));
                }
            }
        }

        [Fact]
        public void DamagedSaveTextIsIgnoredEntryByEntry()
        {
            PlayerArmorLocks loaded = PlayerArmorLocks.Parse(
                "garbage;Mount,L,horse,;Body,X,plate,;Head,L,,;Leg,R,greaves,;Cape,L,%ZZ,");
            Assert.Equal(new ArmorMark("greaves", ""), loaded.Remembered(EquipSlot.Leg));
            Assert.Null(loaded.Remembered(EquipSlot.Body));
            Assert.Null(loaded.Remembered(EquipSlot.Head));
            Assert.Null(loaded.Remembered(EquipSlot.Mount));
        }

        [Fact]
        public void LoadReplacesTheWholeState()
        {
            var locks = new PlayerArmorLocks();
            locks.RecordEquipped(EquipSlot.Head, Plate);
            string snapshot = locks.Serialize();
            locks.RecordEquipped(EquipSlot.Body, Plate);

            locks.Load(snapshot);

            Assert.Null(locks.Remembered(EquipSlot.Body));
            Assert.Equal(Plate, locks.Remembered(EquipSlot.Head));
        }
    }
}
