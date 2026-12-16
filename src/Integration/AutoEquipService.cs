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

            return Guarded("automatic equip pass (inventory opened)", true, () =>
            {
                int changed = 0;
                int skippedNotAuto = 0;
                foreach (Hero hero in _behavior.ManagedHeroes())
                {
                    if (hero == Hero.MainHero)
                    {
                        SuiteLog.Trace("skipping player hero - never equipped automatically");
                        continue;
                    }

                    // Away heroes are out of this pass's scope; AwayEquipService owns their skip line.
                    if (!HeroEligibility.IsInMainParty(hero))
                    {
                        continue;
                    }

                    CompanionProfile profile = _behavior.GetProfile(hero);
                    if (profile.EquipAutomation != AutomationLevel.Auto)
                    {
                        skippedNotAuto++;
                        SuiteLog.Skip("equip", hero.Name.ToString(), "auto-equip is " + profile.EquipAutomation + ", not Auto");
                        continue;
                    }

                    changed += EquipWithProfile(hero, profile, "inventory");
                }

                SuiteLog.Trace("heroes not opted into auto-equip: " + skippedNotAuto
                    + (skippedNotAuto > 0
                        ? " (turn it on per hero via Alt+A -> hero -> Auto-equip)"
                        : string.Empty));
                return changed;
            });
        }

        /// <summary>
        /// Daily pass: one equip pass for every Auto hero travelling with the main party, on the same
        /// rules as the inventory-open pass (never the player hero, never locked items, never a
        /// downgrade). Reports each hero's changed slots in <paramref name="changes"/> for the day's
        /// single summary line; no UI of its own.
        /// </summary>
        public int RunDailyPass(List<EquipChange> changes)
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            return Guarded("automatic equip pass (daily)", true, () =>
            {
                int total = 0;
                int checkedHeroes = 0;
                foreach (Hero hero in new List<Hero>(_behavior.ManagedHeroes()))
                {
                    if (hero == Hero.MainHero)
                    {
                        continue;
                    }

                    // Away heroes are out of this pass's scope; AwayEquipService owns their skip line.
                    if (!HeroEligibility.IsInMainParty(hero))
                    {
                        continue;
                    }

                    CompanionProfile profile = _behavior.GetProfile(hero);
                    if (profile.EquipAutomation != AutomationLevel.Auto)
                    {
                        SuiteLog.Skip("equip", hero.Name.ToString(), "auto-equip is " + profile.EquipAutomation + ", not Auto");
                        continue;
                    }

                    checkedHeroes++;
                    int changed = EquipWithProfile(hero, profile, "daily");
                    if (changed > 0)
                    {
                        total += changed;
                        changes.Add(new EquipChange(hero.Name.ToString(), changed));
                    }
                }

                SuiteLog.Decision("equip", "daily pass", checkedHeroes + " hero(es) checked", total + " slot(s) changed", null, null);
                return total;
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
                SuiteLog.Skip("equip", hero.Name.ToString(), "manual equip refused: not travelling with the party");
                return 0;
            }

            return Guarded("manual equip: " + hero.Name, false, () => EquipWithProfile(hero, _behavior.GetProfile(hero), "manual"));
        }

        /// <summary>
        /// Equip every hero travelling with the party on explicit player command, including the
        /// player hero.
        /// </summary>
        public int EquipAllNow()
        {
            return Guarded("manual equip: everyone", false, () =>
            {
                int changed = 0;
                int skippedAway = 0;
                foreach (Hero hero in new List<Hero>(_behavior.ManagedHeroes()))
                {
                    if (!CanEquip(hero))
                    {
                        skippedAway++;
                        SuiteLog.Skip("equip", hero.Name.ToString(), "not travelling with the party");
                        continue;
                    }

                    changed += EquipWithProfile(hero, _behavior.GetProfile(hero), "manual");
                }

                if (skippedAway > 0)
                {
                    SuiteLog.Trace("heroes away from the party (governors, own parties): " + skippedAway);
                }

                return changed;
            });
        }

        /// <summary>
        /// Runs a pass inside a logged section, turning any fault into a log entry instead of an
        /// unexplained crash mid-game - the whole point of a playtest trace.
        /// </summary>
        private static int Guarded(string what, bool quietWhenUnchanged, Func<int> pass)
        {
            using (PassScope scope = SuiteLog.Pass(what, quietWhenUnchanged))
            {
                try
                {
                    int changed = pass();
                    scope.Complete(changed > 0, "total slots changed: " + changed);
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error(what, ex);
                    SuiteLog.Count("equip", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
            }
        }

        private int EquipWithProfile(Hero hero, CompanionProfile profile, string trigger)
        {
            string source;
            CombatArchetype archetype = ResolveArchetype(hero, profile, out source);

            SuiteLog.Trace(hero.Name + ": archetype " + archetype + " from " + source
                + ", equip automation " + profile.EquipAutomation);

            return _applier.EquipHero(hero, archetype, trigger);
        }

        /// <summary>
        /// The role a hero is equipped as: the pinned archetype, else the live suggestion (skills change),
        /// with a fallback role for a hero without any weapon skill instead of skipping them. Shared with
        /// the away pass so both equip the same way.
        /// </summary>
        internal CombatArchetype ResolveArchetype(Hero hero, CompanionProfile profile, out string source)
        {
            CombatArchetype archetype = profile.Archetype;
            source = "pinned";
            if (profile.ArchetypeSource != ValueSource.ManualOverride || archetype == CombatArchetype.Undefined)
            {
                ArchetypeSuggestion suggestion = ArchetypeFallback.Resolve(
                    _behavior.ApplySuggestion(hero), new HeroStatsAdapter(hero));
                archetype = suggestion.Archetype;
                source = "live suggestion (" + suggestion.Reason + ")";
            }

            return archetype;
        }
    }
}
