using CompanionSuite.Core;
using CompanionSuite.UI;
using Xunit;

namespace CompanionSuite.Tests
{
    public class RoleBadgeTests
    {
        [Fact]
        public void UndefinedRole_GetsNoBadge()
        {
            Assert.Equal("Lyn", RoleBadge.Decorate("Lyn", CombatArchetype.Undefined));
            Assert.Null(RoleBadge.Tag(CombatArchetype.Undefined));
        }

        [Fact]
        public void KnownRole_IsPrefixed()
        {
            Assert.Equal("[Bow] Lyn", RoleBadge.Decorate("Lyn", CombatArchetype.Bow));
            Assert.Equal("[HA] Asugan", RoleBadge.Decorate("Asugan", CombatArchetype.HorseArcher));
        }

        [Fact]
        public void DecorateIsIdempotentOnTheHeroName()
        {
            // The UI refreshes repeatedly; decorating always starts from the hero's own name, so the
            // prefix can never stack into "[Inf] [Inf] Ira".
            string once = RoleBadge.Decorate("Ira", CombatArchetype.Infantry);
            string twice = RoleBadge.Decorate("Ira", CombatArchetype.Infantry);
            Assert.Equal(once, twice);
            Assert.Equal("[Inf] Ira", twice);
        }

        [Fact]
        public void EveryAssignableRoleHasATag()
        {
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.Infantry));
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.Bow));
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.Crossbow));
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.Cavalry));
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.HorseArcher));
            Assert.NotNull(RoleBadge.Tag(CombatArchetype.Skirmisher));
            Assert.Equal("[MSkir] Lyn", RoleBadge.Decorate("Lyn", CombatArchetype.MountedSkirmisher));
        }

        [Fact]
        public void EveryDefinedRoleExceptUndefinedHasATag()
        {
            foreach (CombatArchetype archetype in System.Enum.GetValues(typeof(CombatArchetype)))
            {
                if (archetype == CombatArchetype.Undefined)
                {
                    continue;
                }

                Assert.False(string.IsNullOrEmpty(RoleBadge.Tag(archetype)), archetype + " has no badge tag");
            }
        }
    }
}
