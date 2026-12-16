using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Slice 0 management surface: a vanilla inquiry that lists managed companions/family with their
    /// suggested or manually-pinned combat role, and lets the player override a role or reset it to
    /// automatic. A polished in-screen badge view is a later, dedicated UI slice. This is the entry
    /// screen; it hands off to the other roster screens for their respective sub-flows.
    /// </summary>
    public static class RosterScreen
    {
        private const string EquipAllId = "__equip_all__";
        private const string BulkAutoEquipId = "__bulk_auto_equip__";
        private const string PartyRolesId = "__party_roles__";
        private const string GovernorsId = "__governors__";
        private const string ClanPartiesId = "__clan_parties__";

        public static void Open()
        {
            CompanionSuiteBehavior behavior = RosterContext.Behavior();
            if (behavior == null)
            {
                return;
            }

            SuiteLog.UiWindow("companion roles inquiry", true);
            var elements = new List<InquiryElement>
            {
                new InquiryElement(EquipAllId, "> Equip everyone now", null, true,
                    "Equips every companion and family member - and your own hero - from the party inventory."),
                new InquiryElement(PartyRolesId, "> Party roles (scout, quartermaster, ...)", null, true,
                    "Review who holds each party support role and assign the best-suited hero."),
                new InquiryElement(GovernorsId, "> Governors", null, true,
                    "Review who governs your settlements and assign the best-suited hero."),
                new InquiryElement(BulkAutoEquipId, BulkAutoEquipLabel(behavior), null, true,
                    "Switches auto-equip for every companion currently travelling with you, in one go, "
                    + "instead of one hero at a time. Heroes away as governors or leading their own party "
                    + "are left alone - the party inventory cannot reach them anyway."),
                new InquiryElement(ClanPartiesId, "> Clan parties" + ClanPartiesScreen.FreeSlotSuffix(), null, true,
                    "Companions who could lead a party of their own while slots are free. Nothing is created "
                    + "without your say-so."),
            };
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                string source = profile.ArchetypeSource == ValueSource.ManualOverride ? "manual" : "auto";
                string equip = profile.EquipAutomation == AutomationLevel.Auto ? ", auto-equip" : string.Empty;
                string title = hero.Name + "  -  " + ArchetypeDisplay.Label(profile.Archetype) + "  (" + source + equip + ")";
                string hint = SuggestionDisplay.Text(behavior.SuggestArchetype(hero));
                elements.Add(new InquiryElement(hero, title, null, true, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Companion Roles",
                elements.Count > 0 ? "Select a companion to change its combat role." : "No companions or family members to manage yet.",
                elements,
                true,
                0,
                1,
                "Edit",
                "Close",
                OnRosterConfirmed,
                null);

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnRosterConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0)
            {
                return;
            }

            object identifier = selected[0].Identifier;
            if (identifier is Hero hero)
            {
                // The role editor logs its own open line (HeroScreen).
                SuiteLog.UiClick("companion roles inquiry", "hero " + hero.Name + " -> role editor");
                HeroScreen.OpenRoleEditor(hero);
            }
            else if (Equals(identifier, PartyRolesId))
            {
                SuiteLog.UiClick("companion roles inquiry", "party roles");
                PartyRolesScreen.OpenPartyRoles();
            }
            else if (Equals(identifier, GovernorsId))
            {
                SuiteLog.UiClick("companion roles inquiry", "governors");
                GovernorsScreen.OpenGovernors();
            }
            else if (Equals(identifier, ClanPartiesId))
            {
                SuiteLog.UiClick("companion roles inquiry", "clan parties");
                ClanPartiesScreen.OpenClanParties();
            }
            else if (Equals(identifier, BulkAutoEquipId))
            {
                SuiteLog.UiClick("companion roles inquiry", "auto-equip for the whole party");
                ToggleAutoEquipForParty();
                Open();
            }
            else if (Equals(identifier, EquipAllId))
            {
                SuiteLog.UiClick("companion roles inquiry", "equip everyone now");
                int changed = SuiteServices.EquipService != null ? SuiteServices.EquipService.EquipAllNow() : 0;
                SuiteLog.UiResult("companion roles inquiry", "equip everyone now", changed + " slot(s) changed");
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: updated " + changed + " equipment slots."
                        : "Companion Suite: nothing better found in the party inventory.",
                    Colors.Green));
                Open();
            }
        }

        /// <summary>
        /// Counts only heroes the party inventory can actually reach, so the label reflects what the
        /// switch will really affect.
        /// </summary>
        private static string BulkAutoEquipLabel(CompanionSuiteBehavior behavior)
        {
            int reachable = 0;
            int on = 0;
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                if (!AutoEquipService.CanEquip(hero) || hero == Hero.MainHero)
                {
                    continue;
                }

                reachable++;
                if (behavior.GetProfile(hero).EquipAutomation == AutomationLevel.Auto)
                {
                    on++;
                }
            }

            return "> Auto-equip for the whole party: " + on + " of " + reachable
                + (on < reachable ? "  (turn all on)" : "  (turn all off)");
        }

        /// <summary>
        /// Flips auto-equip for everyone travelling with the party at once. Turning on happens unless
        /// everyone is already on, which makes the common case a single click.
        /// </summary>
        private static void ToggleAutoEquipForParty()
        {
            CompanionSuiteBehavior behavior = RosterContext.Behavior();
            if (behavior == null)
            {
                return;
            }

            var reachable = new List<Hero>();
            bool allOn = true;
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                if (!AutoEquipService.CanEquip(hero) || hero == Hero.MainHero)
                {
                    continue;
                }

                reachable.Add(hero);
                if (behavior.GetProfile(hero).EquipAutomation != AutomationLevel.Auto)
                {
                    allOn = false;
                }
            }

            AutomationLevel target = allOn ? AutomationLevel.Off : AutomationLevel.Auto;
            foreach (Hero hero in reachable)
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                profile.EquipAutomation = target;
                behavior.SetProfile(hero, profile);
            }

            SuiteLog.UiResult("companion roles inquiry", "auto-equip for the whole party",
                target + " for " + reachable.Count + " hero(es) travelling with the party");
            InformationManager.DisplayMessage(new InformationMessage(
                "Companion Suite: auto-equip " + (target == AutomationLevel.Auto ? "on" : "off")
                + " for " + reachable.Count + " companion(s).", Colors.Green));
        }
    }
}
