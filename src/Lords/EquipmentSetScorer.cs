using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Equip;

namespace CompanionSuite.Lords
{
    /// <summary>
    /// Scores a candidate equipment set against a combat role. Vanilla picks a lord's gear at random
    /// from the culture-appropriate templates, which is why lords so often carry kit that has nothing
    /// to do with their skills. This ranks the same templates by how well they fit instead.
    ///
    /// Pure and game-free: the caller reduces an equipment set to the item categories it contains.
    /// </summary>
    public sealed class EquipmentSetScorer
    {
        /// <summary>
        /// How well a set of item categories serves the archetype. Higher is better; sets missing the
        /// role's defining weapon score zero, so a random mismatch never beats a real fit.
        /// </summary>
        public int Score(CombatArchetype archetype, IReadOnlyCollection<ItemCategory> categories)
        {
            if (categories == null || categories.Count == 0 || archetype == CombatArchetype.Undefined)
            {
                return 0;
            }

            var present = new HashSet<ItemCategory>(categories);
            switch (archetype)
            {
                case CombatArchetype.Bow:
                    return RangedScore(present, ItemCategory.Bow, ItemCategory.Arrows, mounted: false);
                case CombatArchetype.Crossbow:
                    return RangedScore(present, ItemCategory.Crossbow, ItemCategory.Bolts, mounted: false);
                case CombatArchetype.HorseArcher:
                    return RangedScore(present, ItemCategory.Bow, ItemCategory.Arrows, mounted: true);
                case CombatArchetype.Skirmisher:
                    return ThrownScore(present);
                case CombatArchetype.MountedSkirmisher:
                    return MountedThrownScore(present);
                case CombatArchetype.Cavalry:
                    return CavalryScore(present);
                default:
                    return InfantryScore(present);
            }
        }

        private static int RangedScore(HashSet<ItemCategory> present, ItemCategory weapon, ItemCategory ammo, bool mounted)
        {
            if (!present.Contains(weapon))
            {
                return 0;
            }

            // A ranged weapon without ammunition is dead weight, so ammunition counts heavily.
            int score = 10;
            if (present.Contains(ammo))
            {
                score += 6;
            }

            score += MountScore(present, mounted);
            if (present.Contains(ItemCategory.OneHandedWeapon))
            {
                score += 2;
            }

            return score;
        }

        private static int ThrownScore(HashSet<ItemCategory> present)
        {
            if (!present.Contains(ItemCategory.Thrown))
            {
                return 0;
            }

            int score = 10;
            if (present.Contains(ItemCategory.OneHandedWeapon))
            {
                score += 3;
            }

            if (present.Contains(ItemCategory.Shield))
            {
                score += 2;
            }

            return score;
        }

        private static int MountedThrownScore(HashSet<ItemCategory> present)
        {
            // Like HorseArcher: the defining weapon plus a mount that counts fully.
            int score = ThrownScore(present);
            return score == 0 ? 0 : score + MountScore(present, mounted: true);
        }

        private static int CavalryScore(HashSet<ItemCategory> present)
        {
            if (!present.Contains(ItemCategory.Mount))
            {
                return 0;
            }

            int score = 10;
            if (present.Contains(ItemCategory.Polearm))
            {
                score += 5;
            }

            if (present.Contains(ItemCategory.OneHandedWeapon))
            {
                score += 3;
            }

            if (present.Contains(ItemCategory.Shield))
            {
                score += 2;
            }

            if (present.Contains(ItemCategory.MountHarness))
            {
                score += 1;
            }

            return score;
        }

        private static int InfantryScore(HashSet<ItemCategory> present)
        {
            int score = 0;
            if (present.Contains(ItemCategory.OneHandedWeapon))
            {
                score += 8;
            }

            if (present.Contains(ItemCategory.TwoHandedWeapon))
            {
                score += 6;
            }

            if (present.Contains(ItemCategory.Polearm))
            {
                score += 4;
            }

            if (present.Contains(ItemCategory.Shield))
            {
                score += 3;
            }

            return score;
        }

        private static int MountScore(HashSet<ItemCategory> present, bool mounted)
        {
            bool hasMount = present.Contains(ItemCategory.Mount);
            if (mounted)
            {
                return hasMount ? 6 : 0;
            }

            // A foot role does not need a horse, but carrying one is no drawback either.
            return hasMount ? 1 : 0;
        }
    }
}
