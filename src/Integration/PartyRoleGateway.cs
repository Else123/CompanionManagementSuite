using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Reads and writes vanilla party support roles on the player's party. Isolates the mapping
    /// between the suite's <see cref="PartySupportRole"/> and vanilla <see cref="PartyRole"/>.
    /// </summary>
    public static class PartyRoleGateway
    {
        public static PartyRole ToVanilla(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return PartyRole.Scout;
                case PartySupportRole.Quartermaster: return PartyRole.Quartermaster;
                case PartySupportRole.Engineer: return PartyRole.Engineer;
                case PartySupportRole.Surgeon: return PartyRole.Surgeon;
                default: return PartyRole.None;
            }
        }

        /// <summary>Hero currently holding the role in the player's party, or null.</summary>
        public static Hero GetHolder(PartySupportRole role)
        {
            MobileParty party = MobileParty.MainParty;
            return party?.GetRoleHolder(ToVanilla(role));
        }

        /// <summary>
        /// Assign a hero to a role. Returns false when nothing changed (already the holder, or no party).
        /// </summary>
        public static bool Assign(PartySupportRole role, Hero hero)
        {
            MobileParty party = MobileParty.MainParty;
            if (party == null || hero == null)
            {
                return false;
            }

            PartyRole vanillaRole = ToVanilla(role);
            if (vanillaRole == PartyRole.None || party.GetRoleHolder(vanillaRole) == hero)
            {
                return false;
            }

            party.SetHeroPartyRole(hero, vanillaRole);

            // Vanilla can refuse or reroute an assignment (role cap, hero not eligible), so report
            // what actually happened rather than assuming the call took effect.
            return party.GetRoleHolder(vanillaRole) == hero;
        }

        /// <summary>
        /// Party roles the hero holds that the suite does not manage - the War Sails first mate and
        /// navigator. They consume vanilla's per-hero role cap, so the advisor has to know about them
        /// or it will push a hero over the cap and have one of these silently dropped.
        /// </summary>
        public static int UnmanagedRolesHeldBy(Hero hero)
        {
            MobileParty party = MobileParty.MainParty;
            if (party == null || hero == null)
            {
                return 0;
            }

            int held = 0;
            if (party.GetRoleHolder(PartyRole.FirstMate) == hero)
            {
                held++;
            }

            if (party.GetRoleHolder(PartyRole.Navigator) == hero)
            {
                held++;
            }

            return held;
        }

        /// <summary>
        /// How many support roles a single hero may hold, per the campaign's own model. Assigning
        /// beyond this makes the game silently drop one of the hero's existing roles.
        /// </summary>
        public static int MaxRolesPerHero()
        {
            return Campaign.Current?.Models?.ClanMemberPartyRoleModel?.MaximumPartyRoleAssignmentCount ?? 1;
        }

        /// <summary>
        /// Sets the role's holder to nobody (the game then lets the party leader act in it). Returns false when
        /// nothing changed (already nobody, or no party).
        /// </summary>
        public static bool Release(PartySupportRole role)
        {
            MobileParty party = MobileParty.MainParty;
            PartyRole vanillaRole = ToVanilla(role);
            if (party == null || vanillaRole == PartyRole.None || party.GetRoleHolder(vanillaRole) == null)
            {
                return false;
            }

            party.SetHeroPartyRole(null, vanillaRole);
            return party.GetRoleHolder(vanillaRole) == null;
        }

        /// <summary>Current holder hero id per managed role; a role nobody holds is absent.</summary>
        public static Dictionary<PartySupportRole, string> LiveHolders()
        {
            var holders = new Dictionary<PartySupportRole, string>();
            foreach (PartySupportRole role in ManagedRoles)
            {
                Hero holder = GetHolder(role);
                if (holder != null)
                {
                    holders[role] = holder.StringId;
                }
            }

            return holders;
        }

        public static readonly PartySupportRole[] ManagedRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };

        /// <summary>The automatic pass only makes sense while the player leads the main party.</summary>
        public static bool PlayerLeadsMainParty()
        {
            return MobileParty.MainParty != null && MobileParty.MainParty.LeaderHero == Hero.MainHero;
        }

        /// <summary>
        /// The player's standing for the role's skill: his skill value and whether the game's own model
        /// (so other mods' models count) still gives him XP in it. Null when it cannot be read (no skill,
        /// no player, no model): that must never be taken as "cannot gain XP".
        /// </summary>
        public static PlayerRoleInfo PlayerInfo(PartySupportRole role, out double learningRate)
        {
            learningRate = 0;
            SkillObject skill = HeroStatsAdapter.SkillFor(PartyRoleAdvisor.SkillFor(role));
            Hero player = Hero.MainHero;
            if (skill == null || player == null || Campaign.Current?.Models?.CharacterDevelopmentModel == null)
            {
                return null;
            }

            int value = player.GetSkillValue(skill);
            learningRate = Campaign.Current.Models.CharacterDevelopmentModel
                .CalculateLearningRate(player.CharacterAttributes, player.HeroDeveloper.GetFocus(skill), value, skill).ResultNumber;
            return new PlayerRoleInfo(value, PlayerRoleXp.CanGainXp(learningRate, value));
        }

        /// <summary>Per role, how many perks of the role's skill the hero owns.</summary>
        public static Dictionary<PartySupportRole, int> PerkCounts(Hero hero)
        {
            var counts = new Dictionary<PartySupportRole, int>();
            if (hero == null || Campaign.Current == null)
            {
                return counts;
            }

            foreach (PartySupportRole role in ManagedRoles)
            {
                SkillObject skill = HeroStatsAdapter.SkillFor(PartyRoleAdvisor.SkillFor(role));
                int n = 0;
                foreach (PerkObject perk in PerkObject.All)
                {
                    if (perk.Skill == skill && hero.GetPerkValue(perk))
                    {
                        n++;
                    }
                }

                counts[role] = n;
            }

            return counts;
        }
    }
}
