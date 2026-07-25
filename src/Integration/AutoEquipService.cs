using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Decides who gets equipped and when. Automation is per hero and per facet: only heroes whose
    /// equip facet is set to <see cref="AutomationLevel.Auto"/> are touched by the automatic pass,
    /// while the manual command equips regardless of level. The player hero is never equipped
    /// automatically - the player builds their own character - but can be equipped on demand.
    /// </summary>
    public sealed class AutoEquipService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly EquipApplier _applier;

        public AutoEquipService(CompanionSuiteBehavior behavior, EquipApplier applier)
        {
            _behavior = behavior;
            _applier = applier;
        }

        /// <summary>
        /// Automatic pass, triggered when the inventory screen opens. Only heroes opted into
        /// <see cref="AutomationLevel.Auto"/> are equipped; the player hero is always skipped.
        /// </summary>
        public int RunAutomaticPass()
        {
            // An inventory screen can be pushed outside an active campaign (other mods, custom battle);
            // without a campaign there is no player clan to manage.
            if (Campaign.Current == null)
            {
                return 0;
            }

            int changed = 0;
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (hero == Hero.MainHero)
                {
                    continue;
                }

                CompanionProfile profile = _behavior.GetProfile(hero);
                if (profile.EquipAutomation != AutomationLevel.Auto)
                {
                    continue;
                }

                changed += EquipWithProfile(hero, profile);
            }

            return changed;
        }

        /// <summary>Equip a single hero on explicit player command, whatever its automation level.</summary>
        public int EquipNow(Hero hero)
        {
            return hero == null ? 0 : EquipWithProfile(hero, _behavior.GetProfile(hero));
        }

        /// <summary>Equip every managed hero on explicit player command, including the player hero.</summary>
        public int EquipAllNow()
        {
            int changed = 0;
            foreach (Hero hero in new List<Hero>(_behavior.ManagedHeroes()))
            {
                changed += EquipNow(hero);
            }

            return changed;
        }

        private int EquipWithProfile(Hero hero, CompanionProfile profile)
        {
            CombatArchetype archetype = profile.Archetype;
            if (archetype == CombatArchetype.Undefined)
            {
                // Nothing pinned yet: fall back to the live suggestion so a fresh companion still
                // gets sensible gear instead of being skipped.
                archetype = _behavior.SuggestArchetype(hero).Archetype;
            }

            return _applier.EquipHero(hero, archetype);
        }
    }
}
