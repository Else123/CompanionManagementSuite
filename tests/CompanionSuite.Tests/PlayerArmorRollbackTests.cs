using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>T-0630: the rollback snapshot only lives for the inventory session that took it.</summary>
    public class PlayerArmorRollbackTests
    {
        [Fact]
        public void NothingToRollBackBeforeAnyCapture()
        {
            Assert.Null(new PlayerArmorRollback().TakeForRollback());
        }

        [Fact]
        public void CapturedSnapshotIsHandedOutOnce()
        {
            var rollback = new PlayerArmorRollback();
            rollback.Begin();
            rollback.Capture("state-1");
            Assert.Equal("state-1", rollback.TakeForRollback());
            Assert.Null(rollback.TakeForRollback());
        }

        [Fact]
        public void SkippedPassLeavesNothingToRollBack()
        {
            var rollback = new PlayerArmorRollback();
            rollback.Begin();
            rollback.Capture("old-session");

            // Next inventory open: the pass is skipped (switch off, player dead, error) after Begin().
            rollback.Begin();

            Assert.Null(rollback.TakeForRollback());
        }

        [Fact]
        public void NewCaptureReplacesTheOldOne()
        {
            var rollback = new PlayerArmorRollback();
            rollback.Begin();
            rollback.Capture("a");
            rollback.Begin();
            rollback.Capture("b");
            Assert.Equal("b", rollback.TakeForRollback());
        }
    }
}
