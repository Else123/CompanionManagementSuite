using CompanionSuite.Shopping;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// Review W7: how an item modifier scales the base effectiveness. Pure ratios of modified to base stats.
    /// </summary>
    public class ModifierFactorTests
    {
        [Fact]
        public void Ratio_NoChange_IsOne()
        {
            Assert.Equal(1.0, ModifierFactor.Ratio(40, 40), 6);
        }

        [Fact]
        public void Ratio_ZeroBase_IsNeutral()
        {
            Assert.Equal(1.0, ModifierFactor.Ratio(5, 0), 6);
        }

        [Fact]
        public void Ratio_NeverNegative()
        {
            Assert.Equal(0.0, ModifierFactor.Ratio(-3, 10), 6);
        }

        [Fact]
        public void Armor_UsesTheEffectivenessWeights()
        {
            // Base 10/20/10/10 -> 340 + 840 + 120 + 120 = 1420; modified body +10 -> +420.
            double factor = ModifierFactor.Armor(10, 30, 10, 10, 10, 20, 10, 10);

            Assert.Equal((340.0 + 1260 + 120 + 120) / 1420.0, factor, 6);
        }

        [Fact]
        public void Armor_ArmorlessBase_IsNeutral()
        {
            Assert.Equal(1.0, ModifierFactor.Armor(0, 0, 0, 0, 0, 0, 0, 0), 6);
        }

        [Fact]
        public void Melee_TakesTheBetterOfSwingAndThrust()
        {
            // Base swing 100 / thrust 80; modifier lifts swing to 120.
            Assert.Equal(1.2, ModifierFactor.Melee(120, 80, 100, 80), 6);
        }

        [Fact]
        public void Melee_ModifierOnlyTouchesTheWeakerAttack_IsNeutral()
        {
            Assert.Equal(1.0, ModifierFactor.Melee(100, 90, 100, 80), 6);
        }

        [Fact]
        public void Product_ScalesWithBothStats()
        {
            // Missile damage 10 -> 12 and speed 50 -> 55.
            Assert.Equal(12.0 * 55 / (10 * 50), ModifierFactor.Product(12, 55, 10, 50), 6);
        }

        [Fact]
        public void Mount_MatchesTheVanillaFormulaRatio()
        {
            // eff ~ (charge*speed + maneuver*speed + body) * hitPoints
            double factor = ModifierFactor.Mount(10, 40, 30, 200, 10, 40, 30, 180, 500);

            Assert.Equal(200.0 / 180.0, factor, 6);
        }

        [Fact]
        public void Mount_SpeedBonusRaisesTheFactor()
        {
            double baseFactor = ModifierFactor.Mount(10, 40, 30, 200, 10, 40, 30, 200, 500);
            double faster = ModifierFactor.Mount(10, 44, 30, 200, 10, 40, 30, 200, 500);

            Assert.Equal(1.0, baseFactor, 6);
            Assert.True(faster > 1.0);
        }
    }
}
