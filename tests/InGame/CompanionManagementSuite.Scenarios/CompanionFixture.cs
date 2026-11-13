using System;
using System.IO;
using System.Linq;
using System.Text;
using CompanionSuite.Diagnostics;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// Shared setup for the companion scenarios: hires companions the way the vanilla hire dialog
    /// does and holds the setup checks every scenario starts with. The scenarios share one campaign,
    /// so each of them normalizes whatever it measures instead of relying on another one.
    /// </summary>
    internal static class CompanionFixture
    {
        private const string TemplateId = "spc_wanderer_empire_0";
        private const string BirthCultureId = "empire";
        private const int AgeAboveComesOfAge = 10;

        /// <summary>
        /// Checks that the mod, the campaign and the fixture's assumptions are in place and that
        /// nothing can write a save. Returns false when a scenario cannot go on.
        /// </summary>
        public static bool CommonSetup(IScenarioContext ctx)
        {
            bool services = SuiteServices.EquipService != null
                && SuiteServices.RoleService != null
                && SuiteServices.DevelopmentService != null;
            ctx.Check("setup.services", services,
                "SuiteServices.EquipService, RoleService and DevelopmentService set", services ? "ok" : "at least one is null");

            bool behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>() != null;
            ctx.Check("setup.behavior", behavior, typeof(CompanionSuiteBehavior).FullName + " registered", behavior ? "ok" : "null");

            CharacterObject template = FindTemplate();
            Settlement town = FindBirthTown();
            bool hirable = template != null && town != null;
            ctx.Check("setup.template", hirable,
                TemplateId + " and a " + BirthCultureId + " town exist",
                (template == null ? "template missing" : "template ok") + ", " + (town == null ? "town missing" : "town ok"));

            int interval = Campaign.Current.SaveHandler.AutoSaveInterval;
            ctx.Check("setup.autosave-off", interval == -1, "AutoSaveInterval == -1", interval.ToString());

            return services && behavior && hirable && interval == -1;
        }

        /// <summary>
        /// Creates a companion from the fixed template in the first empire town (by StringId) and
        /// hires it into the main party, mirroring the vanilla wanderer spawn and hire dialog.
        /// </summary>
        public static Hero Hire(IScenarioContext ctx, string tag)
        {
            int age = Campaign.Current.Models.AgeModel.HeroComesOfAge + AgeAboveComesOfAge;
            Hero hero = HeroCreator.CreateSpecialHero(FindTemplate(), FindBirthTown(), null, null, age);
            hero.ChangeState(Hero.CharacterStates.Active);
            AddCompanionAction.Apply(Clan.PlayerClan, hero);
            AddHeroToPartyAction.Apply(hero, MobileParty.MainParty, false);
            ctx.Log("hired companion " + tag + " (" + hero.StringId + ")");
            return hero;
        }

        /// <summary>The hero travels with the main party and the suite manages it.</summary>
        public static bool CheckJoined(IScenarioContext ctx, Hero hero, string tag)
        {
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            bool inParty = hero.PartyBelongedTo == MobileParty.MainParty;
            bool managed = behavior.ManagedHeroes().Contains(hero);
            ctx.Check("setup.joined." + tag, inParty && managed,
                "PartyBelongedTo == MainParty and in ManagedHeroes", "inParty " + inParty + ", managed " + managed);
            return inParty && managed;
        }

        public static void SetSkill(Hero hero, SkillObject skill, int value)
        {
            hero.HeroDeveloper.SetInitialSkillLevel(skill, value);
        }

        public static void GivePoints(Hero hero, int focus, int attributes)
        {
            hero.HeroDeveloper.UnspentFocusPoints = focus;
            hero.HeroDeveloper.UnspentAttributePoints = attributes;
        }

        /// <summary>Empties every slot of the battle equipment (CreateSpecialHero picks gear at random).</summary>
        public static void ClearBattleEquipment(Hero hero)
        {
            for (int slot = 0; slot < (int)EquipmentIndex.NumEquipmentSetSlots; slot++)
            {
                hero.BattleEquipment.AddEquipmentToSlotWithoutAgent((EquipmentIndex)slot, new EquipmentElement());
            }
        }

        /// <summary>Length of the mod log now, or 0 when it is not open.</summary>
        public static long LogLength()
        {
            string path = SuiteLog.LogPath;
            return path != null && File.Exists(path) ? new FileInfo(path).Length : 0;
        }

        /// <summary>
        /// Mod log text appended after <paramref name="offset"/>, or null when there is no log file or
        /// the offset lies beyond its end (the log was replaced, so nothing can be said about it).
        /// </summary>
        public static string ReadLogSince(long offset)
        {
            string path = SuiteLog.LogPath;
            if (path == null || !File.Exists(path))
            {
                return null;
            }

            // The game keeps the file open for writing, hence ReadWrite sharing.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (offset < 0 || offset > stream.Length)
                {
                    return null;
                }

                stream.Seek(offset, SeekOrigin.Begin);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private static CharacterObject FindTemplate()
        {
            return MBObjectManager.Instance.GetObject<CharacterObject>(TemplateId);
        }

        private static Settlement FindBirthTown()
        {
            return Settlement.All
                .Where(s => s.IsTown && s.Culture != null && s.Culture.StringId == BirthCultureId)
                .OrderBy(s => s.StringId, StringComparer.Ordinal)
                .FirstOrDefault();
        }
    }
}
