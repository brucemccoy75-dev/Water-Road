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

            // The welcome kit (GameServer.Opening.cs): what the stone gives on your first touch.
            I("stone_compass", "Compass", ItemKind.Quest, EquipSlot.None, 0x8C8A82,
                "A compass, of sorts: a smooth stone disc with a needle under something that isn't quite glass. It doesn't point north. It points where people are. With it you know where you are (your map and heading).");
            I("discovery_book", "Discovery book", ItemKind.Quest, EquipSlot.None, 0x6B4A32,
                "A plain book for discovery and research. Its pages fill with what you find, in a tongue you read easily. (L opens your Discovery Log.)");
            I("sealed_note", "Sealed note", ItemKind.Curious, EquipSlot.None, 0xDDD2B0,
                "A note folded small and sealed. Your name is on the outside, in a hand you don't know.");
            // Beat 2 (Bruce 12-18): one comfort snack in the kit, for your era. No stats; eating it is the point.
            I("honey_nut_cake", "Honeyed nut cake", ItemKind.Quest, EquipSlot.None, 0xC08A3E,
                "A honeyed nut cake wrapped in a broad green leaf, still warm. It looks and smells exactly like the one Mom used to make. Use it to eat it.");
            I("warm_cookie", "Chocolate chip cookie", ItemKind.Quest, EquipSlot.None, 0xB07A48,
                "A chocolate chip cookie in a paper napkin, still warm, the chips still soft. It looks and smells exactly like the one Mom used to make. Use it to eat it.");
            ItemsPlains();
            ItemsReborn();
            ItemsDungeon();
            ItemsBandits();
        }

        static partial void ItemsPlains();
        static partial void ItemsReborn();
        static partial void ItemsBandits();
    }
}
