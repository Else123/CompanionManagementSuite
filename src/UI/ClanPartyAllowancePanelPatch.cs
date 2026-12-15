using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Appends the allowance panel (<c>GUI/Prefabs/CompanionSuiteAllowancePanel.xml</c>) as a sibling after
    /// the wage block of the Clan > Parties right panel. Matches by prefab name, so it applies to the
    /// SandBox and the NavalDLC variant of <c>ClanPartiesRightPanel</c> alike. The inserted widget is not
    /// hidden together with the wage block; it binds its own visibility.
    /// </summary>
    [PrefabExtension("ClanPartiesRightPanel", "descendant::Widget[@Id='PartiesWageCapParent']")]
    internal sealed class ClanPartyAllowancePanelPatch : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionFileName]
        public string Name => "CompanionSuiteAllowancePanel";
    }
}
