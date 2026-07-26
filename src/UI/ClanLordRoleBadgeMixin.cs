using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using CompanionSuite.Core;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Shows each clan hero's combat role inline in the vanilla clan screen, so the assignment is
    /// visible where the player already looks instead of only inside the suite's own menu.
    ///
    /// Deliberately a view-model mixin that rewrites an existing display property rather than a prefab
    /// patch inserting a new widget: no vanilla layout file is touched, so nothing breaks if TaleWorlds
    /// reshuffles the clan screen. <c>Name</c> here is the row's display copy - the hero's actual name
    /// is never modified.
    /// </summary>
    [ViewModelMixin("RefreshValues")]
    internal sealed class ClanLordRoleBadgeMixin : BaseViewModelMixin<ClanLordItemVM>
    {
        /// <summary>Whether the badge is drawn. Exposed through MCM.</summary>
        public static bool Enabled { get; set; } = true;

        public ClanLordRoleBadgeMixin(ClanLordItemVM vm)
            : base(vm)
        {
        }

        public override void OnRefresh()
        {
            ClanLordItemVM vm = ViewModel;
            if (!Enabled || vm == null)
            {
                return;
            }

            Hero hero = vm.GetHero();
            if (hero == null)
            {
                return;
            }

            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            CompanionProfile profile = behavior.GetProfile(hero);
            CombatArchetype archetype = profile.Archetype != CombatArchetype.Undefined
                ? profile.Archetype
                : behavior.SuggestArchetype(hero).Archetype;

            // Built from the hero's own name, never from the current display value, so repeated
            // refreshes cannot stack the prefix.
            vm.Name = RoleBadge.Decorate(hero.Name?.ToString(), archetype);
        }
    }
}
