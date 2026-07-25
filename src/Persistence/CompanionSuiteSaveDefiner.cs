using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;

namespace CompanionSuite.Persistence
{
    /// <summary>
    /// Registers the suite's saveable types. The base id is a module-unique offset chosen to avoid
    /// colliding with vanilla or other mods' save definitions.
    /// </summary>
    public sealed class CompanionSuiteSaveDefiner : SaveableTypeDefiner
    {
        // Module-unique save id base. Change only with a save migration.
        public CompanionSuiteSaveDefiner()
            : base(5_713_100)
        {
        }

        protected override void DefineClassTypes()
        {
            AddClassDefinition(typeof(CompanionProfileData), 1);
        }

        protected override void DefineContainerDefinitions()
        {
            ConstructContainerDefinition(typeof(Dictionary<Hero, CompanionProfileData>));
        }
    }
}
