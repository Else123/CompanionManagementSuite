using System.Collections.Generic;
using CompanionSuite.Config;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Core;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// CS-3: the automatic development pass spends a companion's points only when the global
    /// irreversible-automation switch is on, and never touches the main hero. Phase (a) runs with the
    /// switch off, phase (b) with it on, on the same companion.
    /// </summary>
    public sealed class DevelopmentGuardScenario : IScenario
    {
        private const string BlockedLogText = "irreversible automation is disabled globally";

        public string Id => "companion.development-guard";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            CompanionSuiteMcmSettings settings = CompanionSuiteMcmSettings.Instance;
            ctx.Check("setup.mcm", settings != null, "CompanionSuiteMcmSettings.Instance != null", settings != null ? "ok" : "null");
            if (settings == null)
            {
                yield break;
            }

            Hero companion = CompanionFixture.Hire(ctx, "D");
            if (!CompanionFixture.CheckJoined(ctx, companion, "D"))
            {
                yield break;
            }

            Hero mainHero = Hero.MainHero;
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();

            // The main hero is the player's own: what the test changes on it is put back in the
            // finally, which runs synchronously with no yield.
            int mainUnspentFocus = mainHero.HeroDeveloper.UnspentFocusPoints;
            int mainUnspentAttributes = mainHero.HeroDeveloper.UnspentAttributePoints;
            CompanionProfile mainProfile = behavior.GetProfile(mainHero);
            try
            {
                CompanionFixture.GivePoints(companion, 3, 1);
                CompanionFixture.GivePoints(mainHero, 2, 1);
                EnableAutoDevelopment(behavior, companion);
                EnableAutoDevelopment(behavior, mainHero);

                // Without room to grow, phase (b) could not tell "guard works" from "nothing to spend".
                string headroom = HeadroomProblem(companion);
                ctx.Check("setup.d-headroom", headroom == null,
                    "an attribute below the maximum and a skill that takes focus", headroom ?? "ok");
                if (headroom != null)
                {
                    yield break;
                }

                yield return ScenarioStep.Ticks(1);

                // The instance values are fixed for the test and put back afterwards, so the player's
                // configuration is untouched whatever the checks say.
                bool allow = settings.AllowIrreversibleAutomation;
                bool verbose = settings.VerboseLog;
                bool focus = settings.SpendFocusPoints;
                bool attributes = settings.SpendAttributePoints;
                try
                {
                    RunPhase(ctx, settings, "a", false, companion, mainHero);
                    RunPhase(ctx, settings, "b", true, companion, mainHero);
                }
                finally
                {
                    settings.AllowIrreversibleAutomation = allow;
                    settings.VerboseLog = verbose;
                    settings.SpendFocusPoints = focus;
                    settings.SpendAttributePoints = attributes;
                    SettingsBridge.Apply();
                }
            }
            finally
            {
                mainHero.HeroDeveloper.UnspentFocusPoints = mainUnspentFocus;
                mainHero.HeroDeveloper.UnspentAttributePoints = mainUnspentAttributes;
                behavior.SetProfile(mainHero, mainProfile);
            }
        }

        /// <summary>Null when the hero has an attribute that can grow and a skill that takes focus, else the reason.</summary>
        private static string HeadroomProblem(Hero hero)
        {
            int maxAttribute = Campaign.Current.Models.CharacterDevelopmentModel.MaxAttribute;
            bool attributeRoom = false;
            foreach (CharacterAttribute attribute in Attributes.All)
            {
                attributeRoom |= hero.GetAttributeValue(attribute) < maxAttribute;
            }

            bool focusRoom = false;
            foreach (SkillObject skill in Skills.All)
            {
                focusRoom |= hero.HeroDeveloper.CanAddFocusToSkill(skill);
            }

            if (attributeRoom && focusRoom)
            {
                return null;
            }

            return (attributeRoom ? "attribute room" : "all attributes at maximum") + ", "
                + (focusRoom ? "focus room" : "no skill takes focus");
        }

        private static void RunPhase(IScenarioContext ctx, CompanionSuiteMcmSettings settings, string phase,
            bool allow, Hero companion, Hero mainHero)
        {
            settings.AllowIrreversibleAutomation = allow;
            settings.VerboseLog = true;
            settings.SpendFocusPoints = true;
            settings.SpendAttributePoints = true;
            SettingsBridge.Apply();

            // Apply() swallows its own errors, so prove that the values arrived.
            // In phase (a) this proves little when the static default is already false: it only shows
            // that Apply() did not flip it. Phase (b) is the one that shows the value really arrives.
            bool bridged = DevelopmentService.AllowIrreversibleAutomation == allow;
            ctx.Check(phase + ".bridge", bridged, "DevelopmentService.AllowIrreversibleAutomation == " + allow,
                DevelopmentService.AllowIrreversibleAutomation.ToString());

            long logOffset = CompanionFixture.LogLength();
            DevelopmentState companionBefore = DevelopmentState.Of(companion);
            DevelopmentState mainBefore = DevelopmentState.Of(mainHero);

            int changed = SuiteServices.DevelopmentService.RunAutomaticPass();

            DevelopmentState companionAfter = DevelopmentState.Of(companion);
            DevelopmentState mainAfter = DevelopmentState.Of(mainHero);

            if (allow)
            {
                // The hero is generated at random, so only stable texts are reported, never its numbers.
                int measured = companionAfter.ChangesSince(companionBefore);
                ctx.Check(phase + ".changed", changed == measured,
                    "equal to the measured change (focus + attributes + perks)",
                    changed == measured ? "equal" : changed + " vs " + measured);
                ctx.Check(phase + ".changed-positive", changed > 0, "> 0", changed > 0 ? "ok" : "0");

                // setup.d-headroom proved there is room for the 3 focus and 1 attribute point handed
                // out, so none may be left over.
                bool spent = companionAfter.UnspentFocus == 0 && companionAfter.UnspentAttributes == 0;
                ctx.Check(phase + ".points-spent", spent, "no unspent focus or attribute points left",
                    spent ? "ok" : companionAfter.UnspentFocus + " focus, " + companionAfter.UnspentAttributes + " attribute point(s) left");
            }
            else
            {
                ctx.Check(phase + ".changed", changed == 0, "0", changed.ToString());
                ctx.Check(phase + ".companion-unchanged", companionAfter.Equals(companionBefore),
                    "no change", companionAfter.DifferencesFrom(companionBefore));

                string appended = CompanionFixture.ReadLogSince(logOffset);
                bool logged = appended != null && appended.Contains(BlockedLogText);
                ctx.Check(phase + ".log", logged, "log mentions '" + BlockedLogText + "'",
                    appended == null ? "no mod log file" : (logged ? "ok" : "not found in " + appended.Length + " appended chars"));
            }

            ctx.Check(phase + ".mainhero-unchanged", mainAfter.Equals(mainBefore),
                "no change", mainAfter.DifferencesFrom(mainBefore));
        }

        /// <summary>Auto development with a pinned Infantry archetype; the main hero gets it too, so a leak would show.</summary>
        private static void EnableAutoDevelopment(CompanionSuiteBehavior behavior, Hero hero)
        {
            CompanionProfile profile = behavior.GetProfile(hero);
            profile.DevelopmentAutomation = AutomationLevel.Auto;
            profile.SetManualArchetype(CombatArchetype.Infantry);
            behavior.SetProfile(hero, profile);
        }

        /// <summary>What development can change on a hero: free points, spent focus and attributes, perks.</summary>
        private struct DevelopmentState
        {
            private int _unspentFocus;
            private int _unspentAttributes;
            private int _focus;
            private int _attributes;
            private int _perks;

            public int UnspentFocus => _unspentFocus;

            public int UnspentAttributes => _unspentAttributes;

            public static DevelopmentState Of(Hero hero)
            {
                var state = new DevelopmentState
                {
                    _unspentFocus = hero.HeroDeveloper.UnspentFocusPoints,
                    _unspentAttributes = hero.HeroDeveloper.UnspentAttributePoints,
                };

                foreach (SkillObject skill in Skills.All)
                {
                    state._focus += hero.HeroDeveloper.GetFocus(skill);
                }

                foreach (CharacterAttribute attribute in Attributes.All)
                {
                    state._attributes += hero.GetAttributeValue(attribute);
                }

                foreach (PerkObject perk in PerkObject.All)
                {
                    if (hero.GetPerkValue(perk))
                    {
                        state._perks++;
                    }
                }

                return state;
            }

            /// <summary>Focus points, attribute points and perks gained since <paramref name="before"/>.</summary>
            public int ChangesSince(DevelopmentState before)
            {
                return (_focus - before._focus) + (_attributes - before._attributes) + (_perks - before._perks);
            }

            /// <summary>The fields that differ from <paramref name="before"/> as signed deltas, or "no change".</summary>
            public string DifferencesFrom(DevelopmentState before)
            {
                var differences = new List<string>();
                AddDifference(differences, "unspent focus", _unspentFocus - before._unspentFocus);
                AddDifference(differences, "unspent attributes", _unspentAttributes - before._unspentAttributes);
                AddDifference(differences, "focus", _focus - before._focus);
                AddDifference(differences, "attributes", _attributes - before._attributes);
                AddDifference(differences, "perks", _perks - before._perks);
                return differences.Count == 0 ? "no change" : string.Join(", ", differences);
            }

            private static void AddDifference(List<string> differences, string name, int delta)
            {
                if (delta != 0)
                {
                    differences.Add(name + " " + (delta > 0 ? "+" : string.Empty) + delta);
                }
            }
        }
    }
}
