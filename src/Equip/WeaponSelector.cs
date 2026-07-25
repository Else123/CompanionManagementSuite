using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Suitability;

namespace CompanionSuite.Equip
{
    /// <summary>
    /// Picks the weapons an archetype should carry, in priority order, filling at most the four
    /// vanilla weapon slots. Ranged roles are only given their bow/crossbow when matching ammunition
    /// is also available; otherwise the role falls back to a melee loadout.
    /// </summary>
    public sealed class WeaponSelector : IWeaponSelector
    {
        private const int MaxWeaponSlots = 4;

        public IReadOnlyList<ItemView> SelectWeapons(
            CombatArchetype archetype,
            IReadOnlyList<ItemView> candidates,
            IHeroStats hero)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return new List<ItemView>();
            }

            var usable = candidates.Where(item => ArmorSelector.IsUsable(item, hero)).ToList();
            var used = new HashSet<string>();

            List<ItemView> result;
            switch (archetype)
            {
                case CombatArchetype.Bow:
                    result = BuildRangedLoadout(usable, used, ItemCategory.Bow, ItemCategory.Arrows);
                    break;
                case CombatArchetype.Crossbow:
                    result = BuildRangedLoadout(usable, used, ItemCategory.Crossbow, ItemCategory.Bolts);
                    break;
                case CombatArchetype.Skirmisher:
                    result = BuildSkirmisherLoadout(usable, used);
                    break;
                case CombatArchetype.Cavalry:
                    result = BuildCavalryLoadout(usable, used);
                    break;
                case CombatArchetype.HorseArcher:
                    result = BuildHorseArcherLoadout(usable, used);
                    break;
                default:
                    // Infantry and Undefined both just want the best usable melee weapons, defensively.
                    result = BuildMeleeLoadout(usable, used);
                    break;
            }

            return result.Count > MaxWeaponSlots ? result.GetRange(0, MaxWeaponSlots) : result;
        }

        /// <summary>
        /// Bow/Crossbow role: the ranged weapon is only worth carrying together with its ammunition.
        /// Without matching ammo it is dead weight, so the role falls back to a melee loadout instead.
        /// </summary>
        private static List<ItemView> BuildRangedLoadout(
            List<ItemView> usable,
            HashSet<string> used,
            ItemCategory rangedCategory,
            ItemCategory ammoCategory)
        {
            var result = new List<ItemView>();

            ItemView ranged = Best(usable, rangedCategory, used);
            ItemView ammo = ranged != null ? Best(usable, ammoCategory, used) : null;

            if (ranged == null || ammo == null)
            {
                result.AddRange(BuildMeleeLoadout(usable, used));
                return result;
            }

            Take(result, used, ranged);
            Take(result, used, ammo);
            AddSidearm(usable, used, result);
            AddShieldIfRoom(usable, used, result);
            return result;
        }

        /// <summary>Skirmisher role: up to two distinct thrown stacks, a melee sidearm, and a shield.</summary>
        private static List<ItemView> BuildSkirmisherLoadout(List<ItemView> usable, HashSet<string> used)
        {
            var result = new List<ItemView>();

            ItemView firstThrown = Best(usable, ItemCategory.Thrown, used);
            if (firstThrown != null)
            {
                Take(result, used, firstThrown);
            }

            ItemView secondThrown = Best(usable, ItemCategory.Thrown, used);
            if (secondThrown != null && result.Count < MaxWeaponSlots)
            {
                Take(result, used, secondThrown);
            }

            AddSidearm(usable, used, result);
            AddShieldIfRoom(usable, used, result);
            return result;
        }

        /// <summary>
        /// Cavalry role: a couched lance (Polearm) is preferred over a one-handed melee weapon, plus a
        /// shield and a melee sidearm. The shield is added unconditionally here - unlike the infantry
        /// role, which only takes one alongside a one-handed weapon - because a lancer switches to
        /// sword-and-shield once the charge is over; weapon slots are alternatives, not simultaneous.
        /// </summary>
        private static List<ItemView> BuildCavalryLoadout(List<ItemView> usable, HashSet<string> used)
        {
            var result = new List<ItemView>();

            ItemView primary = Best(usable, ItemCategory.Polearm, used) ?? Best(usable, ItemCategory.OneHandedWeapon, used);
            if (primary != null)
            {
                Take(result, used, primary);
            }

            AddShieldIfRoom(usable, used, result);

            // A lance is useless in a melee: keep a close-quarters weapon in a spare slot.
            AddSidearm(usable, used, result);
            return result;
        }

        /// <summary>
        /// Horse archer role: bow plus arrows plus a one-handed sidearm. Falls back to a melee sidearm
        /// (following the same ammo rule as the foot Bow role) if no arrows are available.
        /// </summary>
        private static List<ItemView> BuildHorseArcherLoadout(List<ItemView> usable, HashSet<string> used)
        {
            var result = new List<ItemView>();

            ItemView bow = Best(usable, ItemCategory.Bow, used);
            ItemView arrows = bow != null ? Best(usable, ItemCategory.Arrows, used) : null;

            if (bow != null && arrows != null)
            {
                Take(result, used, bow);
                Take(result, used, arrows);
            }

            AddSidearm(usable, used, result);
            return result;
        }

        /// <summary>
        /// Melee loadout used by Infantry, Undefined, and as the fallback when a ranged role has no
        /// usable ammunition: the best melee weapon, a shield if it is one-handed, then the next-best
        /// melee weapon to fill remaining room.
        /// </summary>
        private static List<ItemView> BuildMeleeLoadout(List<ItemView> usable, HashSet<string> used)
        {
            var result = new List<ItemView>();

            ItemView primary = BestMelee(usable, used);
            if (primary == null)
            {
                return result;
            }

            Take(result, used, primary);

            if (primary.Category == ItemCategory.OneHandedWeapon)
            {
                AddShieldIfRoom(usable, used, result);
            }

            if (result.Count < MaxWeaponSlots)
            {
                ItemView secondary = BestMelee(usable, used);
                if (secondary != null)
                {
                    Take(result, used, secondary);
                }
            }

            return result;
        }

        private static void AddSidearm(List<ItemView> usable, HashSet<string> used, List<ItemView> result)
        {
            if (result.Count >= MaxWeaponSlots)
            {
                return;
            }

            ItemView sidearm = Best(usable, ItemCategory.OneHandedWeapon, used)
                ?? Best(usable, ItemCategory.TwoHandedWeapon, used)
                ?? Best(usable, ItemCategory.Polearm, used);

            if (sidearm != null)
            {
                Take(result, used, sidearm);
            }
        }

        private static void AddShieldIfRoom(List<ItemView> usable, HashSet<string> used, List<ItemView> result)
        {
            if (result.Count >= MaxWeaponSlots)
            {
                return;
            }

            ItemView shield = Best(usable, ItemCategory.Shield, used);
            if (shield != null)
            {
                Take(result, used, shield);
            }
        }

        private static void Take(List<ItemView> result, HashSet<string> used, ItemView item)
        {
            result.Add(item);
            used.Add(item.ItemId);
        }

        private static ItemView BestMelee(List<ItemView> usable, HashSet<string> used)
        {
            ItemView best = null;
            for (int i = 0; i < usable.Count; i++)
            {
                ItemView candidate = usable[i];
                if (!IsMelee(candidate.Category) || used.Contains(candidate.ItemId))
                {
                    continue;
                }

                if (best == null || IsBetter(candidate, best))
                {
                    best = candidate;
                }
            }

            return best;
        }

        private static bool IsMelee(ItemCategory category)
        {
            return category == ItemCategory.OneHandedWeapon
                || category == ItemCategory.TwoHandedWeapon
                || category == ItemCategory.Polearm;
        }

        private static ItemView Best(List<ItemView> usable, ItemCategory category, HashSet<string> used)
        {
            ItemView best = null;
            for (int i = 0; i < usable.Count; i++)
            {
                ItemView candidate = usable[i];
                if (candidate.Category != category || used.Contains(candidate.ItemId))
                {
                    continue;
                }

                if (best == null || IsBetter(candidate, best))
                {
                    best = candidate;
                }
            }

            return best;
        }

        private static bool IsBetter(ItemView candidate, ItemView current)
        {
            if (candidate.Effectiveness != current.Effectiveness)
            {
                return candidate.Effectiveness > current.Effectiveness;
            }

            if (candidate.Tier != current.Tier)
            {
                return candidate.Tier > current.Tier;
            }

            return string.CompareOrdinal(candidate.ItemId, current.ItemId) < 0;
        }
    }
}
