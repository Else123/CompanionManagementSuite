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
            if (!Enabled || settlement?.Town == null || settlement.OwnerClan != Clan.PlayerClan)
            {
                return;
            }

            try
            {
                QueueNextBuilding(settlement.Town);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("auto-build for " + settlement.Name, ex);
            }
        }

        private void QueueNextBuilding(Town town)
        {
            // The whole feature hinges on this check: with anything queued, the player has already
            // decided what happens next and we stay out of it.
            if (town.BuildingsInProgress == null || !town.BuildingsInProgress.IsEmpty())
            {
                return;
            }

            List<BuildingCandidate> candidates = CandidatesOf(town);
            BuildingChoice choice = _planner.PickNext(candidates, NeedOf(town, candidates));
            if (choice == null)
            {
                return;
            }

            VanillaBuilding building = FindBuilding(town, choice.Candidate.BuildingId);
            if (building == null)
            {
                return;
            }

            BuildingHelper.ChangeCurrentBuildingQueue(new List<VanillaBuilding> { building }, town);

            string message = town.Settlement.Name + ": started " + choice.Candidate.DisplayName
                + " (" + choice.Reason + ")";
            SuiteLog.Line("auto-build - " + message);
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

                candidates.Add(new BuildingCandidate(
                    type.StringId,
                    type.Name?.ToString() ?? type.StringId,
                    FocusOf(type),
                    building.CurrentLevel,
                    BuildingHelper.GetTierOfBuilding(type, town)));
            }

            return candidates;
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
