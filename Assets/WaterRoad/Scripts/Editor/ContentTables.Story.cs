using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>Milestone 7: the curious objects that start quests.</summary>
    public static partial class ContentTables
    {
        static partial void ItemsMore()
        {
            var shard = I("scorched_shard", "Scorched shard", ItemKind.Curious, EquipSlot.None, 0x2B2D33,
                "A thumb-sized shard, black and glassy, warm. Cut into one face, so finely it looks printed: a spiral.");
            shard.startsQuest = "shard";
            var bone = I("carved_bone", "Carved bone", ItemKind.Curious, EquipSlot.None, 0xDDD2B0,
                "A wolf's thigh bone scratched all over with marks: lines, five dots, a wavy line through them. Someone did this with care.");
            bone.startsQuest = "bone";
            ItemsPlains();
        }

        static partial void ItemsPlains();
    }
}
