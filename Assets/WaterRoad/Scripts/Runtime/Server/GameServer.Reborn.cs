using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.Server
{
    /// <summary>
    /// The Reborn bank: the south side of the river past the Ford, held by the Reborn (purple robes,
    /// red eyes, iron that was never forged). Their town stands under the southern mountains round the
    /// Quiet Stone, with the stairs into the hill at its back (the first dungeon, shut for now).
    /// Levels 3 to 7. Built by WorldBuilder.Reborn.cs; the enemies and loot are in ContentTables.Reborn.cs.
    ///
    /// What players learn here is only what an outsider could see. Ezra, who leads them, is never
    /// explained by anything in this file.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string RebornStoneId = "quiet";
        public const string StairKeeper = "the Stair Keeper";

        static readonly (string id, string title, string first, string log)[] CuriosReborn =
        {
            ("curio_reborn_gate", "The Reborn gate",
             "Two leaves of black iron, each taller than three men, hung on pylons with no hinge you can find. One stands open a body's width. Above the gap an eye picked out in ember light watches the road from the Ford.",
             "Nobody at the Ford has seen the Reborn haul ore, light a forge, or carry a single plate across the river. The gate was simply there one morning, they say, finished."),
            ("curio_reborn_iron", "Seamless iron",
             "You run your hand along the fence. No joint, no rivet, no hammer mark. The weld beads are bright and perfect and they do not join anything: the plate is one piece on both sides of them. It is warm, like something asleep.",
             "Settlers say the Reborn found a mine and a smith's secret. A mine leaves spoil and a smith leaves slag. There is neither anywhere on this bank."),
            ("curio_quiet_stone", "The Quiet Stone",
             "A monolith in the middle of the Reborn square, ringed with iron plates. Its glyphs burn red where every other stone's burn cyan, and the air round it is very still.",
             "The Reborn wake here when they die, like anyone does at any stone. They come back with their eyes already lit. You can bind to it. They will be standing round you when you wake."),
            ("curio_reborn_stair", "The stairs in the hill",
             "At the back of the town, where the ground rises, plain stone steps go down into the foot of the hill under a low iron lintel. Cold air comes up them, and a sound like a great many people working, very far down.",
             "Robed workers go down these stairs and come up hours later with nothing in their hands. Whatever the Reborn are building, it is under the hill. The iron door at the bottom is not locked. The Reborn do not seem to think it needs to be."),
            ("curio_reborn_cages", "The cages",
             "Iron cages hang from posts behind the hall, each big enough for a person. One door swings open. In the nearest, bones lie in a neat heap, sorted by size.",
             "Between dying and waking at a stone there is a little while when a body is only a body. The Reborn, people say, have learned what to do with it. The skeletons walking this bank came from somewhere."),
        };

        /// <summary>The Stair Keeper always gives something worth the trip.</summary>
        partial void ExtraLootMore(Npc npc, List<(string, int)> drops)
        {
            if (npc.NameOverride.Value != StairKeeper) return;
            drops.Add((Random.value < 0.5f ? "grave_hook" : "ember_eye", 1));
            drops.Add(("stamped_tin", 1));
        }
    }
}
