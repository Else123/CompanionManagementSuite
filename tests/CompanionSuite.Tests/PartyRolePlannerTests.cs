using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PartyRolePlannerTests
    {
        private static RoleCandidate Hero(string id, (PartySupportRole role, int perks)[] perks, params (string skill, int value)[] skills)
        {
            var stats = new FakeHeroStats();
            foreach ((string skill, int value) in skills)
            {
                stats.With(skill, value);
            }

            var dict = new Dictionary<PartySupportRole, int>();
            foreach ((PartySupportRole role, int count) in perks)
            {
                dict[role] = count;
            }

            return new RoleCandidate(id, stats, dict);
        }

        private static RoleCandidate Viria()
        {
            return Hero("viria", new[] { (PartySupportRole.Engineer, 2) },
                (Skills.Medicine, 73), (Skills.Steward, 66), (Skills.Engineering, 56));
        }

        private static RoleCandidate Hur()
        {
            return Hero("hur", new[] { (PartySupportRole.Engineer, 1) },
                (Skills.Scouting, 129), (Skills.Engineering, 44));
        }

        private static Dictionary<PartySupportRole, PlayerRoleInfo> Player(params (PartySupportRole role, int skill, bool xp)[] infos)
        {
            var d = new Dictionary<PartySupportRole, PlayerRoleInfo>();
            foreach ((PartySupportRole role, int skill, bool xp) in infos)
            {
                d[role] = new PlayerRoleInfo(skill, xp);
            }

            return d;
        }

        private sealed class PartyRoleInfoShim
        {
            public PartyRoleInfoShim(int skill, bool xp)
            {
                Info = new PlayerRoleInfo(skill, xp);
            }

            public PlayerRoleInfo Info { get; }
        }

        private static Dictionary<PartySupportRole, string> Live(params (PartySupportRole role, string hero)[] holders)
        {
            var d = new Dictionary<PartySupportRole, string>();
            foreach ((PartySupportRole role, string hero) in holders)
            {
                d[role] = hero;
            }

            return d;
        }

        private static PartyRolePlan Plan(
            IReadOnlyList<RoleCandidate> candidates,
            Dictionary<PartySupportRole, string> live,
            PartyRoleLedger ledger,
            Dictionary<PartySupportRole, PlayerRoleInfo> player,
            int cap = 2,
            Dictionary<string, int> held = null)
        {
            return PartyRolePlanner.Plan(candidates, live, ledger, cap, held, player);
        }

        [Fact]
        public void RealCase_PlayerGainsEngineeringXp_EngineerKeptForPlayer()
        {
            var candidates = new List<RoleCandidate> { Viria(), Hur() };

            var plan = Plan(candidates, Live(), new PartyRoleLedger(),
                Player((PartySupportRole.Engineer, 10, true)));

            RolePlanEntry eng = plan.For(PartySupportRole.Engineer);
            Assert.Equal(RolePlanAction.KeptForPlayer, eng.Action);
            Assert.Null(eng.HeroId);
            Assert.False(eng.Release);
            Assert.Equal(10, eng.PlayerSkill);
            Assert.True(eng.PlayerCanGainXp);
            Assert.Equal("viria", eng.Ranked[0].HeroId);
            Assert.Equal(RolePlanAction.Assign, plan.For(PartySupportRole.Scout).Action);
            Assert.Equal("hur", plan.For(PartySupportRole.Scout).HeroId);
            Assert.Equal("viria", plan.For(PartySupportRole.Surgeon).HeroId);
            Assert.Equal("viria", plan.For(PartySupportRole.Quartermaster).HeroId);
        }

        [Fact]
        public void PlayerGainsNoXp_RoleIsAssigned_RateZeroOrSkillCap()
        {
            var candidates = new List<RoleCandidate> { Viria(), Hur() };

            foreach (bool xp in new[] { PlayerRoleXp.CanGainXp(0, 10), PlayerRoleXp.CanGainXp(1.0, 1023) })
            {
                var plan = Plan(candidates, Live(), new PartyRoleLedger(),
                    Player((PartySupportRole.Engineer, 10, xp)));

                Assert.False(xp);
                Assert.Equal(RolePlanAction.Assign, plan.For(PartySupportRole.Engineer).Action);
            }
        }

        [Fact]
        public void Release_WhenPlayerGainsXp_AndHolderIsAutomationOwned()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Engineer, "hur");

            var plan = Plan(new List<RoleCandidate> { Hur() },
                Live((PartySupportRole.Engineer, "hur")), ledger,
                Player((PartySupportRole.Engineer, 10, true)));

            RolePlanEntry eng = plan.For(PartySupportRole.Engineer);
            Assert.Equal(RolePlanAction.KeptForPlayer, eng.Action);
            Assert.True(eng.Release);
        }

        [Fact]
        public void LegacySave_SeedThenXpRuleReleasesAutoHolder()
        {
            var live = Live((PartySupportRole.Engineer, "hur"), (PartySupportRole.Scout, "player"));
            var ledger = new PartyRoleLedger();
            ledger.SeedFromLegacy(live, id => id == "hur");

            var plan = Plan(new List<RoleCandidate> { Hur() }, live, ledger,
                Player((PartySupportRole.Engineer, 10, true), (PartySupportRole.Scout, 5, true)));

            Assert.True(plan.For(PartySupportRole.Engineer).Release);
            Assert.Equal(RolePlanAction.LeftAlone, plan.For(PartySupportRole.Scout).Action);
        }

        [Fact]
        public void NoAssignee_BecomesManual_AndIsNeverReassigned()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");
            ledger.Reconcile(Live());

            var plan = Plan(new List<RoleCandidate> { Hur() }, Live(), ledger, Player());

            Assert.Equal(RolePlanAction.LeftAlone, plan.For(PartySupportRole.Scout).Action);
            Assert.False(plan.For(PartySupportRole.Scout).Release);
        }

        [Fact]
        public void ManualRole_IsLeftAlone_EvenWhenPlayerGainsXp()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Engineer, "hur");
            ledger.Reconcile(Live((PartySupportRole.Engineer, "viria")));

            var plan = Plan(new List<RoleCandidate> { Hur(), Viria() },
                Live((PartySupportRole.Engineer, "viria")), ledger,
                Player((PartySupportRole.Engineer, 10, true)));

            RolePlanEntry eng = plan.For(PartySupportRole.Engineer);
            Assert.Equal(RolePlanAction.LeftAlone, eng.Action);
            Assert.False(eng.Release);
        }

        [Fact]
        public void RoleHeldByNonAutoHero_IsLeftAlone()
        {
            var plan = Plan(new List<RoleCandidate> { Hur() },
                Live((PartySupportRole.Scout, "someone_else")), new PartyRoleLedger(),
                Player((PartySupportRole.Scout, 10, true)));

            Assert.Equal(RolePlanAction.LeftAlone, plan.For(PartySupportRole.Scout).Action);
            Assert.False(plan.For(PartySupportRole.Scout).Release);
        }

        [Fact]
        public void KeepWhenAlreadyHeldByChosenHero()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");

            var plan = Plan(new List<RoleCandidate> { Hur() },
                Live((PartySupportRole.Scout, "hur")), ledger, Player());

            Assert.Equal(RolePlanAction.Keep, plan.For(PartySupportRole.Scout).Action);
            Assert.Equal("hur", plan.For(PartySupportRole.Scout).HeroId);
        }

        [Fact]
        public void NoCandidate_WhenNobodyHasSkill()
        {
            var plan = Plan(new List<RoleCandidate> { Hur() }, Live(), new PartyRoleLedger(), Player());

            Assert.Equal(RolePlanAction.NoCandidate, plan.For(PartySupportRole.Surgeon).Action);
        }

        [Fact]
        public void LeftAloneRolesCountAgainstTheHeroCap()
        {
            // Hur holds Scout by hand (non-ledger) and Quartermaster by hand: at cap 2 he cannot take Engineer.
            var hur = Hero("hur", new (PartySupportRole, int)[0], (Skills.Scouting, 100), (Skills.Steward, 50), (Skills.Engineering, 90));
            var live = Live((PartySupportRole.Scout, "hur"), (PartySupportRole.Quartermaster, "hur"));

            var plan = Plan(new List<RoleCandidate> { hur }, live, new PartyRoleLedger(), Player());

            Assert.Equal(RolePlanAction.NoCandidate, plan.For(PartySupportRole.Engineer).Action);
            RoleCapSkip skip = Assert.Single(plan.For(PartySupportRole.Engineer).CapSkipped);
            Assert.Equal("hur", skip.HeroId);
            Assert.Equal(2, skip.HeldRoles.Count);
        }

        [Fact]
        public void CapSkip_RecordsBestBySkillCandidateAtCap()
        {
            // Viria is best at Engineer (56 vs 44) but already takes Surgeon and Quartermaster; Hur gets it.
            var viria = Hero("viria", new (PartySupportRole, int)[0], (Skills.Medicine, 73), (Skills.Steward, 66), (Skills.Engineering, 56));
            var hur = Hero("hur", new (PartySupportRole, int)[0], (Skills.Engineering, 44));

            var plan = Plan(new List<RoleCandidate> { viria, hur }, Live(), new PartyRoleLedger(), Player());

            RolePlanEntry eng = plan.For(PartySupportRole.Engineer);
            Assert.Equal("hur", eng.HeroId);
            RoleCapSkip skip = Assert.Single(eng.CapSkipped);
            Assert.Equal("viria", skip.HeroId);
            Assert.Equal(56, skip.Skill);
            Assert.Equal(new[] { PartySupportRole.Quartermaster, PartySupportRole.Surgeon }, skip.HeldRoles.OrderBy(r => (int)r));
        }

        [Fact]
        public void RolesAlreadyHeldOutside_ConsumeCap()
        {
            var plan = Plan(new List<RoleCandidate> { Hur() }, Live(), new PartyRoleLedger(), Player(),
                cap: 1, held: new Dictionary<string, int> { { "hur", 1 } });

            Assert.Equal(RolePlanAction.NoCandidate, plan.For(PartySupportRole.Scout).Action);
        }

        // PartyJobStatus

        private static PartyJobInfo Status(PartyRolePlan plan, string id, bool inParty = true,
            AutomationLevel level = AutomationLevel.Auto, params PartySupportRole[] held)
        {
            return PartyJobStatus.Evaluate(plan, id, inParty, level, held);
        }

        [Fact]
        public void Status_NotInParty_And_AutomationOff()
        {
            PartyRolePlan plan = Plan(new List<RoleCandidate> { Hur() }, Live(), new PartyRoleLedger(), Player());

            Assert.Equal(PartyJobState.NotInParty, Status(plan, "hur", inParty: false).State);
            Assert.Equal(PartyJobState.AutomationOff, Status(plan, "hur", level: AutomationLevel.Off).State);
        }

        [Fact]
        public void Status_HoldsRoles_FromLiveOrPlan()
        {
            PartyRolePlan plan = Plan(new List<RoleCandidate> { Hur() }, Live(), new PartyRoleLedger(), Player());

            PartyJobInfo live = Status(plan, "hur", held: PartySupportRole.Engineer);
            Assert.Equal(PartyJobState.HoldsRoles, live.State);
            Assert.Equal(PartySupportRole.Engineer, live.Role);
            Assert.Equal(PartyJobState.HoldsRoles, Status(plan, "hur").State);
        }

        [Fact]
        public void Status_KeptForPlayer()
        {
            var hur = Hero("hur", new (PartySupportRole, int)[0], (Skills.Engineering, 44));
            PartyRolePlan plan = Plan(new List<RoleCandidate> { hur }, Live(), new PartyRoleLedger(),
                Player((PartySupportRole.Engineer, 10, true)));

            PartyJobInfo info = Status(plan, "hur");

            Assert.Equal(PartyJobState.KeptForPlayer, info.State);
            Assert.Equal(PartySupportRole.Engineer, info.Role);
        }

        [Fact]
        public void Status_OthersBetter()
        {
            var a = Hero("a", new (PartySupportRole, int)[0], (Skills.Scouting, 100));
            var b = Hero("b", new (PartySupportRole, int)[0], (Skills.Scouting, 50));
            PartyRolePlan plan = Plan(new List<RoleCandidate> { a, b }, Live(), new PartyRoleLedger(), Player());

            PartyJobInfo info = Status(plan, "b");

            Assert.Equal(PartyJobState.OthersBetter, info.State);
            Assert.Equal(PartySupportRole.Scout, info.Role);
            Assert.Equal("a", info.OtherHeroId);
        }

        [Fact]
        public void Status_AllTaken_WhenManualHolder()
        {
            var b = Hero("b", new (PartySupportRole, int)[0], (Skills.Scouting, 50));
            PartyRolePlan plan = Plan(new List<RoleCandidate> { b },
                Live((PartySupportRole.Scout, "player")), new PartyRoleLedger(), Player());

            PartyJobInfo info = Status(plan, "b");

            Assert.Equal(PartyJobState.AllTaken, info.State);
            Assert.Equal("player", info.OtherHeroId);
        }

        [Fact]
        public void Status_NoSkill()
        {
            var nobody = Hero("n", new (PartySupportRole, int)[0]);
            PartyRolePlan plan = Plan(new List<RoleCandidate> { nobody, Hur() }, Live(), new PartyRoleLedger(), Player());

            Assert.Equal(PartyJobState.NoSkill, Status(plan, "n").State);
        }

        [Fact]
        public void Status_AtRoleCap()
        {
            var viria = Hero("viria", new (PartySupportRole, int)[0], (Skills.Medicine, 73), (Skills.Steward, 66), (Skills.Engineering, 56));
            var hur = Hero("hur", new (PartySupportRole, int)[0], (Skills.Engineering, 44));
            PartyRolePlan plan = Plan(new List<RoleCandidate> { viria, hur }, Live(), new PartyRoleLedger(), Player());

            PartyJobInfo info = Status(plan, "viria");

            Assert.Equal(PartyJobState.AtRoleCap, info.State);
            Assert.Equal(PartySupportRole.Engineer, info.Role);
            Assert.Equal("hur", info.OtherHeroId);
            Assert.Equal(2, info.HeldRoles.Count);
        }

        [Fact]
        public void PlayerRoleXp_Rules()
        {
            Assert.True(PlayerRoleXp.CanGainXp(0.5, 1022));
            Assert.False(PlayerRoleXp.CanGainXp(0.5, 1023));
            Assert.False(PlayerRoleXp.CanGainXp(0, 10));
            Assert.False(PlayerRoleXp.CanGainXp(-1, 10));
        }

        [Fact]
        public void Holder_NoLongerCandidate_IsLeftAlone_ButRecordKept()
        {
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Scout, "hur");
            var live = Live((PartySupportRole.Scout, "hur"));

            // hur is no longer an Auto candidate (only viria is): his role is not touched even though the player gains XP.
            var plan = Plan(new List<RoleCandidate> { Viria() }, live, ledger, Player((PartySupportRole.Scout, 5, true)));
            Assert.Equal(RolePlanAction.LeftAlone, plan.For(PartySupportRole.Scout).Action);
            Assert.False(plan.For(PartySupportRole.Scout).Release);
            Assert.Equal("hur", ledger.RecordedHolder(PartySupportRole.Scout));

            // Switched back to Auto: automation-owned again, released because the player gains XP.
            var back = Plan(new List<RoleCandidate> { Hur(), Viria() }, live, ledger, Player((PartySupportRole.Scout, 5, true)));
            Assert.Equal(RolePlanAction.KeptForPlayer, back.For(PartySupportRole.Scout).Action);
            Assert.True(back.For(PartySupportRole.Scout).Release);
        }

        [Fact]
        public void Status_SuggestIsAutomationOff()
        {
            PartyRolePlan plan = Plan(new List<RoleCandidate> { Hur() }, Live(), new PartyRoleLedger(), Player());

            Assert.Equal(PartyJobState.AutomationOff, Status(plan, "hur", level: AutomationLevel.Suggest).State);
        }
    }
}
