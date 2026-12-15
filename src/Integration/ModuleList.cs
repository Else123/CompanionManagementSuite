using System;
using System.Collections.Generic;

namespace CompanionSuite.Integration
{
    /// <summary>Reads the loaded module ids from the engine, for the session log header.</summary>
    public static class ModuleList
    {
        /// <summary>Module ids in load order; empty when the engine cannot tell (yet).</summary>
        public static IList<string> LoadedIds()
        {
            try
            {
                string[] names = TaleWorlds.Engine.Utilities.GetModulesNames();
                return names ?? new string[0];
            }
            catch (Exception)
            {
                return new string[0];
            }
        }
    }
}
