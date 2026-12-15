using CompanionSuite.Diagnostics;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PreviewDedupeTests
    {
        [Fact]
        public void SamePreviewTwice_LoggedOnce()
        {
            var d = new PreviewDedupe();
            Assert.True(d.ShouldLog("h1", new[] { "a", "b" }));
            Assert.False(d.ShouldLog("h1", new[] { "a", "b" }));
        }

        [Fact]
        public void ChangedPreview_IsLogged()
        {
            var d = new PreviewDedupe();
            d.ShouldLog("h1", new[] { "a" });
            Assert.True(d.ShouldLog("h1", new[] { "b" }));
        }

        [Fact]
        public void EmptyThenSame_IsLoggedAgain()
        {
            var d = new PreviewDedupe();
            d.ShouldLog("h1", new[] { "a" });
            Assert.False(d.ShouldLog("h1", new string[0]));
            Assert.True(d.ShouldLog("h1", new[] { "a" }));
        }

        [Fact]
        public void HeroesAreIndependent()
        {
            var d = new PreviewDedupe();
            d.ShouldLog("h1", new[] { "a" });
            Assert.True(d.ShouldLog("h2", new[] { "a" }));
        }
    }
}
