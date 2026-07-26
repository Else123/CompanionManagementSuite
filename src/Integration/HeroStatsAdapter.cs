using System.Collections.Generic;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Adapts a game <see cref="Hero"/> onto <see cref="IHeroStats"/>, mapping the mod's skill
    /// StringIds to vanilla <see cref="DefaultSkills"/> objects. This is the only place the
    /// suitability engine touches the game.
    /// </summary>
    public sealed class HeroStatsAdapter : IHeroStats
    {
        private static readonly Dictionary<string, SkillObject> SkillMap = new Dictionary<string, SkillObject>
        {
            { Skills.OneHanded, DefaultSkills.OneHanded },
            { Skills.TwoHanded, DefaultSkills.TwoHanded },
            { Skills.Polearm, DefaultSkills.Polearm },
            { Skills.Bow, DefaultSkills.Bow },
            { Skills.Crossbow, DefaultSkills.Crossbow },
            { Skills.Throwing, DefaultSkills.Throwing },
            { Skills.Riding, DefaultSkills.Riding },
            { Skills.Athletics, DefaultSkills.Athletics },

            // Party support role skills. Missing entries here read as 0, which silently made every
            // role candidate score zero and left the roles permanently unassigned.
            { Skills.Scouting, DefaultSkills.Scouting },
            { Skills.Steward, DefaultSkills.Steward },
            { Skills.Engineering, DefaultSkills.Engineering },
            { Skills.Medicine, DefaultSkills.Medicine },

            // Governing skills.
            { Skills.Leadership, DefaultSkills.Leadership },
            { Skills.Charm, DefaultSkills.Charm },
            { Skills.Trade, DefaultSkills.Trade },
            { Skills.Tactics, DefaultSkills.Tactics },
        };

        /// <summary>The vanilla skill behind one of the mod's skill ids, or null if unknown.</summary>
        public static SkillObject SkillFor(string skillId)
        {
            if (skillId == null)
            {
                return null;
            }

            return SkillMap.TryGetValue(skillId, out SkillObject skill) ? skill : null;
        }

        /// <summary>Every skill id the adapter can resolve.</summary>
        public static IEnumerable<string> KnownSkillIds()
        {
            return SkillMap.Keys;
        }

        private readonly Hero _hero;

        public HeroStatsAdapter(Hero hero)
        {
            _hero = hero;
        }

        public int GetSkill(string skillId)
        {
            if (_hero == null || !SkillMap.TryGetValue(skillId, out SkillObject skill))
            {
                return 0;
            }

            return _hero.GetSkillValue(skill);
        }
    }
}
