using System;

// Stand-in for the game's TaleWorlds.SaveSystem attribute so the save-data mapping compiles in the tests.
namespace TaleWorlds.SaveSystem
{
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    internal sealed class SaveableFieldAttribute : Attribute
    {
        public SaveableFieldAttribute(int saveId)
        {
            SaveId = saveId;
        }

        public int SaveId { get; }
    }
}
