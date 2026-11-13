using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// CS-2: with the vanilla limit of two roles per hero, the role advisor's recommendation reaches
    /// the party. C is the best at three roles but may hold only two, so the quartermaster goes to B.
    /// </summary>
    public sealed class RolesApplyScenario : IScenario
    {
        private static readonly PartySupportRole[] Roles =
        {
            PartySupportRole.Scout, PartySupportRole.Quartermaster,
            PartySupportRole.Engineer, PartySupportRole.Surgeon,
        };

        public string Id => "companion.roles-apply";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            int maxRoles = PartyRoleGateway.MaxRolesPerHero();
            ctx.Check("setup.role-limit", maxRoles == 2, "2", maxRoles.ToString());
            if (maxRoles != 2)
            {
                yield break;
            }

            Hero a = CompanionFixture.Hire(ctx, "A");
            Hero b = CompanionFixture.Hire(ctx, "B");
            Hero c = CompanionFixture.Hire(ctx, "C");
            // Non-short-circuit '&' on purpose: every hero gets its own setup.joined check reported.
            if (!(CompanionFixture.CheckJoined(ctx, a, "A")
                & CompanionFixture.CheckJoined(ctx, b, "B")
                & CompanionFixture.CheckJoined(ctx, c, "C")))
            {
                yield break;
            }

            // Every role candidate (the main hero included) starts from zero, so only A, B and C
            // can be recommended and the outcome does not depend on the world's random heroes.
            foreach (Hero candidate in RoleCandidates())
            {
                foreach (SkillObject skill in RoleSkills())
                {
                    CompanionFixture.SetSkill(candidate, skill, 0);
                }
            }

            CompanionFixture.SetSkill(a, DefaultSkills.Scouting, 200);
            CompanionFixture.SetSkill(b, DefaultSkills.Steward, 120);
            CompanionFixture.SetSkill(c, DefaultSkills.Engineering, 150);
            CompanionFixture.SetSkill(c, DefaultSkills.Medicine, 140);
            CompanionFixture.SetSkill(c, DefaultSkills.Steward, 130);

            yield return ScenarioStep.Ticks(1);

            var expected = new Dictionary<PartySupportRole, Hero>
            {
                { PartySupportRole.Scout, a },
                { PartySupportRole.Quartermaster, b },
                { PartySupportRole.Engineer, c },
                { PartySupportRole.Surgeon, c },
            };
            var tags = new Dictionary<string, string>
            {
                { a.StringId, "A" }, { b.StringId, "B" }, { c.StringId, "C" },
            };

            IReadOnlyList<RoleAssignment> recommended = SuiteServices.RoleService.Recommend();
            string expectedText = Describe(Roles.Select(role => role + " " + tags[expected[role].StringId]));
            string actualText = Describe(recommended.Select(r => r.Role + " " + TagOf(tags, r.HeroId)));
            ctx.Check("recommend", actualText == expectedText, expectedText, actualText);

            int expectedChanges = Roles.Count(role => PartyRoleGateway.GetHolder(role) != expected[role]);

            int changed = SuiteServices.RoleService.ApplyRecommendation();
            ctx.Check("apply.changed", changed == expectedChanges,
                "roles whose holder differed before (" + expectedChanges + ")", changed.ToString());

            foreach (PartySupportRole role in Roles)
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                ctx.Check("holder." + role, holder == expected[role],
                    tags[expected[role].StringId], holder == null ? "nobody" : TagOf(tags, holder.StringId));
            }

            int second = SuiteServices.RoleService.ApplyRecommendation();
            ctx.Check("apply.idempotent", second == 0, "0", second.ToString());
        }

        /// <summary>The heroes the role advisor considers: managed heroes in the party plus the main hero.</summary>
        private static IEnumerable<Hero> RoleCandidates()
        {
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            var candidates = behavior.ManagedHeroes().Where(HeroEligibility.IsInMainParty).ToList();
            if (HeroEligibility.IsInMainParty(Hero.MainHero) && !candidates.Contains(Hero.MainHero))
            {
                candidates.Add(Hero.MainHero);
            }

            return candidates;
        }

        private static IEnumerable<SkillObject> RoleSkills()
        {
            yield return DefaultSkills.Scouting;
            yield return DefaultSkills.Steward;
            yield return DefaultSkills.Engineering;
            yield return DefaultSkills.Medicine;
        }

        private static string TagOf(Dictionary<string, string> tags, string heroId)
        {
            return tags.TryGetValue(heroId, out string tag) ? tag : "other";
        }

        private static string Describe(IEnumerable<string> assignments)
        {
            return string.Join(", ", assignments.OrderBy(text => text));
        }
    }
}
