using CompanionSuite.Equip;
using Xunit;

namespace CompanionSuite.Tests
{
    public class ItemRankingReplaceTests
    {
        [Fact]
        public void WornFineVariant_IsNotReplacedByThePlainOne()
        {
            Assert.False(ItemRanking.ReplacesWorn("sword", 1.3f, "sword", 1.0f));
        }

        [Fact]
        public void SameVariant_IsNotReplaced()
        {
            Assert.False(ItemRanking.ReplacesWorn("sword", 1.0f, "sword", 1.0f));
        }

        [Fact]
        public void WornPlain_IsReplacedByAFineVariant()
        {
            Assert.True(ItemRanking.ReplacesWorn("sword", 1.0f, "sword", 1.3f));
        }

        [Fact]
        public void WornRusty_IsReplacedByThePlainOne()
        {
            Assert.True(ItemRanking.ReplacesWorn("sword", 0.8f, "sword", 1.0f));
        }

        [Fact]
        public void DifferentItem_ChosenOnItsMerits_AlwaysReplaces()
        {
            Assert.True(ItemRanking.ReplacesWorn("sword", 1.3f, "better_sword", 0.8f));
        }
    }
}
