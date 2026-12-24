using System.Collections.Generic;

namespace WaterRoad.Server
{
    public enum StepKind
    {
        Go,       // reach a marker or monolith (target), within its radius
        Bind,     // touch (bind at) a monolith; target empty = any
        Collect,  // carry count of an item (taken on completion if take)
        Bring,    // carry count of an item to a place (target = marker, item = item): taken there
        Kill,     // defeat count of an enemy id
        Talk,     // talk to a person (target = talker id); say = what they tell you
        Threads,  // the three Forest threads are all done
        Sight,    // see hidden markings at a marker with Sight of the Makers or a Lamp of Clarity
        Event,    // done by the story code (a scene, a dialog, a capture); target = the marker or stone it points at, if any
    }

    public sealed class QuestStep
    {
        public StepKind kind;
        public string target;
        public string item;
        public int count = 1;
        public bool take = true;
        public string text;     // the step as the log shows it
        public string hint;     // a short in-world hint, never a waypoint
        public string ask;      // Talk: the option the player picks
        public string say;      // Talk: what the person says; Go/Bind/Bring/Sight: what you notice when it completes
        public string id;       // a name the story code knows the step by (Ruth's tutorial: gear, spark, hunt, reward)
        public string only;     // null = everyone; "tut" = only on Ruth's Inventor tutorial; "notut" = only off it
    }

    public sealed class QuestDef
    {
        public string id, title, source;   // source: Flash, NPC, Item, or Line (the main quest line)
        public string era;                 // null = any
        public QuestStep[] steps;
        public int xp;
        public string rewardItem;
        public string echo;                // Echo learned on completion
        public string lore;                // Discovery Log entry on completion
        public string next;                // quest started on completion
    }

    public sealed class FlashDef
    {
        public string id, era, title, text, quest;
        public int tier;                   // 0 = Forest, 1 = Plains: tiers play in order
    }

    public sealed class SlipDef
    {
        public string talker, line;
        public int minSuspicion;
    }

    /// <summary>
    /// The MVP's story content: 5 clue flashes per Era, the Memory Threads they open, the
    /// "Where Are We?" line, the curious objects, and the NPCs who slip. Written to the design doc:
    /// confusing and a little hectic, every step a real step toward the mystery, hints and no markers.
    /// </summary>
    public static class StoryTables
    {
        public const string Line = "where";

        public static readonly FlashDef[] Flashes =
        {
            // Modern
            new FlashDef { id = "m_quilt", era = "modern", tier = 0, quest = "spiral", title = "The Quilt",
                text = "You dreamed of your grandmother's spare room. Her quilt was on the bed, the one with the spiral pattern, and the spiral was pulsing, slow, like a heartbeat. You put your hand on it and it was warm, the way a laptop is warm.\n\nYou wake knowing you have seen that spiral since. Here." },
            new FlashDef { id = "m_cake", era = "modern", tier = 0, quest = "cake", title = "The Birthday Cake",
                text = "You dreamed of your seventh birthday. Everyone sang, but the cake was humming, one low note under the song, and nobody else seemed to hear it. The candles didn't flicker when you blew. They just went out, all at once, like a switch.\n\nYou wake resolved to taste that cake again." },
            new FlashDef { id = "m_elevator", era = "modern", tier = 0, quest = "elevator", title = "The Elevator",
                text = "You dreamed of the elevator at your old office. Three notes chimed at every floor, always the same three, and the doors opened on the same corridor every time, floor after floor, with the same man walking past with the same coffee.\n\nYou wake with the three notes in your head. Something here hums them." },
            new FlashDef { id = "m_voicemail", era = "modern", tier = 1, quest = "voicemail", title = "The Voicemail",
                text = "You dreamed you were listening to a voicemail from your mother. She said your name, took a breath, and said your name again. The same breath. The same crackle. Over and over, and the message never ended.\n\nYou wake and someone out on the grass is saying a name like that." },
            new FlashDef { id = "m_server", era = "modern", tier = 1, quest = "server_room", title = "The Server Room",
                text = "You dreamed of a room you had only seen once, behind a glass door at work: racks of machines with tiny lights. The lights were blinking in time with your heart. When you held your breath, they waited for you.\n\nYou wake and your heart is the only thing you can hear." },
            // Stone Age
            new FlashDef { id = "s_mat", era = "stone_age", tier = 0, quest = "spiral", title = "The Woven Mat",
                text = "You dreamed of your grandmother's mat, the one she wove from the river grass, with the spiral in the middle. The spiral was moving, slow, like a heart under skin. You put your hand on it and it was warm with no fire near.\n\nYou wake knowing you have seen that spiral since. Here." },
            new FlashDef { id = "s_fire", era = "stone_age", tier = 0, quest = "fire", title = "The First Hunt",
                text = "You dreamed of your first hunt, the night after, by the fire. The fire was tall and bright and it never flickered. Not once, all night. The smoke went straight up like a cord pulled tight.\n\nYou wake wanting to build that fire again, and watch it." },
            new FlashDef { id = "s_song", era = "stone_age", tier = 0, quest = "river_song", title = "The River Song",
                text = "You dreamed of your mother singing at the water. Three notes, the song for bringing the fish. She sang it and the river sang it back, the same three notes, from under the water.\n\nYou wake and the stones here are humming three notes." },
            new FlashDef { id = "s_cave", era = "stone_age", tier = 1, quest = "painted_cave", title = "The Painted Cave",
                text = "You dreamed of the painted cave. All the hands on the wall were the same size, every one, and the lines between the fingers were glowing, thin and blue, like the wall had cracks with daylight behind them.\n\nYou wake and want to find that blue again." },
            new FlashDef { id = "s_winter", era = "stone_age", tier = 1, quest = "long_winter", title = "The Long Winter",
                text = "You dreamed of the long winter, the hungry one. The snow was falling up. Slowly, from the ground into the grey, and nobody else looked at it.\n\nYou wake and the grass out on the plain moves against the wind." },
        };

        public static readonly QuestDef[] Quests =
        {
            // ---- "Where Are We?": the line ----
            new QuestDef { id = Line, title = "Where Are We?", source = "Line", xp = 60,
                lore = "You woke by a stone on a riverbank with strangers from every age of the world. A woman called Ruth told you what little anyone knows, and the stone gave you a kit and a note with your name on it. The stones hum, and when you die you come back to them.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "greeter_1", text = "Find someone who isn't panicking.", hint = "A woman sits by a small fire next to the tall stone, watching people come up out of the water as if she has seen it a thousand times.",
                        ask = "What do I do now?", say = GameServer.RuthWayOn },
                    new QuestStep { kind = StepKind.Bind, text = "Put your hand on the stone for your welcome kit.", hint = "Ruth said: the first time you touch the stone, it gives you a kit. Everyone gets one.",
                        say = "The stone is warm under your hand, and for a second you're sure it noticed you." },
                    // Ruth's Inventor tutorial (Bruce 12-20): gear up, the battery and Spark on a tame boar, then a hunt.
                    new QuestStep { kind = StepKind.Event, id = "gear", only = "tut", text = "Put your kit on: open your bag (I) and right click what fits.",
                        hint = "Ruth won't let you wander off until you're dressed and armed. Right click the clothes and the stick in your bag." },
                    new QuestStep { kind = StepKind.Event, id = "spark", only = "tut", text = "Try Ruth's battery on the wild boar past the stones.",
                        hint = "Target the boar (Tab, or click it), then use Spark: key 1 on your hotbar." },
                    new QuestStep { kind = StepKind.Event, id = "hunt", target = "hunt", only = "tut", text = "Get some practice: bring down 3 deer and 3 boar.",
                        hint = "Boars and deer keep to the meadow behind Ruth's hut, each to their own patch. The wolves that come out of the trees after them will leave you be if you leave them be." },
                    new QuestStep { kind = StepKind.Talk, target = "greeter_1", id = "reward", only = "tut", text = "Go back to Ruth for your gift.",
                        hint = "Ruth by her fire at the Waking Stone.", ask = "I think I'm getting the hang of this. I got the animals you asked for.",
                        say = "Ruth looks you over, the hides, the scorch marks, and nods slowly. \"You're a natural. Better than a natural.\" Then her voice drops. \"Listen. Across the river there's a group, the Reborn. They've been causing trouble, more every season. Don't go near them. Not yet. Get stronger first, before you do anything else.\" She reaches under her log and brings out a short club wound tight with copper wire round a battery like yours. \"Here. This will serve you better than a stick. And take this too.\" She presses something warm into your hand, and for a moment you remember a lot of things you never did." },
                    new QuestStep { kind = StepKind.Collect, item = "boar_hide", count = 3, take = false, only = "notut", text = "Get a feel for your body: kill a few boars and keep the hides.",
                        hint = "Put on what was in the kit first. Ruth said there are pigs and the like in the meadow past her hut.",
                        say = "Your arms know what they're doing now, mostly. The hides are heavy, and worth something at the village, Ruth said." },
                    new QuestStep { kind = StepKind.Go, target = "village_hearth", text = "Follow your compass down to the village.", hint = "The marker on your compass points the way: east along the river to the Landing, where most people live.",
                        say = "Tiles, thatch, hides and tin, round one fire. Everybody here has built the house they remember. Somebody here decided to stay." },
                },
                next = "where_threads" },
            new QuestDef { id = "where_threads", title = "Where Are We? What People Know", source = "Line", xp = 150, next = "where_carvings",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Threads, text = "Find out what this place is. Ask around, look about, and notice what doesn't fit.",
                        hint = "Talk to the people who have been here longest: an old man who won't stop going on about the stones, a woman who says none of this is real. Look twice at anything that glints. And the dead dream." },
                } },
            new QuestDef { id = "where_carvings", title = "Where Are We? The Carvings", source = "Line", xp = 400,
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "plains_carvings", text = "Find carvings like the spiral out on the Plains.",
                        hint = "Oru said: past the Grass Stone, the old ones cut the spiral into the rock. Away from the river, toward the mountains." },
                    new QuestStep { kind = StepKind.Sight, target = "plains_carvings", text = "See what is really carved there.",
                        hint = "Rock that looks plain. You need Sight of the Makers, or a lamp that shows hidden things.",
                        say = "Under the spiral, lines of light: a diagram of the valley, the river, the five stones, and a sixth mark at the foot of the mountains where something is broken." },
                    new QuestStep { kind = StepKind.Go, target = "broken_site", text = "Find the broken place at the foot of the mountains.",
                        hint = "The carving showed a broken mark east of the Far Stone, under the north mountains. It is where Greg's bandits wake and walk home from." },
                    new QuestStep { kind = StepKind.Kill, target = "greg", text = "Find Greg in his tent and put him down.",
                        hint = "His bandits walk home from the stone to his town: a rock east of Watch Hill's summit that only a bridge reaches. Greg waits in the big tent at the back with his two Commanders. Take a group, and don't let the Commanders get behind you." },
                    new QuestStep { kind = StepKind.Go, target = "broken", text = "Put your hand on the broken stone.",
                        hint = "Greg thought it was his." },
                },
                lore = "Beneath the broken site, a calm voice: \"Sample restored. Error rate acceptable.\" Something made this place, and it is watching." },

            // The three threads, in any order.
            new QuestDef { id = "spiral", title = "The Spiral", source = "Flash", xp = 120, echo = "sight_of_makers",
                lore = "The spiral from your dream is cut into this world: in a burned tree, on the crown of the Ford Stone. Touching it, you saw past the surface of things for a moment. The seeing stayed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "burned_tree", text = "Find the spiral somewhere in the forest.",
                        hint = "Something this place burned into itself. Sela says there is a black tree standing past the second stone, away from the river, that no storm put there.",
                        say = "A lightning-split pine, black to the root. Burned into the heartwood: the spiral. Exactly the spiral." },
                    new QuestStep { kind = StepKind.Bind, target = "forest_2", text = "Touch the Ford Stone.", hint = "The tree faces the second stone, as if it's pointing.",
                        say = "Under your palm the stone's crown shows the same spiral, faint as frost, then gone. Your eyes ache, and things look slightly too sharp." },
                } },
            // The Landing: odd jobs (these were the trainers' "learn the other craft" tasks until 12-13).
            new QuestDef { id = "maud_hides", title = "Hides for the Wall", source = "NPC", xp = 120,
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "feral_boar", count = 4, text = "Bring down four feral boars.", hint = "They root in the meadow between the Waking Stone and the village." },
                    new QuestStep { kind = StepKind.Collect, item = "wood", count = 4, text = "Gather four wood.", hint = "Driftwood lies along the bank." },
                    new QuestStep { kind = StepKind.Collect, item = "stone", count = 2, text = "Gather two stone.", hint = "Loose stone sits by the water's edge." },
                    new QuestStep { kind = StepKind.Talk, target = "builder", text = "Take it all to Maud.", hint = "The builder, just inside the town's gate.", ask = "I've got your hides, wood and stone.",
                        say = "\"Hide for lashings, sinew for binding, wood and stone for the rest.\" She weighs it all in her hands. \"Nothing stands up here without that lot. Good. You can lift. You'll do.\"" },
                } },
            new QuestDef { id = "tomas_eels", title = "Current in the Eels", source = "NPC", xp = 120,
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "river_eel", count = 3, text = "Kill three river eels.", hint = "They lie in the shallows; watch the water." },
                    new QuestStep { kind = StepKind.Collect, item = "copper_ore", count = 2, text = "Find two copper ore.", hint = "Green-streaked rock, here and there along the bank." },
                    new QuestStep { kind = StepKind.Collect, item = "eel_organ", count = 2, text = "Keep two eel organs.", hint = "The eels carry them." },
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Bring them to Tomas.", hint = "His bench is under the blue sheet, on the town square.", ask = "Copper and eel organs, as asked.",
                        say = "\"Their bellies hold a charge. Don't ask me how I know.\" He wires the organ to the copper and a spark jumps. \"There. That's the first lesson, and the only one I give: it wants to go somewhere. Give it a path.\"" },
                } },
            new QuestDef { id = "hum", title = "The Hum in the Stones", source = "NPC", xp = 120,
                lore = "Oru says the stones hum because they were made, not born. Dana says the hum is a carrier tone and this is a simulation. They don't like each other. They agree on the hum.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Listen to Oru.", hint = "The old man by the hearth in the middle of town.", ask = "Tell me about the hum.",
                        say = "\"Put your ear to the Ford Stone, the second one, a short walk up the river. Not the first: it's too loud with all of you touching it. Listen. Then come and tell me it's nothing.\"" },
                    new QuestStep { kind = StepKind.Go, target = "forest_2", text = "Listen at the Ford Stone.", hint = "The second stone along the bank, east of the town, by the bridge.",
                        say = "With your ear to it: a hum, low, and under the hum a faint ticking, regular as a clock." },
                    new QuestStep { kind = StepKind.Talk, target = "dana", text = "Tell Dana what you heard.", hint = "The woman by the town's watch tower who says none of this is real.", ask = "I put my ear to the stone. It ticks.",
                        say = "\"Ticking.\" She goes pale, then nods too fast. \"A clock. A carrier. Things that are made, hum. I told you. I told all of you. We're in something.\"" },
                } },
            new QuestDef { id = "shard", title = "The Scorched Shard", source = "Item", xp = 120,
                lore = "The shard is not metal, not stone, not glass. It carries the spiral. Tomas says it was cut by a machine. Oru says it is a piece of a stone that fell.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Show the shard to Tomas.", hint = "The Tinkerer on the town square knows metal, if anyone does.", ask = "What is this shard?",
                        say = "Tomas turns it under the light for a long time. \"That's not cast. That's not forged. That's cut, to a tolerance I couldn't get with anything I've ever touched. Who makes things like that out here?\"" },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Show the shard to Oru.", hint = "The old man by the town's hearth.", ask = "Have you seen this mark?",
                        say = "Oru doesn't touch it. \"The spiral. The old ones cut it into the rock out on the grass, past the stone of the grass. They knew. Go and look, when you're strong enough.\"" },
                } },

            // ---- Memory Threads from flashes ----
            new QuestDef { id = "cake", title = "Taste That Cake", source = "Flash", era = "modern", xp = 100, echo = "recall",
                lore = "You made something like the cake from boar fat and reeds over the fire at the Waking Camp, where you woke. It tasted of nothing. Then, for a second, of your seventh birthday. Then it hummed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "boar_hide", count = 2, take = false, text = "Find fat for a cake (feral boars).", hint = "Boars, in the woods by the bank." },
                    new QuestStep { kind = StepKind.Collect, item = "reeds", count = 3, take = false, text = "Find something sweet (the reeds taste faintly of sugar).", hint = "At the water's edge." },
                    new QuestStep { kind = StepKind.Bring, target = "camp_fire", item = "reeds", count = 3, text = "Bake it at the Waking Camp's fire.", hint = "The one fire on the shore where you woke, by the first stone.",
                        say = "It comes out flat and strange, and when you bite it, it hums. You know the way home from here, the way you knew it as a child." },
                } },
            new QuestDef { id = "fire", title = "Build That Fire Again", source = "Flash", era = "stone_age", xp = 100, echo = "recall",
                lore = "You built the fire from the dream on the shore where you woke, and watched it all night. It flickered like any fire. Then, for a breath, it didn't.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "wood", count = 3, take = false, text = "Gather wood for the fire.", hint = "Driftwood on the banks." },
                    new QuestStep { kind = StepKind.Collect, item = "stone", count = 2, take = false, text = "Find flint to strike it.", hint = "Grey outcrops in the woods." },
                    new QuestStep { kind = StepKind.Bring, target = "camp_fire", item = "wood", count = 3, text = "Build it at the Waking Camp's fire.", hint = "The one fire on the shore where you woke, by the first stone.",
                        say = "It catches. You watch. Just once, the flames stand perfectly still, and you feel the stone you're bound to, far off, pulling at you like a hand." },
                } },
            new QuestDef { id = "elevator", title = "Three Notes", source = "Flash", era = "modern", xp = 110, echo = "mend",
                lore = "The Pine Stone hums the elevator's three notes. When you hummed them back, the scrapes on your hands closed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "forest_3", text = "Find what hums the three notes.", hint = "Further east. The stones hum; maybe one of them hums those.",
                        say = "The Pine Stone. Three notes, rising, the elevator's chime, under the hum." },
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Ask Tomas about the notes.", hint = "The Tinkerer by his bench, on the town square.", ask = "Have you heard the stones chime?",
                        say = "\"Three rising?\" He stops winding wire. \"I hear it in the eels when I open them. Same three. Hum it back. Go on.\" You do, and your cuts close." },
                } },
            new QuestDef { id = "river_song", title = "The River Song", source = "Flash", era = "stone_age", xp = 110, echo = "mend",
                lore = "The Pine Stone sings your mother's fish song back to you. Oru taught you to sing it to yourself, and wounds close.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "forest_3", text = "Find the stone that sings the three notes.", hint = "Further east along the bank.",
                        say = "The Pine Stone. Under the hum, your mother's three notes." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the town's hearth.", ask = "The stone sings my mother's song.",
                        say = "\"Then sing it back. Here, to yourself.\" You do. The cut on your arm closes like a mouth." },
                } },
            new QuestDef { id = "voicemail", title = "The Same Breath", source = "Flash", era = "modern", xp = 300,
                lore = "Greg's bandits say the same words in the same breath, again and again, like your mother's voicemail: \"Nothing sticks. Take what's given. Greg chose us.\" A creed, or a loop. They are people, and you could not tell which.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "raider", count = 3, text = "Find who out on the grass repeats themselves.", hint = "Greg's bandit camps on the Plains, or his town past Watch Hill." },
                    new QuestStep { kind = StepKind.Talk, target = "dana", text = "Tell Dana.", hint = "Back in town, by the watch tower.", ask = "Greg's bandits all say the same words.",
                        say = "\"A creed. Or a loop.\" She laughs too loud. \"How would you tell? How would they? Like us, you mean. Like us.\"" },
                } },
            new QuestDef { id = "server_room", title = "Lights That Wait", source = "Flash", era = "modern", xp = 300,
                lore = "The salvage from the mountains' foot has lights in it that blink with your heartbeat, and stop when you hold your breath.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "salvage", count = 2, take = false, text = "Find machines like the server room.", hint = "Architect wreckage at the far edge of the Plains." },
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Show Tomas.", hint = "The Tinkerer, on the town square.", ask = "These lights wait for me.",
                        say = "He holds his own breath, watching. The lights wait for him too. He puts it down very gently." },
                } },
            new QuestDef { id = "painted_cave", title = "The Blue Between", source = "Flash", era = "stone_age", xp = 300,
                lore = "Out on the Plains the stalkers' hides glow blue in the cuts, like the lines between the painted hands.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "plains_stalker", count = 3, text = "Find the blue light from the cave.", hint = "Things that hunt in the tall grass." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the town's hearth.", ask = "The stalkers glow blue inside.",
                        say = "\"Then they are made too. Everything out there is made.\"" },
                } },
            new QuestDef { id = "long_winter", title = "Snow Falling Up", source = "Flash", era = "stone_age", xp = 300,
                lore = "The Husks walk against the wind the way the snow fell upward. People who woke wrong, and are people still. Oru wept when you told him.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "husk", count = 2, text = "Find what moves against the wind on the Plains.", hint = "Out past the Grass Stone." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the town's hearth.", ask = "There are people out there who woke wrong.",
                        say = "Oru is quiet a long time. \"Then the stones can fail. They woke like you and me, and something was left out. Do not call them beasts where I can hear it.\"" },
                } },

            // ---- Curious objects ----
            new QuestDef { id = "bone", title = "The Carved Bone", source = "Item", xp = 140,
                lore = "The bone carries a map scratched by someone who lived at the Empty Camp before you woke: the river, the stones, and a note in a hand you nearly recognise: 'It resets.' They buried their dead there once. The graves are open.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Ask Oru about the carved bone.", hint = "The old man by the town's hearth reads marks.", ask = "Can you read this bone?",
                        say = "\"Not my marks. Someone who came before us. There is a camp in the deep wood, inside the loop the old trail makes between the Ford and the Pine Stone, where nobody lives now. We do not go there. Take it back to them.\"" },
                    new QuestStep { kind = StepKind.Bring, target = "curio_empty_camp", item = "carved_bone", count = 1, text = "Take the bone to the empty camp.", hint = "Deep wood inside the Bone Tree loop, between the Ford and the Pine Stone. From the Bone Tree, leave the trail and walk south and a little west.",
                        say = "Among the open graves the scratches line up with the ground itself: a map, and two words: 'It resets.'" },
                } },

            // ---- Beat 3 (Bruce 12-18): the Reborn at the Waking Stone, Wendz, and Ezra (GameServer.Wendz.cs) ----
            new QuestDef { id = WendzQuest, title = "Stop Ezra", source = "Wendz", xp = 500,
                lore = "The Reborn raided the Waking Stone, and their tall one read every new arrival's note as they came out of the water. Ezra was hunting for one note. She knew the words of mine before I said them, she knew my name and how I died, and she knew where Greg gets what he has.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Event, target = "forest_1", text = "Find out who is screaming at the Waking Stone.",
                        hint = "It carries all the way from the first stone, where you came up out of the water. West along the river." },
                    new QuestStep { kind = StepKind.Event, text = "Talk to Wendz, the woman who pulled you into the brush.",
                        hint = "Target her (click her) and press E." },
                    new QuestStep { kind = StepKind.Go, target = "curio_reborn_gate", text = "Follow Wendz over the Ford bridge to the Reborn gate.",
                        hint = "She knows the way: east to the Ford, over the bridge, then along the river to the iron gate.",
                        say = "The great iron gate stands open a body's width. Nobody guards it. They don't think they need to." },
                    new QuestStep { kind = StepKind.Go, target = "dungeon_hill_landing", text = "Find the way through the hedge maze to the Reborn house.",
                        hint = "Steer by the clock tower. The maze lets you out on the far side of the yard; the front door is in the court between the wings." },
                    new QuestStep { kind = StepKind.Go, target = "dungeon_landing_3", text = "Find the way through the Reborn house, up to the clock and down behind the hearth, to what is under it.",
                        hint = "Everyone says Ezra is at the bottom, and there is no stair down. The clock can be seen from everywhere. Whoever keeps it might keep other things." },
                    new QuestStep { kind = StepKind.Event, target = "dungeon_cat", text = "Find Ezra and stop her.",
                        hint = "Wendz says Ezra can look like anyone. Or anything." },
                    new QuestStep { kind = StepKind.Event, target = "dungeon_cat", text = "Make Ezra tell you why her people were at the Waking Stone.",
                        hint = "She is sitting on the wet stone. Talk to her (E)." },
                }, next = AfterEzra },
            new QuestDef { id = AfterEzra, title = "After Ezra", source = "Wendz", xp = 300,
                lore = "With Ezra caught, nobody waits at the Waking Stone to read the notes. People wake, and Ruth gives them a shirt, and that is all that happens to them. But something still writes the notes and sends them down the river, and the first person to cheer when Ezra fell was Greg.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "greeter_1", text = "Tell Ruth that Ezra has been stopped.", hint = "She has sat by that stone through every raid. She should hear it first.",
                        ask = "We found Ezra. It's over.",
                        say = "Ruth puts the stick down. For a while there is only the fire. \"They came up this morning, a dozen of them,\" she says, \"and I kept waiting for it to start. And nobody came. They stood about and cried, and I gave them their shirts. An ordinary morning.\" She wipes her face with the back of her hand. \"Thank you, love.\"\n\nThen she looks up the river, and the office voice comes back. \"It won't stay empty over there, though. It never does. That Greg has been afraid of her for as long as I've been here, and he won't be afraid now. If you're set on going up the river, you'll be going through him. See what he's up to before he comes to see us.\"" },
                    new QuestStep { kind = StepKind.Go, target = "curio_gregs_bridge", text = "Go up the river and see what Greg is doing, now that Ezra is gone.", hint = "His town is on the rock past Watch Hill, out on the Plains, and only a bridge reaches it. It's a hard road. Go when you're strong enough, and bring people.",
                        say = "There are more fires on the rock than anyone told you, and they are singing. Someone on the far side sees you and shouts across the drop: \"Is it true? Is the witch caught?\" He doesn't wait for an answer. \"Then it's all his! All of it, right down to the water!\" The singing gets louder." },
                } },

            // What the note asks for (Bruce 12-24): it stays open in the log until the river has an answer.
            new QuestDef { id = Captain, title = "The Source and the Captain", source = "The note", xp = 150,
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Event, text = "Ask somebody whether they know of a captain.", hint = "\"He should be waiting for you.\" Then somebody ought to have seen him." },
                    new QuestStep { kind = StepKind.Event, text = "Find someone who knows who the captain is.", hint = "People here go quiet at the word. Somebody must know what the notes say, or who writes them." },
                    new QuestStep { kind = StepKind.Event, text = "Find the source of the river, and the captain.", hint = "Everything on this shore came down the water. Go up it, as far as it goes. Greg is in the way." },
                } },
        };

        public const string WendzQuest = "stop_ezra", AfterEzra = "after_ezra", Captain = "captain";

        public static readonly SlipDef[] Slips =
        {
            new SlipDef { talker = "builder", minSuspicion = 0, line = "\"...and that's all you need to know about walls.\" She stops. \"I don't know why I said that. I wasn't going to say that.\"" },
            new SlipDef { talker = "builder", minSuspicion = 2, line = "She lays a stone, picks it up, lays it again in exactly the same place. Then again. She sees you watching and her hands shake. \"Sorry. Sorry. It has to go there.\"" },
            new SlipDef { talker = "tinkerer", minSuspicion = 0, line = "\"Current is a start.\" He frowns. \"I've said that to everyone, haven't I. Word for word. I keep hearing myself say it.\"" },
            new SlipDef { talker = "tinkerer", minSuspicion = 2, line = "He grips his own wrist hard enough to whiten the knuckles. \"These aren't my hands. I mean they are. Ignore me. Current is a start.\"" },
            new SlipDef { talker = "elder", minSuspicion = 1, line = "\"I was a teacher.\" He looks puzzled. \"No. I was a hunter. I was... I was a teacher, there were desks.\"" },
            new SlipDef { talker = "elder", minSuspicion = 3, line = "\"Welcome to the river,\" he says, though you've spoken a dozen times. Then, quietly, terrified: \"Help me remember your name. They keep taking the names.\"" },
            new SlipDef { talker = "dana", minSuspicion = 1, line = "\"It's a simulation, it's a sim-\" Her mouth keeps moving after her voice stops, then she blinks. \"What was I saying? Something true, I think.\"" },
            new SlipDef { talker = "dana", minSuspicion = 3, line = "\"I'm supposed to tell you this is a simulation so you'll go and look. Supposed to. Who decides supposed to?\" She looks straight up." },
            // New slips go at the end: saved characters keep them by index.
            // Not rolled: logged when you have heard the welcome from Ruth and from Maud.
            new SlipDef { talker = "welcome", minSuspicion = 0, line = "The same words. \"Touch the stone so it knows you. If you die, you wake here. It hurts the first few times.\" Word for word, from a different mouth, in a different place." },
            new SlipDef { talker = "greeter_1", minSuspicion = 3, line = "Ruth stops folding. \"How long have I been standing here? Do you know? Nobody ever tells me.\" Then she smiles, and holds out a shirt." },
            new SlipDef { talker = "watch", minSuspicion = 3, line = "Ilse turns round, for the first time. \"How long have I been standing here? Do you know? Nobody ever tells me.\" She looks as surprised as you are." },
            new SlipDef { talker = "trader", minSuspicion = 3, line = "\"How long have I been standing here?\" Nkem has stopped counting. \"Do you know? Nobody ever tells me.\"" },
        };

        static Dictionary<string, QuestDef> byId;
        public static QuestDef Quest(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, QuestDef>();
                foreach (QuestDef q in Quests) byId[q.id] = q;
            }
            return id != null && byId.TryGetValue(id, out QuestDef d) ? d : null;
        }

        public static FlashDef Flash(string id)
        {
            foreach (FlashDef f in Flashes) if (f.id == id) return f;
            return null;
        }

        /// <summary>The three threads "Where Are We?" needs.</summary>
        public static readonly string[] Threads = { "spiral", "hum", "shard" };
    }
}
