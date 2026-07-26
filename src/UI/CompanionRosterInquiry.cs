using System;
using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Slice 0 management surface: a vanilla inquiry that lists managed companions/family with their
    /// suggested or manually-pinned combat role, and lets the player override a role or reset it to
    /// automatic. A polished in-screen badge view is a later, dedicated UI slice.
    /// </summary>
    public static class CompanionRosterInquiry
    {
        // Identifier used for the "reset to automatic" option in the per-hero editor.
        private const string ResetToAutoId = "__reset_to_auto__";
        private const string EquipNowId = "__equip_now__";
        private const string ToggleAutoEquipId = "__toggle_auto_equip__";
        private const string EquipAllId = "__equip_all__";
        private const string PartyRolesId = "__party_roles__";
        private const string GovernorsId = "__governors__";
        private const string ClanPartiesId = "__clan_parties__";
        private const string ApplyGovernorsId = "__apply_governors__";
        private const string DevelopNowId = "__develop_now__";
        private const string CycleDevelopmentId = "__cycle_development__";
        private const string ToggleIrreversibleId = "__toggle_irreversible__";
        private const string ApplyPartyRolesId = "__apply_party_roles__";
        private const string ToggleAutoRolesId = "__toggle_auto_roles__";

        /// <summary>Set during module init; equips heroes on demand from the roster UI.</summary>
        public static AutoEquipService EquipService { get; set; }

        /// <summary>Set during module init; assigns party support roles from the roster UI.</summary>
        public static PartyRoleService RoleService { get; set; }

        /// <summary>Set during module init; spends development points from the roster UI.</summary>
        public static DevelopmentService DevelopmentService { get; set; }

        /// <summary>Set during module init; assigns governors from the roster UI.</summary>
        public static GovernorService GovernorService { get; set; }

        /// <summary>Set during module init; suggests clan party leaders from the roster UI.</summary>
        public static ClanPartyService ClanPartyService { get; set; }

        public static void Open()
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            var elements = new List<InquiryElement>
            {
                new InquiryElement(EquipAllId, "> Equip everyone now", null, true,
                    "Equips every companion and family member - and your own hero - from the party inventory."),
                new InquiryElement(PartyRolesId, "> Party roles (scout, quartermaster, ...)", null, true,
                    "Review who holds each party support role and assign the best-suited hero."),
                new InquiryElement(GovernorsId, "> Governors", null, true,
                    "Review who governs your settlements and assign the best-suited hero."),
                new InquiryElement(ClanPartiesId, "> Clan parties" + FreeSlotSuffix(), null, true,
                    "Companions who could lead a party of their own while slots are free. Nothing is created "
                    + "without your say-so."),
            };
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                string source = profile.ArchetypeSource == ValueSource.ManualOverride ? "manual" : "auto";
                string equip = profile.EquipAutomation == AutomationLevel.Auto ? ", auto-equip" : string.Empty;
                string title = hero.Name + "  -  " + ArchetypeDisplay.Label(profile.Archetype) + "  (" + source + equip + ")";
                string hint = "Suggested: " + behavior.SuggestArchetype(hero).Reason;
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
                OpenRoleEditor(hero);
            }
            else if (Equals(identifier, PartyRolesId))
            {
                OpenPartyRoles();
            }
            else if (Equals(identifier, GovernorsId))
            {
                OpenGovernors();
            }
            else if (Equals(identifier, ClanPartiesId))
            {
                OpenClanParties();
            }
            else if (Equals(identifier, EquipAllId))
            {
                int changed = EquipService != null ? EquipService.EquipAllNow() : 0;
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: updated " + changed + " equipment slots."
                        : "Companion Suite: nothing better found in the party inventory.",
                    Colors.Green));
                Open();
            }
        }

        /// <summary>
        /// Shows who currently holds each party support role next to who the suite would pick, so the
        /// player can see the difference before applying it.
        /// </summary>
        private static void OpenPartyRoles()
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null || RoleService == null)
            {
                return;
            }

            var recommended = new Dictionary<PartySupportRole, RoleAssignment>();
            foreach (RoleAssignment assignment in RoleService.Recommend())
            {
                recommended[assignment.Role] = assignment;
            }

            bool autoOn = AnyRoleAutomationOn(behavior);
            var elements = new List<InquiryElement>
            {
                new InquiryElement(ApplyPartyRolesId, "> Assign best-suited heroes now", null, true,
                    "Applies the suggested holder for every party role."),
                new InquiryElement(ToggleAutoRolesId,
                    autoOn ? "> Automatic role assignment: ON" : "> Automatic role assignment: OFF", null, true,
                    "When on, roles are reassigned automatically as your companions' skills grow."),
            };

            foreach (PartySupportRole role in AllSupportRoles())
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                string current = holder != null ? holder.Name.ToString() : "nobody";
                recommended.TryGetValue(role, out RoleAssignment pick);

                string title = RoleLabel(role) + ": " + current;
                string hint;
                if (pick == null)
                {
                    hint = "No suitable hero found.";
                }
                else if (holder != null && holder.StringId == pick.HeroId)
                {
                    hint = "Best fit already assigned (" + pick.Reason + ").";
                }
                else
                {
                    hint = "Suggested: " + HeroName(pick.HeroId) + " (" + pick.Reason + ").";
                    title += "   -> " + HeroName(pick.HeroId);
                }

                elements.Add(new InquiryElement(role, title, null, false, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Party Roles",
                "Scout, quartermaster, engineer and surgeon. Arrows mark a better-suited hero.",
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnPartyRolesConfirmed,
                _ => Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnPartyRolesConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0)
            {
                OpenPartyRoles();
                return;
            }

            object identifier = selected[0].Identifier;
            if (Equals(identifier, ApplyPartyRolesId))
            {
                int changed = RoleService != null ? RoleService.ApplyRecommendation() : 0;
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: reassigned " + changed + " party role(s)."
                        : "Companion Suite: party roles already optimal.",
                    Colors.Green));
            }
            else if (Equals(identifier, ToggleAutoRolesId))
            {
                ToggleRoleAutomation();
            }

            OpenPartyRoles();
        }

        /// <summary>
        /// Party roles are a party-wide concern, so the automation switch is flipped for every managed
        /// hero at once rather than pretending it is a per-hero setting.
        /// </summary>
        private static void ToggleRoleAutomation()
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            bool turnOn = !AnyRoleAutomationOn(behavior);
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                profile.PartyRoleAutomation = turnOn ? AutomationLevel.Auto : AutomationLevel.Off;
                behavior.SetProfile(hero, profile);
            }
        }

        private static bool AnyRoleAutomationOn(CompanionSuiteBehavior behavior)
        {
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                if (behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto)
                {
                    return true;
                }
            }

            return false;
        }

        private static string HeroName(string heroId)
        {
            foreach (Hero hero in AllRoleHeroes())
            {
                if (hero.StringId == heroId)
                {
                    return hero.Name.ToString();
                }
            }

            return heroId;
        }

        private static IEnumerable<Hero> AllRoleHeroes()
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior != null)
            {
                foreach (Hero hero in behavior.ManagedHeroes())
                {
                    yield return hero;
                }
            }

            if (Hero.MainHero != null)
            {
                yield return Hero.MainHero;
            }
        }

        private static IEnumerable<PartySupportRole> AllSupportRoles()
        {
            yield return PartySupportRole.Scout;
            yield return PartySupportRole.Quartermaster;
            yield return PartySupportRole.Engineer;
            yield return PartySupportRole.Surgeon;
        }

        private static string RoleLabel(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return "Scout";
                case PartySupportRole.Quartermaster: return "Quartermaster";
                case PartySupportRole.Engineer: return "Engineer";
                case PartySupportRole.Surgeon: return "Surgeon";
                default: return role.ToString();
            }
        }

        private static void OpenRoleEditor(Hero hero)
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            CompanionProfile current = behavior.GetProfile(hero);
            bool autoEquip = current.EquipAutomation == AutomationLevel.Auto;

            var elements = new List<InquiryElement>
            {
                new InquiryElement(EquipNowId, "> Equip now from party inventory", null,
                    AutoEquipService.CanEquip(hero),
                    AutoEquipService.CanEquip(hero)
                        ? "Immediately fills this hero's battle equipment with the best usable gear in the party inventory."
                        : "This hero is not travelling with your party, so the party inventory cannot reach them."),
                new InquiryElement(ToggleAutoEquipId,
                    autoEquip ? "> Auto-equip: ON (turn off)" : "> Auto-equip: OFF (turn on)", null, true,
                    "When on, this hero is re-equipped automatically whenever you open the inventory screen."),
                new InquiryElement(DevelopNowId, "> Development: apply now", null,
                    Integration.DevelopmentService.CanDevelop(hero),
                    Integration.DevelopmentService.CanDevelop(hero)
                        ? DevelopmentHint(hero)
                        : "Your own hero is never developed by the suite - building your character is your call."),
                new InquiryElement(CycleDevelopmentId,
                    "> Auto-development: " + current.DevelopmentAutomation + " (change)", null,
                    Integration.DevelopmentService.CanDevelop(hero),
                    "Off - never touched. Suggest - proposals are written to the log only. Auto - points are "
                    + "spent automatically, which cannot be undone in a save."),
                new InquiryElement(ResetToAutoId, "Role: Automatic (use suggestion)", null, true,
                    "Suggested: " + behavior.SuggestArchetype(hero).Reason),
            };
            foreach (CombatArchetype archetype in AssignableArchetypes())
            {
                elements.Add(new InquiryElement(archetype, "Role: " + ArchetypeDisplay.Label(archetype), null, true, null));
            }

            var data = new MultiSelectionInquiryData(
                "Role: " + hero.Name,
                "Pick a combat role for this companion, or choose Automatic to follow the suggestion.",
                elements,
                true,
                1,
                1,
                "Set",
                "Back",
                selected => OnRoleChosen(hero, selected),
                _ => Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnRoleChosen(Hero hero, List<InquiryElement> selected)
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null || selected == null || selected.Count == 0)
            {
                return;
            }

            CompanionProfile profile = behavior.GetProfile(hero);
            object identifier = selected[0].Identifier;
            if (identifier is CombatArchetype archetype)
            {
                SuiteLog.Line("player set " + hero.Name + " archetype to " + archetype
                    + " (was " + profile.Archetype + "/" + profile.ArchetypeSource + ") - pinned as manual override");
                profile.SetManualArchetype(archetype);
            }
            else if (Equals(identifier, EquipNowId))
            {
                EquipNow(hero);
                return;
            }
            else if (Equals(identifier, ToggleAutoEquipId))
            {
                profile.EquipAutomation = profile.EquipAutomation == AutomationLevel.Auto
                    ? AutomationLevel.Off
                    : AutomationLevel.Auto;
                SuiteLog.Line("player set auto-equip for " + hero.Name + " to " + profile.EquipAutomation);
            }
            else if (Equals(identifier, DevelopNowId))
            {
                DevelopNow(hero);
                return;
            }
            else if (Equals(identifier, CycleDevelopmentId))
            {
                profile.DevelopmentAutomation = NextLevel(profile.DevelopmentAutomation);
                SuiteLog.Line("player set auto-development for " + hero.Name
                    + " to " + profile.DevelopmentAutomation);
            }
            else
            {
                // Reset to automatic: drop the pin and re-apply the current suggestion immediately.
                profile.ResetArchetypeToAuto();
                profile.ApplySuggestedArchetype(behavior.SuggestArchetype(hero).Archetype);
            }

            behavior.SetProfile(hero, profile);
            Open();
        }

        /// <summary>Equip one hero on demand and report what changed, then return to the roster.</summary>
        private static void EquipNow(Hero hero)
        {
            int changed = EquipService != null ? EquipService.EquipNow(hero) : 0;
            string message = changed > 0
                ? hero.Name + ": updated " + changed + " equipment slots."
                : hero.Name + ": nothing better found in the party inventory.";
            InformationManager.DisplayMessage(new InformationMessage(message, Colors.Green));
            Open();
        }

        /// <summary>
        /// Shows each owned settlement with its governor and the suite's pick. Applying is explicit:
        /// a new governor has to travel there, so this never happens as a side effect.
        /// </summary>
        private static void OpenGovernors()
        {
            if (GovernorService == null)
            {
                return;
            }

            var recommended = new Dictionary<string, GovernorAssignment>();
            foreach (GovernorAssignment assignment in GovernorService.Recommend())
            {
                recommended[assignment.SettlementId] = assignment;
            }

            var elements = new List<InquiryElement>
            {
                new InquiryElement(ApplyGovernorsId, "> Assign best-suited governors now", null, true,
                    "Sends the proposed heroes to govern. They leave your party and travel there."),
            };

            IReadOnlyList<Settlement> settlements = GovernorService.OwnedSettlements();
            foreach (Settlement settlement in settlements)
            {
                Hero holder = GovernorService.CurrentGovernor(settlement);
                string current = holder != null ? holder.Name.ToString() : "nobody";
                recommended.TryGetValue(settlement.StringId, out GovernorAssignment pick);

                string title = settlement.Name + ": " + current;
                string hint;
                if (pick == null)
                {
                    hint = "No suitable hero found.";
                }
                else if (holder != null && holder.StringId == pick.HeroId)
                {
                    hint = "Best fit already assigned (" + pick.Reason + ").";
                }
                else
                {
                    hint = "Suggested: " + HeroName(pick.HeroId) + " (" + pick.Reason + ").";
                    title += "   -> " + HeroName(pick.HeroId);
                }

                elements.Add(new InquiryElement(settlement.StringId, title, null, false, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Governors",
                settlements.Count > 0
                    ? "Arrows mark a better-suited hero for that settlement."
                    : "Your clan owns no settlements yet.",
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnGovernorsConfirmed,
                _ => Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnGovernorsConfirmed(List<InquiryElement> selected)
        {
            if (selected != null && selected.Count > 0 && Equals(selected[0].Identifier, ApplyGovernorsId))
            {
                int changed = GovernorService != null ? GovernorService.ApplyRecommendation() : 0;
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: reassigned " + changed + " governor(s)."
                        : "Companion Suite: governors already optimal.",
                    Colors.Green));
            }

            OpenGovernors();
        }

        private static string FreeSlotSuffix()
        {
            if (ClanPartyService == null)
            {
                return string.Empty;
            }

            int free = ClanPartyService.FreeSlots();
            return free > 0 ? "  (" + free + " slot(s) free)" : "  (no free slots)";
        }

        /// <summary>
        /// Lists companions who could take a free party slot. Creating one is always an explicit
        /// choice - it costs gold now and wages from then on - so the confirmation says so plainly.
        /// </summary>
        private static void OpenClanParties()
        {
            if (ClanPartyService == null)
            {
                return;
            }

            int free = ClanPartyService.FreeSlots();
            IReadOnlyList<GovernorScore> suggestions = ClanPartyService.Suggestions();

            var elements = new List<InquiryElement>();
            foreach (GovernorScore suggestion in suggestions)
            {
                elements.Add(new InquiryElement(suggestion.HeroId,
                    HeroName(suggestion.HeroId) + "  -  " + suggestion.Reason, null, true,
                    "Select to send " + HeroName(suggestion.HeroId) + " off to lead their own party."));
            }

            string description;
            if (free <= 0)
            {
                description = "Your clan already fields as many parties as its tier allows ("
                    + ClanPartyService.ActivePartyCount() + " / " + ClanPartyService.PartyLimit() + ").";
            }
            else if (elements.Count == 0)
            {
                description = free + " slot(s) free, but no companion is both available and capable of "
                    + "leading. Governors and party-role holders are left where they are.";
            }
            else
            {
                description = free + " of " + ClanPartyService.PartyLimit()
                    + " party slot(s) free. Pick a companion to lead one.";
            }

            var data = new MultiSelectionInquiryData(
                "Clan Parties",
                description,
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnClanPartyConfirmed,
                _ => Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnClanPartyConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0 || ClanPartyService == null)
            {
                Open();
                return;
            }

            var heroId = selected[0].Identifier as string;
            Hero hero = FindManagedHero(heroId);
            if (hero == null)
            {
                Open();
                return;
            }

            InformationManager.ShowInquiry(new InquiryData(
                "Send " + hero.Name + " to lead a party?",
                hero.Name + " leaves your party and takes command of their own.\n\n"
                + "This costs gold to raise troops and adds their wages permanently. "
                + "You can disband the party later, but the spent gold is gone.",
                true,
                true,
                "Send",
                "Cancel",
                () =>
                {
                    bool created = ClanPartyService.CreatePartyFor(hero);
                    InformationManager.DisplayMessage(new InformationMessage(
                        created
                            ? "Companion Suite: " + hero.Name + " now leads their own party."
                            : "Companion Suite: could not create a party for " + hero.Name + ".",
                        created ? Colors.Green : Colors.Red));
                    Open();
                },
                () => OpenClanParties()));
        }

        private static Hero FindManagedHero(string heroId)
        {
            if (heroId == null)
            {
                return null;
            }

            foreach (Hero hero in AllRoleHeroes())
            {
                if (hero.StringId == heroId)
                {
                    return hero;
                }
            }

            return null;
        }

        /// <summary>Off -> Suggest -> Auto -> Off. Suggest is the safe middle for irreversible changes.</summary>
        private static AutomationLevel NextLevel(AutomationLevel level)
        {
            switch (level)
            {
                case AutomationLevel.Off: return AutomationLevel.Suggest;
                case AutomationLevel.Suggest: return AutomationLevel.Auto;
                default: return AutomationLevel.Off;
            }
        }

        private static string DevelopmentHint(Hero hero)
        {
            if (DevelopmentService == null)
            {
                return "Spends unspent focus and attribute points, and grants perks that are due.";
            }

            IReadOnlyList<string> preview = DevelopmentService.Preview(hero);
            if (preview.Count == 0)
            {
                return "Nothing to do: no unspent points and no perks are due.";
            }

            return "Would apply: " + string.Join(" | ", new List<string>(preview).ToArray());
        }

        /// <summary>
        /// Applies development after an explicit confirmation. Spent points and granted perks cannot
        /// be reverted in a save, so the player sees exactly what will happen before it happens.
        /// </summary>
        private static void DevelopNow(Hero hero)
        {
            if (DevelopmentService == null)
            {
                return;
            }

            IReadOnlyList<string> preview = DevelopmentService.Preview(hero);
            if (preview.Count == 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    "Companion Suite: nothing to develop for " + hero.Name + ".", Colors.Gray));
                OpenRoleEditor(hero);
                return;
            }

            var lines = new List<string> { "This cannot be undone in a save:", string.Empty };
            foreach (string line in preview)
            {
                lines.Add("  - " + line);
            }

            InformationManager.ShowInquiry(new InquiryData(
                "Develop " + hero.Name + "?",
                string.Join("\n", lines.ToArray()),
                true,
                true,
                "Apply",
                "Cancel",
                () =>
                {
                    int changed = DevelopmentService.DevelopNow(hero);
                    InformationManager.DisplayMessage(new InformationMessage(
                        "Companion Suite: " + changed + " development change(s) for " + hero.Name + ".",
                        Colors.Green));
                    OpenRoleEditor(hero);
                },
                () => OpenRoleEditor(hero)));
        }

        private static IEnumerable<CombatArchetype> AssignableArchetypes()
        {
            yield return CombatArchetype.Infantry;
            yield return CombatArchetype.Bow;
            yield return CombatArchetype.Crossbow;
            yield return CombatArchetype.Cavalry;
            yield return CombatArchetype.HorseArcher;
            yield return CombatArchetype.Skirmisher;
        }
    }
}
