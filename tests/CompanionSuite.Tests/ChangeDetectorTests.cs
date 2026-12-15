using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class ChangeDetectorTests
    {
        [Fact]
        public void FirstSnapshot_CountsAsChange()
        {
            Assert.True(new ChangeDetector().Update("a=1"));
        }

        [Fact]
        public void SameSnapshot_IsNoChange()
        {
            var detector = new ChangeDetector();
            detector.Update("a=1");
            Assert.False(detector.Update("a=1"));
        }

        [Fact]
        public void DifferentSnapshot_IsChange_ThenStableAgain()
        {
            var detector = new ChangeDetector();
            detector.Update("a=1");
            Assert.True(detector.Update("a=2"));
            Assert.False(detector.Update("a=2"));
        }

        [Fact]
        public void NullSnapshot_FirstIsChange_ThenNoChange()
        {
            var detector = new ChangeDetector();
            Assert.True(detector.Update(null));
            Assert.False(detector.Update(string.Empty));
        }

        [Fact]
        public void Reset_MakesNextSnapshotAChangeAgain()
        {
            var detector = new ChangeDetector();
            detector.Update("a=1");
            detector.Reset();
            Assert.True(detector.Update("a=1"));
        }
    }
}
