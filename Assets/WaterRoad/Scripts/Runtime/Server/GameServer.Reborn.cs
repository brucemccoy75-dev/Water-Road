using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.Server
{
    /// <summary>
    /// The Reborn bank: the south side of the river past the Ford, held by the Reborn (purple robes,
    /// red eyes, iron that was never forged). Their estate stands on the river past the Ford: a maze, a yard with
    /// the Quiet Stone in it, and the house with the dungeon under it. Built by WorldBuilder.Reborn.cs; the enemies and loot are in ContentTables.Reborn.cs.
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
             "Nobody on the north bank has seen the Reborn haul ore, light a forge, or carry a single plate across the river. The gate was simply there one morning, they say, finished."),
            ("curio_reborn_iron", "Seamless iron",
             "You run your hand along the fence. No joint, no rivet, no hammer mark. The weld beads are bright and perfect and they do not join anything: the plate is one piece on both sides of them. It is warm, like something asleep.",
             "Settlers say the Reborn found a mine and a smith's secret. A mine leaves spoil and a smith leaves slag. There is neither anywhere on this bank."),
            ("curio_quiet_stone", "The Quiet Stone",
             "A monolith in the Reborn's yard, by the mouth of the maze, ringed with iron plates. Its glyphs burn red where every other stone's burn cyan, and the air round it is very still.",
             "The Reborn wake here when they die, like anyone does at any stone. They come back with their eyes already lit. You can bind to it. They will be standing round you when you wake."),
            ("curio_reborn_stair", "The Reborn house",
             "Old stone, three storeys of it, and dark iron coming up out of the ground and closing over the walls like a hand. It has grown into the stone. The windows that are lit are lit red. High on the broken tower a clock says a quarter to something, and it said so when you first saw it from across the river.",
             "Robed workers go in by the front door and come out hours later with nothing in their hands. Nobody at the Landing remembers the house being built, and nobody remembers the bank without it."),
            ("curio_estate_maze", "The sundial",
             "A round of short grass in the middle of the hedges, and a sundial. You walk round it once. Your shadow moves. The dial's does not.",
             "The shadow is painted on. Whoever set it there wanted a sundial and had never watched one."),
            ("curio_estate_pond", "The black pond",
             "The water is black to the edge and perfectly still. The house is in it, upside down, and the sky, and the jetty. You lean out over it. You are not.",
             "Things live in it that scream like people. That is not the part that bothers you."),
            ("curio_estate_glass", "The glasshouse",
             "Half the panes are gone and it is still warm inside. Two long beds of purple flowers, all the same height. You take three steps along the path and every one of them has turned to look at you.",
             "The Reborn grow one flower here and nothing else. It follows faces, not the sun."),
            ("curio_estate_orchard", "The orchard",
             "Rows of dead trees. The same dead tree: the same fork, the same broken branch pointing the same way, four rows of six. On one of them, one red apple, perfect.",
             "You could not find a wormhole or a bruise on it. You did not eat it."),
            ("curio_estate_graves", "The graveyard",
             "Tombstones, leaning, with nothing written on them. Nobody on this river has ever stayed dead long enough to need one.",
             "Dozens of graves in a place where everyone wakes up again. Somebody thought there ought to be a graveyard, so there is one."),
            ("curio_estate_grave", "The open grave",
             "A grave, dug square and fresh, with the spade still in the heap. There is a name cut into the stone. It is yours. The edges of the letters are worn, as if it had been there for years.",
             "Your name, on a stone older than you are here."),
            ("curio_reborn_cages", "The cages",
             "Iron cages hang from posts beside the carriage house, each big enough for a person. One door swings open. In the nearest, bones lie in a neat heap, sorted by size.",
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
