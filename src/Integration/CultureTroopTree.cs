using System;
using System.Collections.Generic;
using CompanionSuite.Diagnostics;
using CompanionSuite.Muster;
using TaleWorlds.CampaignSystem;
using TaleWorlds.ObjectSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// <see cref="ITroopTree"/> built from the game's cultures (vanilla and modded): roots are each culture's
    /// <c>BasicTroop</c> and <c>EliteBasicTroop</c>, nodes follow <c>UpgradeTargets</c>. Built lazily once per
    /// campaign; cultures without basic troops, bandit cultures and the neutral culture are skipped. Without a
    /// running campaign the tree is empty. A culture that fails to build is logged and skipped, the others stay.
    /// </summary>
    public sealed class CultureTroopTree : ITroopTree
    {
        private const string NeutralCultureId = "neutral_culture";

        private static readonly IReadOnlyList<string> NoRoots = new List<string>();

        private readonly Dictionary<string, TroopNode> _nodes = new Dictionary<string, TroopNode>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _roots = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly List<string> _cultureIds = new List<string>();
        private Campaign _builtFor;

        public TroopNode Get(string troopId)
        {
            EnsureBuilt();
            TroopNode node;
            return troopId != null && _nodes.TryGetValue(troopId, out node) ? node : null;
        }

        public IReadOnlyList<string> GetRoots(string cultureId)
        {
            EnsureBuilt();
            List<string> roots;
            return cultureId != null && _roots.TryGetValue(cultureId, out roots) ? roots : NoRoots;
        }

        /// <summary>Ids of all cultures that have at least one root troop, in game order.</summary>
        public IReadOnlyList<string> GetCultureIds()
        {
            EnsureBuilt();
            return _cultureIds;
        }

        private void EnsureBuilt()
        {
            Campaign campaign = Campaign.Current;
            if (campaign == null)
            {
                Clear();
                _builtFor = null;
                return;
            }

            if (ReferenceEquals(_builtFor, campaign))
            {
                return;
            }

            Clear();
            // Marked built before the walk: a failure is logged once, not on every lookup.
            _builtFor = campaign;
            IEnumerable<CultureObject> cultures;
            try
            {
                cultures = MBObjectManager.Instance.GetObjectTypeList<CultureObject>();
            }
            catch (Exception ex)
            {
                SuiteLog.Error("troop tree cultures", ex);
                SuiteLog.Count("muster", ProofOutcome.Failed);
                return;
            }

            foreach (CultureObject culture in cultures)
            {
                try
                {
                    AddCulture(culture);
                }
                catch (Exception ex)
                {
                    SuiteLog.Error("troop tree culture " + (culture != null ? culture.StringId : "null"), ex);
                    SuiteLog.Count("muster", ProofOutcome.Failed);
                }
            }
        }

        private void Clear()
        {
            _nodes.Clear();
            _roots.Clear();
            _cultureIds.Clear();
        }

        private void AddCulture(CultureObject culture)
        {
            // Bandit cultures (looters, sea raiders, ...) and the neutral culture have troops but no playable tree.
            if (culture == null || culture.IsBandit || culture.StringId == NeutralCultureId)
            {
                return;
            }

            var roots = new List<string>();
            AddRoot(roots, culture.BasicTroop);
            AddRoot(roots, culture.EliteBasicTroop);
            if (roots.Count == 0)
            {
                return;
            }

            _roots[culture.StringId] = roots;
            _cultureIds.Add(culture.StringId);
            foreach (string rootId in roots)
            {
                Walk(rootId);
            }
        }

        private static void AddRoot(List<string> roots, CharacterObject troop)
        {
            if (troop != null && !troop.IsHero && !roots.Contains(troop.StringId))
            {
                roots.Add(troop.StringId);
            }
        }

        /// <summary>Visits every troop reachable from the root once; the visited set makes cyclic upgrade data safe.</summary>
        private void Walk(string rootId)
        {
            var pending = new Stack<CharacterObject>();
            CharacterObject root = MBObjectManager.Instance.GetObject<CharacterObject>(rootId);
            if (root != null)
            {
                pending.Push(root);
            }

            while (pending.Count > 0)
            {
                CharacterObject troop = pending.Pop();
                if (_nodes.ContainsKey(troop.StringId))
                {
                    continue;
                }

                var targetIds = new List<string>();
                CharacterObject[] targets = troop.UpgradeTargets;
                if (targets != null)
                {
                    foreach (CharacterObject target in targets)
                    {
                        if (target != null && !target.IsHero)
                        {
                            targetIds.Add(target.StringId);
                        }
                    }
                }

                _nodes[troop.StringId] = new TroopNode(troop.StringId, troop.Tier, ClassOf(troop), targetIds);

                if (targets == null)
                {
                    continue;
                }

                for (int i = targets.Length - 1; i >= 0; i--)
                {
                    if (targets[i] != null && !targets[i].IsHero)
                    {
                        pending.Push(targets[i]);
                    }
                }
            }
        }

        private static TroopClass ClassOf(CharacterObject troop)
        {
            if (troop.IsMounted)
            {
                return troop.IsRanged ? TroopClass.HorseArcher : TroopClass.Cavalry;
            }

            return troop.IsRanged ? TroopClass.Ranged : TroopClass.Infantry;
        }
    }
}
