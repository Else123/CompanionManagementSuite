using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Persistence;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Drives hero development. Unlike equipment, nothing here can be undone once applied, so the
    /// defaults are cautious: the automatic pass only touches heroes explicitly set to Auto, a global
    /// master switch gates irreversible automation entirely, and the player hero is never developed
    /// automatically.
    /// </summary>
    public sealed class DevelopmentService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly DevelopmentApplier _applier;

        public DevelopmentService(CompanionSuiteBehavior behavior, DevelopmentApplier applier)
        {
            _behavior = behavior;
            _applier = applier;
        }

        /// <summary>
        /// Master switch for irreversible automation. Off by default: spending a companion's points
        /// the wrong way cannot be corrected later, so it must be a deliberate choice.
        /// </summary>
        public static bool AllowIrreversibleAutomation { get; set; }

        /// <summary>What the suite would change for a hero, without changing anything.</summary>
        public IReadOnlyList<string> Preview(Hero hero)
        {
            return CanDevelop(hero)
                ? _applier.Preview(hero, ArchetypeOf(hero))
                : new List<string>();
        }

        /// <summary>
        /// Whether development may touch this hero at all. The player hero is excluded even on an
        /// explicit command: spending your own focus and attribute points along an archetype policy
        /// cannot be undone in a save, and building your own character is the player's job.
        /// </summary>
        public static bool CanDevelop(Hero hero)
        {
            return HeroEligibility.IsManageable(hero) && hero != Hero.MainHero;
        }

        /// <summary>Develop one hero on explicit player command, whatever the automation level.</summary>
        public int DevelopNow(Hero hero)
        {
            if (!CanDevelop(hero))
            {
                return 0;
            }

            return Guarded("manual development: " + hero.Name, false, () => _applier.Apply(hero, ArchetypeOf(hero)));
        }

        /// <summary>
        /// Automatic pass. Runs only for heroes set to Auto and only when the master switch allows
        /// irreversible automation; heroes set to Suggest are previewed into the log instead.
        /// </summary>
        public int RunAutomaticPass()
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            return Guarded("automatic development pass", true, () =>
            {
                int changed = 0;
                foreach (Hero hero in _behavior.ManagedHeroes())
                {
                    if (hero == Hero.MainHero)
                    {
                        continue;
                    }

                    AutomationLevel level = _behavior.GetProfile(hero).DevelopmentAutomation;
                    if (level == AutomationLevel.Off)
                    {
                        SuiteLog.Skip("develop", hero.Name.ToString(), "development automation is Off");
                        continue;
                    }

                    if (level == AutomationLevel.Suggest)
                    {
                        LogSuggestion(hero);
                        continue;
                    }

                    if (!AllowIrreversibleAutomation)
                    {
                        SuiteLog.Skip("develop", hero.Name.ToString(),
                            "set to Auto but irreversible automation is disabled globally");
                        continue;
                    }

                    changed += _applier.Apply(hero, ArchetypeOf(hero));
                }

                return changed;
            });
        }

        // Passes run on every inventory open; log a hero's preview only when it changed since last time.
        private readonly PreviewDedupe _previews = new PreviewDedupe();

        private void LogSuggestion(Hero hero)
        {
            IReadOnlyList<string> preview = _applier.Preview(hero, ArchetypeOf(hero), true);
            if (!_previews.ShouldLog(hero.StringId, preview))
            {
                return;
            }

            SuiteLog.Keep(); // a Suggest preview is the output the player asked for: never drop it as "nothing changed"
            SuiteLog.Line("suggestion for " + hero.Name + " (not applied - set to Suggest):");
            foreach (string line in preview)
            {
                SuiteLog.Detail(line);
            }
        }

        private CombatArchetype ArchetypeOf(Hero hero)
        {
            CompanionProfile profile = _behavior.GetProfile(hero);
            if (profile.Archetype != CombatArchetype.Undefined)
            {
                return profile.Archetype;
            }

            ArchetypeSuggestion suggestion = _behavior.SuggestArchetype(hero);
            return suggestion.Archetype;
        }

        private static int Guarded(string what, bool quietWhenUnchanged, Func<int> pass)
        {
            using (PassScope scope = SuiteLog.Pass(what, quietWhenUnchanged))
            {
                try
                {
                    int changed = pass();
                    scope.Complete(changed > 0, "total development changes: " + changed);
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error(what, ex);
                    SuiteLog.Count("develop", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
            }
        }
    }
}
