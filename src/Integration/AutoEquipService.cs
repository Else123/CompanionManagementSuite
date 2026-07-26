using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Equip;
using CompanionSuite.Persistence;
using CompanionSuite.Suitability;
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

            return Guarded("automatic equip pass (inventory opened)", () =>
            {
                int changed = 0;
                int skippedNotAuto = 0;
                foreach (Hero hero in _behavior.ManagedHeroes())
                {
                    if (hero == Hero.MainHero)
                    {
                        SuiteLog.Line("skipping player hero - never equipped automatically");
                        continue;
                    }

                    if (!HeroEligibility.IsInMainParty(hero))
                    {
                        SuiteLog.Trace("skipped " + hero.Name + " - not travelling with the party");
                        continue;
                    }

                    CompanionProfile profile = _behavior.GetProfile(hero);
                    if (profile.EquipAutomation != AutomationLevel.Auto)
                    {
                        skippedNotAuto++;
                        SuiteLog.Trace("skipped " + hero.Name + " - auto-equip is "
                            + profile.EquipAutomation + ", not Auto");
                        continue;
                    }

                    changed += EquipWithProfile(hero, profile);
                }

                SuiteLog.Line("heroes not opted into auto-equip: " + skippedNotAuto
                    + (skippedNotAuto > 0
                        ? " (turn it on per hero via Alt+A -> hero -> Auto-equip)"
                        : string.Empty));
                return changed;
            });
        }

        /// <summary>
        /// Whether a hero can be equipped at all. Gear comes out of the main party's inventory, so a
        /// hero who is not travelling with it cannot be reached - equipping a governor two provinces
        /// away would teleport the items to them.
        /// </summary>
        public static bool CanEquip(Hero hero)
        {
            return HeroEligibility.IsInMainParty(hero);
        }

        /// <summary>Equip a single hero on explicit player command, whatever its automation level.</summary>
        public int EquipNow(Hero hero)
        {
            if (hero == null)
            {
                return 0;
            }

            if (!CanEquip(hero))
            {
                SuiteLog.Line("cannot equip " + hero.Name + " - not travelling with the party");
                return 0;
            }

            return Guarded("manual equip: " + hero.Name, () => EquipWithProfile(hero, _behavior.GetProfile(hero)));
        }

        /// <summary>
        /// Equip every hero travelling with the party on explicit player command, including the
        /// player hero.
        /// </summary>
        public int EquipAllNow()
        {
            return Guarded("manual equip: everyone", () =>
            {
                int changed = 0;
                int skippedAway = 0;
                foreach (Hero hero in new List<Hero>(_behavior.ManagedHeroes()))
                {
                    if (!CanEquip(hero))
                    {
                        skippedAway++;
                        SuiteLog.Trace("skipped " + hero.Name + " - not travelling with the party");
                        continue;
                    }

                    changed += EquipWithProfile(hero, _behavior.GetProfile(hero));
                }

                if (skippedAway > 0)
                {
                    SuiteLog.Line("heroes away from the party (governors, own parties): " + skippedAway);
                }

                return changed;
            });
        }

        /// <summary>
        /// Runs a pass inside a logged section, turning any fault into a log entry instead of an
        /// unexplained crash mid-game - the whole point of a playtest trace.
        /// </summary>
        private static int Guarded(string what, Func<int> pass)
        {
            SuiteLog.Section(what);
            try
            {
                int changed = pass();
                SuiteLog.EndSection("total slots changed: " + changed);
                return changed;
            }
            catch (Exception ex)
            {
                SuiteLog.Error(what, ex);
                SuiteLog.EndSection("aborted after error");
                return 0;
            }
        }

        private int EquipWithProfile(Hero hero, CompanionProfile profile)
        {
            CombatArchetype archetype = profile.Archetype;
            string source = profile.ArchetypeSource == ValueSource.ManualOverride ? "manual override" : "suggested";
            if (archetype == CombatArchetype.Undefined)
            {
                // Nothing pinned yet: fall back to the live suggestion so a fresh companion still
                // gets sensible gear instead of being skipped.
                ArchetypeSuggestion suggestion = _behavior.SuggestArchetype(hero);
                archetype = suggestion.Archetype;
                source = "live suggestion (" + suggestion.Reason + ")";
            }

            SuiteLog.Line(hero.Name + ": archetype " + archetype + " from " + source
                + ", equip automation " + profile.EquipAutomation);

            return _applier.EquipHero(hero, archetype);
        }
    }
}
