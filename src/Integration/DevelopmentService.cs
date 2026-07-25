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
            return hero == null
                ? new List<string>()
                : _applier.Preview(hero, ArchetypeOf(hero));
        }

        /// <summary>Develop one hero on explicit player command, whatever the automation level.</summary>
        public int DevelopNow(Hero hero)
        {
            if (hero == null)
            {
                return 0;
            }

            return Guarded("manual development: " + hero.Name, () => _applier.Apply(hero, ArchetypeOf(hero)));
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

            return Guarded("automatic development pass", () =>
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
                        continue;
                    }

                    if (level == AutomationLevel.Suggest)
                    {
                        LogSuggestion(hero);
                        continue;
                    }

                    if (!AllowIrreversibleAutomation)
                    {
                        SuiteLog.Trace("skipped " + hero.Name
                            + " - set to Auto but irreversible automation is disabled globally");
                        continue;
                    }

                    changed += _applier.Apply(hero, ArchetypeOf(hero));
                }

                return changed;
            });
        }

        private void LogSuggestion(Hero hero)
        {
            IReadOnlyList<string> preview = _applier.Preview(hero, ArchetypeOf(hero));
            if (preview.Count == 0)
            {
                return;
            }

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

        private static int Guarded(string what, Func<int> pass)
        {
            SuiteLog.Section(what);
            try
            {
                int changed = pass();
                SuiteLog.EndSection("total development changes: " + changed);
                return changed;
            }
            catch (Exception ex)
            {
                SuiteLog.Error(what, ex);
                SuiteLog.EndSection("aborted after error");
                return 0;
            }
        }
    }
}
