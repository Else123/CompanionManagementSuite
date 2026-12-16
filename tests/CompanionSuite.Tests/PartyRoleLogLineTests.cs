using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PartyRoleLogLineTests
    {
        private static string Name(string id)
        {
            switch (id)
            {
                case "hur": return "Hur the Falcon";
                case "viria": return "Viria the Dispossessed";
                case "nas": return "Naselos";
                default: return id;
            }
        }

        [Fact]
        public void KeptForPlayer_ListsReleaseAndCandidates()
        {
            var entry = new RolePlanEntry(PartySupportRole.Engineer, RolePlanAction.KeptForPlayer, null, true, "hur",
                new[] { new RoleRanking("viria", 56, 2), new RoleRanking("hur", 44, 1) }, 10, true);

            Assert.Equal(
                "party-role Engineer: you learn Engineering (skill 10, rate 2.31) -> kept for you; released Hur the Falcon (set by the automation); candidates: Viria the Dispossessed 56 (2 perks), Hur the Falcon 44 (1 perk)",
                PartyRoleLogLine.Format(entry, "Engineering", 2.309, Name));
        }

        [Fact]
        public void Assign_ShowsCapSkips()
        {
            var entry = new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Assign, "hur", false, null,
                new[] { new RoleRanking("viria", 140, 0), new RoleRanking("hur", 129, 3) }, 250, false,
                new[] { new RoleCapSkip("viria", 140, new[] { PartySupportRole.Surgeon, PartySupportRole.Quartermaster }, 0) });

            Assert.Equal(
                "party-role Scout: you learn nothing more in Scouting (skill 250, rate 0) -> assign Hur the Falcon (Scouting 129, 3 perks); at cap: Viria the Dispossessed 140 (holds Surgeon, Quartermaster)",
                PartyRoleLogLine.Format(entry, "Scouting", 0, Name));
        }

        [Fact]
        public void LeftAlone_NamesTheHolderOrNobody()
        {
            var held = new RolePlanEntry(PartySupportRole.Surgeon, RolePlanAction.LeftAlone, null, false, "nas", new RoleRanking[0], 5, false);
            var none = new RolePlanEntry(PartySupportRole.Surgeon, RolePlanAction.LeftAlone, null, false, null, new RoleRanking[0], 5, false);

            Assert.Equal("party-role Surgeon: set by you (Naselos) -> left alone", PartyRoleLogLine.Format(held, "Medicine", 1, Name));
            Assert.Equal("party-role Surgeon: set by you (nobody) -> left alone", PartyRoleLogLine.Format(none, "Medicine", 1, Name));
        }

        [Fact]
        public void NoCandidate_SaysSo()
        {
            var entry = new RolePlanEntry(PartySupportRole.Quartermaster, RolePlanAction.NoCandidate, null, false, null, new RoleRanking[0], 0, false);

            Assert.Equal("party-role Quartermaster: you learn nothing more in Steward (skill 0, rate 0) -> nobody qualified",
                PartyRoleLogLine.Format(entry, "Steward", 0, Name));
        }

        [Fact]
        public void ChangedByYou_Format()
        {
            Assert.Equal("party-role Engineer: changed by you (was Hur the Falcon, now nobody) - left alone from now on",
                PartyRoleLogLine.ChangedByYou(PartySupportRole.Engineer, "Hur the Falcon", "nobody"));
        }

        [Fact]
        public void DedupeKey_IgnoresSkillPerksCandidatesReleaseAndKeepVsAssign()
        {
            var assign = new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Assign, "hur", false, "viria",
                new[] { new RoleRanking("hur", 129, 3) }, 250, false);
            var keep = new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Keep, "hur", false, "hur",
                new[] { new RoleRanking("hur", 131, 4), new RoleRanking("viria", 50, 0) }, 260, false);
            var released = new RolePlanEntry(PartySupportRole.Engineer, RolePlanAction.KeptForPlayer, null, true, "hur",
                new[] { new RoleRanking("hur", 44, 1) }, 10, true);
            var after = new RolePlanEntry(PartySupportRole.Engineer, RolePlanAction.KeptForPlayer, null, false, null,
                new[] { new RoleRanking("hur", 45, 2) }, 11, true);

            Assert.Equal(PartyRoleLogLine.DedupeKey(assign), PartyRoleLogLine.DedupeKey(keep));
            Assert.Equal(PartyRoleLogLine.DedupeKey(released), PartyRoleLogLine.DedupeKey(after));
        }

        [Fact]
        public void DedupeKey_ChangesWithActionHeroXpAndLeftAloneHolder()
        {
            var r = new RoleRanking[0];
            string baseKey = PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Assign, "hur", false, null, r, 1, false));

            Assert.NotEqual(baseKey, PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Assign, "viria", false, null, r, 1, false)));
            Assert.NotEqual(baseKey, PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.Assign, "hur", false, null, r, 1, true)));
            Assert.NotEqual(baseKey, PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Scout, RolePlanAction.NoCandidate, null, false, null, r, 1, false)));
            Assert.NotEqual(
                PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Surgeon, RolePlanAction.LeftAlone, null, false, "nas", r, 1, false)),
                PartyRoleLogLine.DedupeKey(new RolePlanEntry(PartySupportRole.Surgeon, RolePlanAction.LeftAlone, null, false, "hur", r, 1, false)));
        }
    }
}
