using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PartyRoleLedgerTests
    {
        private static Dictionary<PartySupportRole, string> Live(params (PartySupportRole role, string hero)[] holders)
        {
            var d = new Dictionary<PartySupportRole, string>();
            foreach ((PartySupportRole role, string hero) in holders)
            {
                d[role] = hero;
            }

            return d;
        }

        [Fact]
        public void RoundTrip_KeepsAutomationAndManualRecords()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "companion;x=1 %");
            ledger.RecordAssigned(PartySupportRole.Engineer, "hur");
            ledger.Reconcile(Live((PartySupportRole.Scout, "companion;x=1 %")));

            var copy = PartyRoleLedger.Parse(ledger.Serialize());

            Assert.True(copy.IsAutomationOwned(PartySupportRole.Scout, "companion;x=1 %"));
            Assert.True(copy.IsManual(PartySupportRole.Engineer));
            Assert.False(copy.IsManual(PartySupportRole.Scout));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("v1:")]
        [InlineData("v1:Pilot=hur")]
        [InlineData("v1:Scout")]
        [InlineData("v1:Scout=")]
        [InlineData("v1:2=hur")]
        [InlineData("v1:Scout=hur;;")]
        [InlineData("v1:Scout=hur;Pilot=x")]
        public void GarbageOrEmpty_YieldsEmptyLedger(string text)
        {
            var ledger = PartyRoleLedger.Parse(text);

            foreach (PartySupportRole role in new[] { PartySupportRole.Scout, PartySupportRole.Quartermaster, PartySupportRole.Engineer, PartySupportRole.Surgeon })
            {
                Assert.False(ledger.IsManual(role));
                Assert.False(ledger.IsAutomationOwned(role, "hur"));
            }
        }

        [Fact]
        public void Reconcile_HandChange_MarksManual()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");

            var changed = ledger.Reconcile(Live((PartySupportRole.Scout, "player")));

            Assert.Equal(new[] { PartySupportRole.Scout }, changed);
            Assert.True(ledger.IsManual(PartySupportRole.Scout));
        }

        [Fact]
        public void Reconcile_NoAssignee_MarksManual()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Surgeon, "viria");

            var changed = ledger.Reconcile(Live());

            Assert.Equal(new[] { PartySupportRole.Surgeon }, changed);
            Assert.True(ledger.IsManual(PartySupportRole.Surgeon));
        }

        [Fact]
        public void Reconcile_Unchanged_StaysAutomationOwned()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");

            Assert.Empty(ledger.Reconcile(Live((PartySupportRole.Scout, "hur"))));
            Assert.True(ledger.IsAutomationOwned(PartySupportRole.Scout, "hur"));
            Assert.False(ledger.IsAutomationOwned(PartySupportRole.Scout, "viria"));
        }

        [Fact]
        public void RecordReleased_FreesTheRole()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");
            ledger.RecordReleased(PartySupportRole.Scout);

            Assert.False(ledger.IsAutomationOwned(PartySupportRole.Scout, "hur"));
            Assert.False(ledger.IsManual(PartySupportRole.Scout));
            Assert.Empty(ledger.Reconcile(Live()));
        }

        [Fact]
        public void SeedFromLegacy_OnlyAutoHeroHoldersAreOwned()
        {
            var ledger = new PartyRoleLedger();

            ledger.SeedFromLegacy(
                Live((PartySupportRole.Scout, "hur"), (PartySupportRole.Engineer, "player")),
                id => id == "hur");

            Assert.True(ledger.IsAutomationOwned(PartySupportRole.Scout, "hur"));
            Assert.False(ledger.IsAutomationOwned(PartySupportRole.Engineer, "player"));
            Assert.False(ledger.IsManual(PartySupportRole.Engineer));
        }

        [Fact]
        public void RecordedHolder_ReturnsAssignedHero_NullWhenManualOrUnknown()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");
            ledger.RecordAssigned(PartySupportRole.Surgeon, "viria");
            ledger.Reconcile(Live((PartySupportRole.Scout, "hur")));

            Assert.Equal("hur", ledger.RecordedHolder(PartySupportRole.Scout));
            Assert.Null(ledger.RecordedHolder(PartySupportRole.Surgeon));
            Assert.Null(ledger.RecordedHolder(PartySupportRole.Engineer));
        }

        [Fact]
        public void Reconcile_RecordedHeroGone_ReleasesInsteadOfManual()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");
            ledger.RecordAssigned(PartySupportRole.Engineer, "viria");
            ledger.RecordAssigned(PartySupportRole.Surgeon, "naselos");

            // hur left the party (role now empty), viria is gone and somebody else holds her role, naselos is still here and was replaced.
            var changed = ledger.Reconcile(
                Live((PartySupportRole.Engineer, "player"), (PartySupportRole.Surgeon, "player")),
                id => id == "naselos");

            Assert.Equal(new[] { PartySupportRole.Surgeon }, changed);
            Assert.False(ledger.IsManual(PartySupportRole.Scout));
            Assert.Null(ledger.RecordedHolder(PartySupportRole.Scout));
            Assert.False(ledger.IsManual(PartySupportRole.Engineer));
            Assert.True(ledger.IsManual(PartySupportRole.Surgeon));
            Assert.Equal("v1:Surgeon=@manual", ledger.Serialize());
        }

        [Fact]
        public void Reconcile_RecordedHeroStillPresent_NoAssignee_IsManual()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");

            Assert.Equal(new[] { PartySupportRole.Scout }, ledger.Reconcile(Live(), id => true));
            Assert.True(ledger.IsManual(PartySupportRole.Scout));
        }
    }
}
