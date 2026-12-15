using System;
using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Building;
using CompanionSuite.Diagnostics;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Library;
using VanillaBuilding = TaleWorlds.CampaignSystem.Settlements.Buildings.Building;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Keeps your settlements building instead of sitting idle. It acts only when a settlement's
    /// construction queue has actually run dry - an order you placed yourself is never replaced,
    /// reordered or second-guessed - and it always announces what it started and why.
    /// </summary>
    public sealed class AutoBuildBehavior : CampaignBehaviorBase
    {
        /// <summary>
        /// Highest tier a building reaches. Vanilla caps this in <c>Building.LevelUp</c> with a plain
        /// <c>if (CurrentLevel &lt; 3)</c>; there is no per-building maximum to query. Note that
        /// <c>BuildingHelper.GetTierOfBuilding</c> is *not* that maximum - despite the name it returns
        /// the building's current level, which is what made an earlier version of this class believe
        /// every settlement was already fully developed.
        /// </summary>
        private const int MaxBuildingLevel = 3;

        private readonly BuildingPlanner _planner = new BuildingPlanner();

        /// <summary>Whether idle settlements are built out automatically. Exposed through MCM.</summary>
        public static bool Enabled { get; set; } = true;

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(this, OnDailyTickSettlement);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnDailyTickSettlement(Settlement settlement)
        {
            if (settlement?.Town == null || settlement.OwnerClan != Clan.PlayerClan)
            {
                return;
            }

            if (!Enabled)
            {
                SuiteLog.Trace("auto-build " + settlement.Name + ": disabled in settings");
                return;
            }

            try
            {
                QueueNextBuilding(settlement.Town);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("auto-build for " + settlement.Name, ex);
                SuiteLog.Count("build", ProofOutcome.Failed);
            }
        }

        private void QueueNextBuilding(Town town)
        {
            // The whole feature hinges on this check: with anything queued, the player has already
            // decided what happens next and we stay out of it.
            if (town.BuildingsInProgress == null || !town.BuildingsInProgress.IsEmpty())
            {
                // Traced so the log distinguishes "nothing to do" from "never ran" - silence alone
                // cannot tell those apart.
                SuiteLog.Skip("build", town.Settlement.Name.ToString(), "queue busy - left alone");
                SuiteLog.Trace("auto-build " + town.Settlement.Name + ": queued building is "
                    + (town.CurrentBuilding?.BuildingType?.Name?.ToString() ?? "unknown"));
                return;
            }

            List<BuildingCandidate> candidates = CandidatesOf(town);
            BuildingChoice choice = _planner.PickNext(candidates, NeedOf(town, candidates));
            if (choice == null)
            {
                // Spell out the levels rather than just asserting the settlement is finished: the
                // claim is only worth anything if it can be checked against the town screen.
                SuiteLog.Skip("build", town.Settlement.Name.ToString(), "queue empty and nothing buildable");
                SuiteLog.Trace("auto-build " + town.Settlement.Name + ": levels: " + LevelSummary(candidates));
                return;
            }

            VanillaBuilding building = FindBuilding(town, choice.Candidate.BuildingId);
            if (building == null)
            {
                SuiteLog.Warn("auto-build " + town.Settlement.Name + ": building " + choice.Candidate.BuildingId + " not found");
                SuiteLog.Count("build", ProofOutcome.Failed);
                return;
            }

            BuildingHelper.ChangeCurrentBuildingQueue(new List<VanillaBuilding> { building }, town);

            string message = town.Settlement.Name + ": started " + choice.Candidate.DisplayName
                + " (" + choice.Reason + ")";
            SuiteLog.Decision("build", town.Settlement.Name.ToString(), choice.Reason,
                "queue " + choice.Candidate.DisplayName, "queue empty", "queued");
            SuiteLog.Count("build", ProofOutcome.Changed);
            InformationManager.DisplayMessage(new InformationMessage(
                "Companion Suite: " + message, Colors.Green));
        }

        private static List<BuildingCandidate> CandidatesOf(Town town)
        {
            var candidates = new List<BuildingCandidate>();
            foreach (VanillaBuilding building in town.Buildings)
            {
                BuildingType type = building?.BuildingType;
                if (type == null || building.IsCurrentlyDefault)
                {
                    // Daily default projects (festivals and the like) are a different mechanism.
                    continue;
                }

                // Vanilla's own test for "can this be worked on": GetProductionCost returns 0 both at
                // the cap and below a building's StartLevel, so it covers more than a level compare.
                bool buildable = type.GetProductionCost(building.CurrentLevel) > 0;

                candidates.Add(new BuildingCandidate(
                    type.StringId,
                    type.Name?.ToString() ?? type.StringId,
                    FocusOf(type),
                    building.CurrentLevel,
                    buildable ? MaxBuildingLevel : building.CurrentLevel));
            }

            return candidates;
        }

        /// <summary>Every building with its level, so "nothing left to build" can be verified.</summary>
        private static string LevelSummary(List<BuildingCandidate> candidates)
        {
            if (candidates.Count == 0)
            {
                return "(no buildings found)";
            }

            var summary = new System.Text.StringBuilder();
            foreach (BuildingCandidate candidate in candidates)
            {
                summary.Append(candidate.DisplayName).Append(' ').Append(candidate.CurrentLevel)
                    .Append('/').Append(candidate.MaxLevel).Append("  ");
            }

            return summary.ToString().TrimEnd();
        }

        private static SettlementNeed NeedOf(Town town, List<BuildingCandidate> candidates)
        {
            int total = 0;
            int finished = 0;
            foreach (BuildingCandidate candidate in candidates)
            {
                total++;
                if (!candidate.CanBeImproved)
                {
                    finished++;
                }
            }

            float ratio = total > 0 ? (float)finished / total : 1f;
            return new SettlementNeed(town.Loyalty, ratio);
        }

        private static VanillaBuilding FindBuilding(Town town, string buildingTypeId)
        {
            foreach (VanillaBuilding building in town.Buildings)
            {
                if (building?.BuildingType?.StringId == buildingTypeId)
                {
                    return building;
                }
            }

            return null;
        }

        /// <summary>
        /// Reduces a building's vanilla effects to the one thing it is mainly good for. The first
        /// effect that maps to a focus wins - buildings are built around a primary purpose.
        /// </summary>
        private static BuildingFocus FocusOf(BuildingType type)
        {
            foreach (BuildingEffectEnum effect in EffectsOf(type))
            {
                switch (effect)
                {
                    case BuildingEffectEnum.Loyalty:
                        return BuildingFocus.Loyalty;
                    case BuildingEffectEnum.FoodProduction:
                    case BuildingEffectEnum.FoodStock:
                        return BuildingFocus.Food;
                    case BuildingEffectEnum.ConstructionPerDay:
                        return BuildingFocus.Construction;
                    case BuildingEffectEnum.SecurityPerDay:
                        return BuildingFocus.Security;
                    case BuildingEffectEnum.Prosperity:
                    case BuildingEffectEnum.TaxPerDay:
                    case BuildingEffectEnum.TariffIncome:
                        return BuildingFocus.Prosperity;
                    case BuildingEffectEnum.GarrisonCapacity:
                    case BuildingEffectEnum.Militia:
                        return BuildingFocus.Military;
                }
            }

            return BuildingFocus.Other;
        }

        private static IEnumerable<BuildingEffectEnum> EffectsOf(BuildingType type)
        {
            foreach (BuildingEffectEnum effect in (BuildingEffectEnum[])Enum.GetValues(typeof(BuildingEffectEnum)))
            {
                if (type.GetBaseBuildingEffectAmount(effect, 1) > 0f)
                {
                    yield return effect;
                }
            }
        }
    }
}
