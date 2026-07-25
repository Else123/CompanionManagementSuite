using CompanionSuite.Equip;
using CompanionSuite.Suitability;
using TaleWorlds.Core;
// Vanilla also defines an ItemCategory (trade goods); alias ours to keep both usable here.
using ItemCategory = CompanionSuite.Equip.ItemCategory;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Translates vanilla <see cref="ItemObject"/>s into the game-free <see cref="ItemView"/> the
    /// selectors reason over, and maps the mod's slots back onto vanilla <see cref="EquipmentIndex"/>.
    /// </summary>
    public static class ItemViewMapper
    {
        public static ItemCategory CategoryOf(ItemObject item)
        {
            if (item == null)
            {
                return ItemCategory.Other;
            }

            switch (item.ItemType)
            {
                case ItemObject.ItemTypeEnum.HeadArmor: return ItemCategory.HeadArmor;
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.ChestArmor: return ItemCategory.BodyArmor;
                case ItemObject.ItemTypeEnum.LegArmor: return ItemCategory.LegArmor;
                case ItemObject.ItemTypeEnum.HandArmor: return ItemCategory.HandArmor;
                case ItemObject.ItemTypeEnum.Cape: return ItemCategory.Cape;
                case ItemObject.ItemTypeEnum.Horse: return ItemCategory.Mount;
                case ItemObject.ItemTypeEnum.HorseHarness: return ItemCategory.MountHarness;
                case ItemObject.ItemTypeEnum.OneHandedWeapon: return ItemCategory.OneHandedWeapon;
                case ItemObject.ItemTypeEnum.TwoHandedWeapon: return ItemCategory.TwoHandedWeapon;
                case ItemObject.ItemTypeEnum.Polearm: return ItemCategory.Polearm;
                case ItemObject.ItemTypeEnum.Bow: return ItemCategory.Bow;
                case ItemObject.ItemTypeEnum.Crossbow: return ItemCategory.Crossbow;
                case ItemObject.ItemTypeEnum.Thrown: return ItemCategory.Thrown;
                case ItemObject.ItemTypeEnum.Shield: return ItemCategory.Shield;
                case ItemObject.ItemTypeEnum.Arrows: return ItemCategory.Arrows;
                case ItemObject.ItemTypeEnum.Bolts: return ItemCategory.Bolts;
                default: return ItemCategory.Other;
            }
        }

        /// <summary>
        /// Build the game-free view of an item. Pack animals and trade goods map to
        /// <see cref="ItemCategory.Other"/> and are filtered out by the caller.
        /// </summary>
        public static ItemView ToView(ItemObject item)
        {
            return new ItemView(
                item.StringId,
                CategoryOf(item),
                item.Effectiveness,
                (int)item.Tier,
                SkillIdOf(item),
                item.Difficulty);
        }

        /// <summary>Vanilla slot index for an armor/mount slot.</summary>
        public static EquipmentIndex ToEquipmentIndex(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Head: return EquipmentIndex.Head;
                case EquipSlot.Body: return EquipmentIndex.Body;
                case EquipSlot.Leg: return EquipmentIndex.Leg;
                case EquipSlot.Gloves: return EquipmentIndex.Gloves;
                case EquipSlot.Cape: return EquipmentIndex.Cape;
                case EquipSlot.Mount: return EquipmentIndex.Horse;
                case EquipSlot.MountHarness: return EquipmentIndex.HorseHarness;
                default: return EquipmentIndex.None;
            }
        }

        /// <summary>
        /// Maps the item's relevant skill onto the mod's skill ids so the selectors can apply the
        /// skill gate without touching game types. Returns null when the item has no requirement.
        /// </summary>
        private static string SkillIdOf(ItemObject item)
        {
            SkillObject skill = item.RelevantSkill;
            if (skill == null)
            {
                return null;
            }

            if (skill == DefaultSkills.OneHanded) return Skills.OneHanded;
            if (skill == DefaultSkills.TwoHanded) return Skills.TwoHanded;
            if (skill == DefaultSkills.Polearm) return Skills.Polearm;
            if (skill == DefaultSkills.Bow) return Skills.Bow;
            if (skill == DefaultSkills.Crossbow) return Skills.Crossbow;
            if (skill == DefaultSkills.Throwing) return Skills.Throwing;
            if (skill == DefaultSkills.Riding) return Skills.Riding;
            if (skill == DefaultSkills.Athletics) return Skills.Athletics;
            return null;
        }
    }
}
