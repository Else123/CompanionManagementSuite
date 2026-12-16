using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Development;
using CompanionSuite.Diagnostics;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Applies development decisions to a hero. Everything here is irreversible in a save - spent
    /// points cannot be reclaimed and a granted perk cannot be taken back - so each action is
    /// deliberately narrow: only unspent points are used, existing choices are never rewritten, and
    /// every change is logged with the reason that produced it.
    /// </summary>
    public sealed class DevelopmentApplier
    {
        private readonly DevelopmentAdvisor _advisor = new DevelopmentAdvisor();
        private readonly PerkExcellenceRule _excellence = new PerkExcellenceRule();

        /// <summary>
        /// What the suite would do for this hero, without changing anything. Drives both the preview
        /// shown before applying and the Suggest automation level.
        /// </summary>
        public IReadOnlyList<string> Preview(Hero hero, CombatArchetype archetype)
        {
            return Preview(hero, archetype, false);
        }

        /// <summary>
        /// Same lines as the player preview; <paramref name="withReason"/> appends the perk rule's reason, for the log
        /// only: that variant stays English with raw skill ids, so the proof log is stable across languages.
        /// </summary>
        public IReadOnlyList<string> Preview(Hero hero, CombatArchetype archetype, bool withReason)
        {
            var lines = new List<string>();
            if (hero?.HeroDeveloper == null)
            {
                return lines;
            }

            DevelopmentSettings settings = DevelopmentSettings.Current;
            HeroDeveloper developer = hero.HeroDeveloper;

            if (settings.SpendFocusPoints && developer.UnspentFocusPoints > 0)
            {
                string skill = _advisor.NextFocusSkill(archetype, CurrentFocus(hero), settings.FocusCapPerSkill);
                if (skill != null)
                {
                    lines.Add(withReason
                        ? developer.UnspentFocusPoints + " focus point(s) -> " + skill
                        : new TextObject("{=CMS_Detail_PrevFocus}{COUNT} focus point(s) -> {SKILL}")
                            .SetTextVariable("COUNT", developer.UnspentFocusPoints)
                            .SetTextVariable("SKILL", SkillNames.Localized(skill)).ToString());
                }
            }

            if (settings.SpendAttributePoints && developer.UnspentAttributePoints > 0)
            {
                CharacterAttribute attribute = AttributeFor(_advisor.PrimarySkill(archetype));
                if (attribute != null)
                {
                    lines.Add(withReason
                        ? developer.UnspentAttributePoints + " attribute point(s) -> " + attribute.Name
                        : new TextObject("{=CMS_Detail_PrevAttr}{COUNT} attribute point(s) -> {ATTRIBUTE}")
                            .SetTextVariable("COUNT", developer.UnspentAttributePoints)
                            .SetTextVariable("ATTRIBUTE", attribute.Name).ToString());
                }
            }

            foreach (PerkGrant grant in DuePerks(hero))
            {
                lines.Add(withReason
                    ? "perk: " + grant.PerkName + "  (" + grant.Reason + ")"
                    : new TextObject("{=CMS_Detail_PrevPerk}Perk: {PERK}")
                        .SetTextVariable("PERK", grant.PerkName).ToString());
            }

            return lines;
        }

        /// <summary>Apply development for one hero; returns how many changes were made.</summary>
        public int Apply(Hero hero, CombatArchetype archetype)
        {
            if (hero?.HeroDeveloper == null)
            {
                return 0;
            }

            SuiteLog.Section("Develop " + hero.Name + " as " + archetype);
            DevelopmentSettings settings = DevelopmentSettings.Current;
            HeroDeveloper developer = hero.HeroDeveloper;
            SuiteLog.Trace("unspent focus: " + developer.UnspentFocusPoints);
            SuiteLog.Trace("unspent attributes: " + developer.UnspentAttributePoints);

            int changes = 0;
            changes += SpendFocus(hero, developer, archetype, settings);
            changes += SpendAttributes(hero, developer, archetype, settings);
            changes += GrantPerks(hero, developer);

            if (changes == 0)
            {
                SuiteLog.Skip("develop", hero.Name.ToString(), "no unspent points or due perks (" + archetype + ")");
            }

            SuiteLog.EndSection(changes + " development change(s) for " + hero.Name);
            return changes;
        }

        private int SpendFocus(Hero hero, HeroDeveloper developer, CombatArchetype archetype, DevelopmentSettings settings)
        {
            if (!settings.SpendFocusPoints)
            {
                return 0;
            }

            int spent = 0;

            // Bounded by the points available when we started: vanilla does decrement them, but a
            // loop that depends on engine state to terminate would hang the game if that ever changed
            // (another mod patching AddFocus, a cost of zero).
            int budget = developer.UnspentFocusPoints;

            // Skills vanilla refuses are set aside rather than ending the pass - a later priority may
            // still be affordable. Re-asking each round also handles the cap being reached mid-way.
            var refused = new HashSet<string>();

            for (int guard = 0; guard < budget && developer.UnspentFocusPoints > 0; guard++)
            {
                string skillId = NextAllowedFocusSkill(hero, archetype, settings, refused);
                if (skillId == null)
                {
                    SuiteLog.Trace("no focus target left - priority skills are at the cap or refused");
                    break;
                }

                SkillObject skill = HeroStatsAdapter.SkillFor(skillId);
                if (skill == null || !developer.CanAddFocusToSkill(skill))
                {
                    SuiteLog.Trace("vanilla refuses more focus on " + skillId + " - trying the next priority");
                    refused.Add(skillId);
                    continue;
                }

                int before = developer.GetFocus(skill);
                developer.AddFocus(skill, 1);
                spent++;
                SuiteLog.Decision("develop", hero.Name.ToString(),
                    archetype + ", " + developer.UnspentFocusPoints + " focus point(s) left",
                    "focus " + skillId, "focus " + before, "focus " + developer.GetFocus(skill));
                SuiteLog.Count("develop", ProofOutcome.Changed);
            }

            return spent;
        }

        /// <summary>Next priority skill that is neither capped nor already refused by vanilla.</summary>
        private string NextAllowedFocusSkill(
            Hero hero,
            CombatArchetype archetype,
            DevelopmentSettings settings,
            HashSet<string> refused)
        {
            Dictionary<string, int> focus = CurrentFocus(hero);

            // Treat refused skills as if they were capped, so the advisor moves past them.
            foreach (string skillId in refused)
            {
                focus[skillId] = settings.FocusCapPerSkill;
            }

            return _advisor.NextFocusSkill(archetype, focus, settings.FocusCapPerSkill);
        }

        private int SpendAttributes(Hero hero, HeroDeveloper developer, CombatArchetype archetype, DevelopmentSettings settings)
        {
            if (!settings.SpendAttributePoints || developer.UnspentAttributePoints <= 0)
            {
                return 0;
            }

            CharacterAttribute attribute = AttributeFor(_advisor.PrimarySkill(archetype));
            if (attribute == null)
            {
                SuiteLog.Trace("no attribute target for archetype " + archetype);
                return 0;
            }

            int spent = 0;

            // Same reasoning as focus: bound the loop by the starting budget so it cannot depend on
            // engine state to terminate.
            int budget = developer.UnspentAttributePoints;

            for (int guard = 0; guard < budget && developer.UnspentAttributePoints > 0; guard++)
            {
                int before = hero.GetAttributeValue(attribute);
                developer.AddAttribute(attribute, 1);
                if (hero.GetAttributeValue(attribute) == before)
                {
                    // Vanilla declined (attribute cap reached); stop rather than spin.
                    SuiteLog.Trace("attribute " + attribute.Name + " did not increase - stopping");
                    break;
                }

                spent++;
                SuiteLog.Decision("develop", hero.Name.ToString(),
                    archetype + ", " + developer.UnspentAttributePoints + " attribute point(s) left",
                    "attribute " + attribute.Name, before.ToString(), hero.GetAttributeValue(attribute).ToString());
                SuiteLog.Count("develop", ProofOutcome.Changed);
            }

            return spent;
        }

        private int GrantPerks(Hero hero, HeroDeveloper developer)
        {
            IReadOnlyList<PerkGrant> due = DuePerks(hero);
            if (due.Count == 0)
            {
                return 0;
            }

            int granted = 0;
            foreach (PerkGrant grant in due)
            {
                PerkObject perk = FindPerk(grant.PerkId);
                if (perk == null)
                {
                    continue;
                }

                developer.AddPerk(perk);
                granted++;
                SuiteLog.Decision("develop", hero.Name.ToString(), grant.Reason,
                    "perk " + grant.PerkName + " [" + grant.PerkId + "]", "not owned", "granted");
                SuiteLog.Count("develop", ProofOutcome.Changed);
            }

            return granted;
        }

        /// <summary>
        /// Perks the excellence rule considers due: for every perk the hero owns, the milestone
        /// alternative they gave up, once their skill has outgrown that milestone.
        /// </summary>
        private IReadOnlyList<PerkGrant> DuePerks(Hero hero)
        {
            DevelopmentSettings settings = DevelopmentSettings.Current;
            if (!settings.PerkExcellenceEnabled || hero?.HeroDeveloper == null)
            {
                return new List<PerkGrant>();
            }

            var pairs = new List<PerkPair>();
            foreach (PerkObject perk in PerkObject.All)
            {
                if (perk?.AlternativePerk == null || perk.Skill == null)
                {
                    continue;
                }

                if (!hero.GetPerkValue(perk))
                {
                    continue;
                }

                // Only genuine milestone pairs qualify: the two perks must point at each other and
                // share a milestone. Without this an asymmetric chain (A -> B, B -> C at a higher
                // milestone) could hand out perks the player never chose, and that cannot be undone.
                if (perk.AlternativePerk.AlternativePerk != perk
                    || (int)perk.AlternativePerk.RequiredSkillValue != (int)perk.RequiredSkillValue)
                {
                    SuiteLog.Trace("skipping asymmetric perk pair " + perk.StringId
                        + " -> " + perk.AlternativePerk.StringId);
                    continue;
                }

                pairs.Add(new PerkPair(
                    perk.StringId,
                    perk.AlternativePerk.StringId,
                    perk.AlternativePerk.Name?.ToString() ?? perk.AlternativePerk.StringId,
                    perk.Skill.StringId,
                    (int)perk.RequiredSkillValue,
                    hero.GetSkillValue(perk.Skill),
                    hero.GetPerkValue(perk.AlternativePerk)));
            }

            return _excellence.SelectGrants(pairs, settings.PerkExcellenceSkillOffset, settings.ExcludedPerkIds);
        }

        private static PerkObject FindPerk(string perkId)
        {
            foreach (PerkObject perk in PerkObject.All)
            {
                if (perk.StringId == perkId)
                {
                    return perk;
                }
            }

            return null;
        }

        private static Dictionary<string, int> CurrentFocus(Hero hero)
        {
            var focus = new Dictionary<string, int>();
            foreach (string skillId in HeroStatsAdapter.KnownSkillIds())
            {
                SkillObject skill = HeroStatsAdapter.SkillFor(skillId);
                if (skill != null)
                {
                    focus[skillId] = hero.HeroDeveloper.GetFocus(skill);
                }
            }

            return focus;
        }

        /// <summary>The attribute governing a skill, taken from vanilla rather than hard-coded.</summary>
        private static CharacterAttribute AttributeFor(string skillId)
        {
            SkillObject skill = HeroStatsAdapter.SkillFor(skillId);
            CharacterAttribute[] attributes = skill?.Attributes;
            return attributes != null && attributes.Length > 0 ? attributes[0] : null;
        }
    }
}
