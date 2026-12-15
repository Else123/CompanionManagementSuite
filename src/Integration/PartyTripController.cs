using System.Collections.Generic;
using CompanionSuite.Diagnostics;
using CompanionSuite.Trips;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// The only place that moves a party for a trip: reads the live situation into the engine-free trip
    /// types, sends the party to a town and gives it back to the AI.
    ///
    /// Steering follows vanilla <c>AiVisitSettlementBehavior</c>: while a trip is Travelling the AI tick
    /// (<c>CampaignEvents.AiHourlyTickEvent</c>) gets one extra <c>GoToSettlement</c> behaviour for the town with a
    /// high score, see <see cref="TripScore"/> and <see cref="AddTripScore"/>. Nothing is locked: the AI keeps
    /// its flee/avoid initiative behaviour (which is decided outside this score table), and no saved AI flag is ever
    /// touched, so a save taken mid-trip is clean.
    /// </summary>
    public sealed class PartyTripController
    {
        /// <summary>
        /// Score of the trip behaviour in the AI think table. The AI takes the highest score and acts on it when the
        /// score exceeds a small threshold (0.03 for a settlement visit) and a random roll against the score succeeds
        /// (<c>AiPartyThinkBehavior.PartyHourlyAiTick</c>), so any score of at least 1 is certain. Vanilla's
        /// "good enough" visit score is 8 (<c>AiVisitSettlementBehavior.GoodEnoughScore</c>) and its base visit score
        /// 1.6; 10 beats both, so normal visit and patrol choices lose. Fleeing and avoiding enemies are not entries of
        /// this table: <c>MobilePartyAi.GetBehaviors</c> asks the initiative model separately and lets a flee/engage
        /// behaviour with score above 1 override the default behaviour unless <c>DoNotMakeNewDecisions</c> is set,
        /// which we never set. So the trip loses to flee/avoid by construction.
        /// </summary>
        public const float TripScore = 10f;

        /// <summary>What blocks a trip right now: army, battle (map event) or siege (besieging, or inside a besieged town).</summary>
        public static PartySituation ReadSituation(MobileParty party)
        {
            if (party == null)
            {
                return new PartySituation(true, true, true);
            }

            bool inSiege = party.SiegeEvent != null
                || party.BesiegedSettlement != null
                || (party.CurrentSettlement != null && party.CurrentSettlement.IsUnderSiege);
            return new PartySituation(party.Army != null, party.MapEvent != null, inSiege, party.CurrentSettlement != null);
        }

        /// <summary>The live state of a trip's target town.</summary>
        public static TargetStatus ReadTarget(MobileParty party, Settlement town)
        {
            if (party == null || town == null || !town.IsTown)
            {
                return new TargetStatus(false, false, false, false);
            }

            bool atWar = FactionManager.IsAtWarAgainstFaction(party.MapFaction, town.MapFaction);
            return new TargetStatus(true, atWar, town.IsUnderSiege, party.CurrentSettlement == town);
        }

        /// <summary>One candidate per friendly, unbesieged town (an unreachable one is flagged).</summary>
        public static List<TownCandidate> BuildCandidates(MobileParty party)
        {
            var result = new List<TownCandidate>();
            if (party == null)
            {
                return result;
            }

            foreach (Settlement settlement in Settlement.All)
            {
                if (settlement == null || !settlement.IsTown || settlement.Town == null)
                {
                    continue;
                }

                // Hostile and besieged towns can never be chosen: skip them before the (costly) route search.
                if (FactionManager.IsAtWarAgainstFaction(party.MapFaction, settlement.MapFaction) || settlement.IsUnderSiege)
                {
                    continue;
                }

                MobileParty.NavigationType navType;
                float distance;
                bool fromPort;
                bool reachable = TryGetRoute(party, settlement, out navType, out distance, out fromPort);
                result.Add(new TownCandidate(
                    settlement.StringId,
                    reachable ? distance : double.MaxValue,
                    false,
                    false,
                    reachable,
                    true,
                    settlement.Culture != null ? settlement.Culture.StringId : null));
            }

            return result;
        }

        /// <summary>
        /// Navigation type and distance exactly as the vanilla AI picks them for a visit to a (non-port-targeting)
        /// settlement: land parties get <c>Default</c>, parties with naval capability may get <c>All</c>. No route
        /// = type None or an unusable distance.
        /// </summary>
        public static bool TryGetRoute(MobileParty party, Settlement settlement, out MobileParty.NavigationType navType,
            out float distance, out bool fromPort)
        {
            AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(
                party, settlement, false, out navType, out distance, out fromPort);
            return navType != MobileParty.NavigationType.None
                && distance < float.MaxValue
                && !float.IsNaN(distance)
                && distance < Campaign.MapDiagonal * 5f;
        }

        /// <summary>
        /// Starts the trip: one move order to the town, and a rethink so the target is visible at once and the AI
        /// tick scoring takes over. False if the party is the main party or no route exists.
        /// </summary>
        public bool Begin(MobileParty party, Settlement town)
        {
            if (party == null || town == null || party == MobileParty.MainParty)
            {
                return false;
            }

            MobileParty.NavigationType navType;
            float distance;
            bool fromPort;
            if (!TryGetRoute(party, town, out navType, out distance, out fromPort))
            {
                SuiteLog.Warn("trip: no route for " + party.Name + " to " + town.Name);
                SuiteLog.Count("trip", ProofOutcome.Failed);
                return false;
            }

            party.SetMoveGoToSettlement(town, navType, false);
            party.Ai.RethinkAtNextHourlyTick = true;
            SuiteLog.Trace("trip: " + party.Name + " -> " + town.Name + " (" + navType + ", distance " + distance + ")");
            return true;
        }

        /// <summary>
        /// Adds the trip behaviour (visit the town) to the party's AI think table, like vanilla's
        /// <c>AiVisitSettlementBehavior.AddBehaviorTupleWithScore</c>; false if there is no route (nothing added).
        /// </summary>
        public bool AddTripScore(MobileParty party, Settlement town, PartyThinkParams think)
        {
            MobileParty.NavigationType navType;
            float distance;
            bool fromPort;
            if (party == null || town == null || think == null || party == MobileParty.MainParty
                || !TryGetRoute(party, town, out navType, out distance, out fromPort))
            {
                return false;
            }

            var data = new AIBehaviorData(town, AiBehavior.GoToSettlement, navType, false, fromPort, false);
            float existing;
            if (think.TryGetBehaviorScore(in data, out existing))
            {
                think.SetBehaviorScore(in data, existing + TripScore);
            }
            else
            {
                think.AddBehaviorScore((data, TripScore));
            }

            return true;
        }

        /// <summary>
        /// Whether the party is still heading for the town; if not, the caller asks the AI to rethink (the scoring then
        /// steers it back) instead of issuing another order.
        /// </summary>
        public bool IsHeadingTo(MobileParty party, Settlement town)
        {
            return party != null
                && party.TargetSettlement == town
                && party.DefaultBehavior == AiBehavior.GoToSettlement;
        }

        /// <summary>Asks the AI to think again at the next hourly tick (the trip scoring then applies).</summary>
        public void Rethink(MobileParty party)
        {
            if (party != null && party != MobileParty.MainParty && party.Ai != null)
            {
                party.Ai.RethinkAtNextHourlyTick = true;
            }
        }

        /// <summary>
        /// Gives the party back to the AI (rethink at the next hourly tick). When <paramref name="halt"/> is set a party
        /// that is free to move also stops, so it does not keep walking to a town it was called off from. The main party is
        /// never touched.
        /// </summary>
        public void Restore(MobileParty party, bool halt)
        {
            if (party == null || party == MobileParty.MainParty || !party.IsActive)
            {
                return;
            }

            if (halt && party.Army == null && party.MapEvent == null && party.CurrentSettlement == null)
            {
                party.SetMoveModeHold();
            }

            party.Ai.RethinkAtNextHourlyTick = true;
        }

        /// <summary>The settlement a trip heads for, found by its saved id; null if it no longer exists.</summary>
        public static Settlement FindTown(string settlementId)
        {
            return string.IsNullOrEmpty(settlementId) ? null : Settlement.Find(settlementId);
        }
    }
}
