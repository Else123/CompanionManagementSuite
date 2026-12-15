using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>
    /// What the player's click on the "Autonomous" toggle does, shared by the Muster window and the Clan panel:
    /// asks once before development is switched to the irreversible Auto level, then applies the change through
    /// <see cref="LeaderSetupService"/> (which itself never asks, so tests can call it directly).
    /// </summary>
    public static class AutonomousToggle
    {
        /// <summary>Heroes with an open confirmation, so a second click does not stack a second inquiry.</summary>
        private static readonly HashSet<Hero> ConfirmPending = new HashSet<Hero>();

        /// <summary>True when turning Autonomous on would newly make development act automatically (irreversible).</summary>
        public static bool NeedsConfirmation(Hero hero, bool on)
        {
            LeaderSetupService setup = SuiteServices.LeaderSetupService;
            return on && setup != null && hero != null
                && DevelopmentService.AllowIrreversibleAutomation
                && setup.GetDevelopment(hero) != AutomationLevel.Auto;
        }

        /// <summary>
        /// Applies the toggle for the player. <paramref name="done"/> gets true when it was applied, false when it
        /// failed (a message was shown) or the player declined; the caller then puts its checkbox back.
        /// </summary>
        public static void Apply(Hero hero, bool on, Action<bool> done)
        {
            SuiteLog.UiClick("autonomous toggle", (hero != null ? hero.Name.ToString() : "(null hero)") + " -> " + (on ? "on" : "off"));
            if (NeedsConfirmation(hero, on))
            {
                if (!ConfirmPending.Add(hero))
                {
                    // A confirmation is already open: put this caller's checkbox back to the stored state.
                    Finish(done, false);
                    return;
                }

                try
                {
                    ShowConfirmation(hero, done);
                }
                catch (Exception ex)
                {
                    ConfirmPending.Remove(hero);
                    SuiteLog.Error("autonomous toggle: confirmation", ex);
                    SuiteLog.Count("setup", ProofOutcome.Failed);
                    Finish(done, false);
                }

                return;
            }

            Finish(done, Run(hero, on));
        }

        private static void ShowConfirmation(Hero hero, Action<bool> done)
        {
            SuiteLog.UiWindow("autonomous confirmation for " + hero.Name, true);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=CMS_Setup_ConfirmTitle}Turn on Autonomous mode?").ToString(),
                new TextObject("{=CMS_Setup_ConfirmText}{LEADER} will spend skill, attribute and focus points on their own from now on. This cannot be undone in a save.")
                    .SetTextVariable("LEADER", hero.Name)
                    .ToString(),
                true,
                true,
                new TextObject("{=CMS_Setup_ConfirmYes}Turn on").ToString(),
                new TextObject("{=CMS_Setup_ConfirmNo}Cancel").ToString(),
                () =>
                {
                    ConfirmPending.Remove(hero);
                    SuiteLog.UiClick("autonomous confirmation", hero.Name + " -> Turn on");
                    SuiteLog.UiWindow("autonomous confirmation for " + hero.Name, false);
                    Finish(done, Run(hero, true));
                },
                () =>
                {
                    ConfirmPending.Remove(hero);
                    SuiteLog.UiClick("autonomous confirmation", hero.Name + " -> Cancel");
                    SuiteLog.UiWindow("autonomous confirmation for " + hero.Name, false);
                    Finish(done, false);
                }));
        }

        /// <summary>Hands the result to the caller; a failing caller callback is logged, never thrown into the game's UI.</summary>
        private static void Finish(Action<bool> done, bool result)
        {
            try
            {
                done(result);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("autonomous toggle: result callback", ex);
                SuiteLog.Count("setup", ProofOutcome.Failed);
            }
        }

        private static bool Run(Hero hero, bool on)
        {
            bool ok = false;
            try
            {
                LeaderSetupService setup = SuiteServices.LeaderSetupService;
                ok = setup != null && hero != null && setup.SetAutonomous(hero, on);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("autonomous toggle", ex);
                SuiteLog.Count("setup", ProofOutcome.Failed);
            }

            SuiteLog.UiResult("autonomous toggle", (hero != null ? hero.Name.ToString() : "(null hero)") + " " + (on ? "on" : "off"),
                ok ? "applied" : "refused or failed");

            if (!ok)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMS_Setup_MsgFailed}Autonomous mode could not be changed for {LEADER}.")
                        .SetTextVariable("LEADER", hero == null ? string.Empty : hero.Name.ToString())
                        .ToString(),
                    Colors.Red));
            }

            return ok;
        }
    }
}
