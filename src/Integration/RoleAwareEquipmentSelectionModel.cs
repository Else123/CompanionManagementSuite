using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Equip;
using CompanionSuite.Lords;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.Core;
using ItemCategory = CompanionSuite.Equip.ItemCategory;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Gives AI lords gear that matches how they actually fight.
    ///
    /// Vanilla builds the candidate list from the culture-appropriate lord templates and then calls
    /// GetRandomElement on it, so a lord's kit has no relation to their skills - a hero with 200 Bow
    /// can end up with a lance and no bow at all. This subclass keeps vanilla's candidate list and
    /// only replaces the random draw with a role-scored pick, using the same archetype logic the
    /// suite applies to companions.
    ///
    /// It extends <see cref="DefaultEquipmentSelectionModel"/> rather than the abstract base so the
    /// vanilla behaviour remains available as a fallback whenever the feature is off or no candidate
    /// scores at all.
    /// </summary>
    public sealed class RoleAwareEquipmentSelectionModel : DefaultEquipmentSelectionModel
    {
        private readonly CombatArchetypeAdvisor _archetypes = new CombatArchetypeAdvisor();
        private readonly EquipmentSetScorer _scorer = new EquipmentSetScorer();

        /// <summary>Whether lords get role-aware gear. Exposed through MCM.</summary>
        public static bool Enabled { get; set; } = true;

        public override Equipment GetEquipmentForHeroComeOfAge(Hero hero, Equipment.EquipmentType equipmentType)
        {
            return BestFor(hero, EquipmentCategories.IsLordTemplate, equipmentType, "come of age")
                ?? base.GetEquipmentForHeroComeOfAge(hero, equipmentType);
        }

        public override Equipment GetEquipmentForCompanionWhenTurningToLord(Hero companionHero, Equipment.EquipmentType equipmentType)
        {
            return BestFor(companionHero, EquipmentCategories.IsLordTemplate, equipmentType, "companion becomes lord")
                ?? base.GetEquipmentForCompanionWhenTurningToLord(companionHero, equipmentType);
        }

        public override (Equipment, Equipment) GetEquipmentsForChangingRuler(Hero newRuler, Hero oldRuler, Equipment.EquipmentType equipmentType)
        {
            (Equipment, Equipment) vanilla = base.GetEquipmentsForChangingRuler(newRuler, oldRuler, equipmentType);

            Equipment forNew = newRuler != null && newRuler != Hero.MainHero
                ? BestFor(newRuler, EquipmentCategories.IsKingdomRulerTemplate, equipmentType, "becomes ruler")
                : null;
            Equipment forOld = oldRuler != null && oldRuler != Hero.MainHero
                ? BestFor(oldRuler, EquipmentCategories.IsLordTemplate, equipmentType, "steps down as ruler")
                : null;

            return (forNew ?? vanilla.Item1, forOld ?? vanilla.Item2);
        }

        /// <summary>
        /// Best-fitting equipment set from the same pool vanilla would draw from, or null to let the
        /// base model decide (feature off, no hero, or nothing scored above zero).
        /// </summary>
        private Equipment BestFor(
            Hero hero,
            EquipmentCategories categories,
            Equipment.EquipmentType equipmentType,
            string occasion)
        {
            if (!Enabled || hero == null || hero == Hero.MainHero || hero.Culture == null)
            {
                return null;
            }

            CombatArchetype archetype = _archetypes.Suggest(new HeroStatsAdapter(hero)).Archetype;
            if (archetype == CombatArchetype.Undefined)
            {
                return null;
            }

            if (hero.IsFemale)
            {
                categories |= EquipmentCategories.IsFemaleTemplate;
            }

            Equipment best = null;
            int bestScore = 0;
            int considered = 0;

            foreach (MBEquipmentRoster roster in MBEquipmentRosterExtensions.All)
            {
                if (roster.EquipmentCulture != hero.Culture || roster.EquipmentCategories != categories)
                {
                    continue;
                }

                foreach (Equipment candidate in roster.AllEquipments)
                {
                    if (candidate.ItemEquipmentType != equipmentType)
                    {
                        continue;
                    }

                    considered++;
                    int score = _scorer.Score(archetype, CategoriesOf(candidate));
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
            }

            if (best == null)
            {
                return null;
            }

            SuiteLog.Trace("lord gear (" + occasion + "): " + hero.Name + " as " + archetype
                + " - picked set scoring " + bestScore + " out of " + considered + " candidates");

            // Return a copy, never the template instance: if any consumer assigned the reference
            // directly, later edits would mutate the shared template for every lord of that culture.
            return new Equipment(best);
        }

        private static List<ItemCategory> CategoriesOf(Equipment equipment)
        {
            var categories = new List<ItemCategory>();
            for (var index = EquipmentIndex.WeaponItemBeginSlot; index < EquipmentIndex.NumEquipmentSetSlots; index++)
            {
                ItemObject item = equipment.GetEquipmentFromSlot(index).Item;
                if (item != null)
                {
                    categories.Add(ItemViewMapper.ToView(item).Category);
                }
            }

            return categories;
        }
    }
}
