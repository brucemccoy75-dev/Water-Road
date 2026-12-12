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
                lore = "You woke on a riverbank with strangers from every age of the world. Nobody knew anything. The stones hum, and when you die you come back to them.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "waking_shallows", text = "Find water.", hint = "Your throat is raw. The river is right there, past the reeds.",
                        say = "The water is cold and tastes of stone. It's real. Everything is real." },
                    new QuestStep { kind = StepKind.Go, target = "village_hearth", text = "Follow the crowd.", hint = "People are heading east along the bank, toward smoke.",
                        say = "A village, of sorts. A fire. Two people at work who act as though they've been here forever." },
                    new QuestStep { kind = StepKind.Bind, text = "Touch the stone.", hint = "Everyone keeps looking at the tall stone by the water. Someone said to touch it.",
                        say = "The stone is warm under your hand, and for a second you're sure it noticed you." },
                },
                next = "where_threads" },
            new QuestDef { id = "where_threads", title = "Where Are We? Three Threads", source = "Line", xp = 150, next = "where_carvings",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Threads, text = "Find out what this place is. Three threads to pull: the spiral, the hum in the stones, the scorched shard.",
                        hint = "An old man by the hearth won't stop talking about the stones. A woman by the wall says none of this is real. Wolves den west of the Pine Stone, away from the river, and something glints in the ashes there. And the dead dream." },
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
                        hint = "The carving showed a broken mark east of the Far Stone, where the Husks come from." },
                    new QuestStep { kind = StepKind.Kill, target = "warden", text = "Stop the thing that guards it.",
                        hint = "It is too big for one person. Gather a group." },
                },
                lore = "Beneath the broken site, a calm voice: \"Sample restored. Error rate acceptable.\" Something made this place, and it is watching." },

            // The three threads, in any order.
            new QuestDef { id = "spiral", title = "The Spiral", source = "Flash", xp = 120, echo = "sight_of_makers",
                lore = "The spiral from your dream is cut into this world: in a burned tree, on the crown of the Ford Stone. Touching it, you saw past the surface of things for a moment. The seeing stayed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "burned_tree", text = "Find the spiral somewhere in the forest.",
                        hint = "The burned tree I saw... somewhere past the second monolith, away from the river.",
                        say = "A lightning-split pine, black to the root. Burned into the heartwood: the spiral. Exactly the spiral." },
                    new QuestStep { kind = StepKind.Bind, target = "forest_2", text = "Touch the Ford Stone.", hint = "The tree faces the second stone, as if it's pointing.",
                        say = "Under your palm the stone's crown shows the same spiral, faint as frost, then gone. Your eyes ache, and things look slightly too sharp." },
                } },
            new QuestDef { id = "hum", title = "The Hum in the Stones", source = "NPC", xp = 120,
                lore = "Oru says the stones hum because they were made, not born. Dana says the hum is a carrier tone and this is a simulation. They don't like each other. They agree on the hum.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Listen to Oru.", hint = "The old man by the hearth.", ask = "Tell me about the hum.",
                        say = "\"Put your ear to the Pine Stone, the third one, east. Not the near ones: they're too loud with all of you touching them. Listen. Then come and tell me it's nothing.\"" },
                    new QuestStep { kind = StepKind.Go, target = "forest_3", text = "Listen at the Pine Stone.", hint = "The third stone east along the bank.",
                        say = "With your ear to it: a hum, low, and under the hum a faint ticking, regular as a clock." },
                    new QuestStep { kind = StepKind.Talk, target = "dana", text = "Tell Dana what you heard.", hint = "The woman by the Builder's wall who says none of this is real.", ask = "The stones tick.",
                        say = "\"Ticking.\" She goes pale, then nods too fast. \"A clock. A carrier. Things that are made, hum. I told you. I told all of you. We're in something.\"" },
                } },
            new QuestDef { id = "shard", title = "The Scorched Shard", source = "Item", xp = 120,
                lore = "The shard is not metal, not stone, not glass. It carries the spiral. Tomas says it was cut by a machine. Oru says it is a piece of a stone that fell.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Show the shard to Tomas.", hint = "The Tinkerer knows metal, if anyone does.", ask = "What is this shard?",
                        say = "Tomas turns it under the light for a long time. \"That's not cast. That's not forged. That's cut, to a tolerance I couldn't get with anything I've ever touched. Who makes things like that out here?\"" },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Show the shard to Oru.", hint = "The old man by the hearth.", ask = "Have you seen this mark?",
                        say = "Oru doesn't touch it. \"The spiral. The old ones cut it into the rock out on the grass, past the stone of the grass. They knew. Go and look, when you're strong enough.\"" },
                } },

            // ---- Memory Threads from flashes ----
            new QuestDef { id = "cake", title = "Taste That Cake", source = "Flash", era = "modern", xp = 100, echo = "recall",
                lore = "You made something like the cake from boar fat and reeds over the hearth. It tasted of nothing. Then, for a second, of your seventh birthday. Then it hummed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "boar_hide", count = 2, take = false, text = "Find fat for a cake (feral boars).", hint = "Boars, in the woods by the bank." },
                    new QuestStep { kind = StepKind.Collect, item = "reeds", count = 3, take = false, text = "Find something sweet (the reeds taste faintly of sugar).", hint = "At the water's edge." },
                    new QuestStep { kind = StepKind.Bring, target = "village_hearth", item = "reeds", count = 3, text = "Bake it at the village hearth.", hint = "The village fire.",
                        say = "It comes out flat and strange, and when you bite it, it hums. You know the way home from here, the way you knew it as a child." },
                } },
            new QuestDef { id = "fire", title = "Build That Fire Again", source = "Flash", era = "stone_age", xp = 100, echo = "recall",
                lore = "You built the fire from the dream at the village hearth and watched it all night. It flickered like any fire. Then, for a breath, it didn't.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "wood", count = 3, take = false, text = "Gather wood for the fire.", hint = "Driftwood on the banks." },
                    new QuestStep { kind = StepKind.Collect, item = "stone", count = 2, take = false, text = "Find flint to strike it.", hint = "Grey outcrops in the woods." },
                    new QuestStep { kind = StepKind.Bring, target = "village_hearth", item = "wood", count = 3, text = "Build it at the village hearth.", hint = "The village fire.",
                        say = "It catches. You watch. Just once, the flames stand perfectly still, and you feel the stone you're bound to, far off, pulling at you like a hand." },
                } },
            new QuestDef { id = "elevator", title = "Three Notes", source = "Flash", era = "modern", xp = 110, echo = "mend",
                lore = "The Pine Stone hums the elevator's three notes. When you hummed them back, the scrapes on your hands closed.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "forest_3", text = "Find what hums the three notes.", hint = "Further east. The stones hum; maybe one of them hums those.",
                        say = "The Pine Stone. Three notes, rising, the elevator's chime, under the hum." },
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Ask Tomas about the notes.", hint = "The Tinkerer by his bench.", ask = "Have you heard the stones chime?",
                        say = "\"Three rising?\" He stops winding wire. \"I hear it in the eels when I open them. Same three. Hum it back. Go on.\" You do, and your cuts close." },
                } },
            new QuestDef { id = "river_song", title = "The River Song", source = "Flash", era = "stone_age", xp = 110, echo = "mend",
                lore = "The Pine Stone sings your mother's fish song back to you. Oru taught you to sing it to yourself, and wounds close.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Go, target = "forest_3", text = "Find the stone that sings the three notes.", hint = "Further east along the bank.",
                        say = "The Pine Stone. Under the hum, your mother's three notes." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the hearth.", ask = "The stone sings my mother's song.",
                        say = "\"Then sing it back. Here, to yourself.\" You do. The cut on your arm closes like a mouth." },
                } },
            new QuestDef { id = "voicemail", title = "The Same Breath", source = "Flash", era = "modern", xp = 300,
                lore = "The raiders on the Plains say the same words in the same breath, again and again, like your mother's voicemail. People under the roles.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "raider", count = 3, text = "Find who out on the grass repeats themselves.", hint = "The raiders' camps, on the Plains." },
                    new QuestStep { kind = StepKind.Talk, target = "dana", text = "Tell Dana.", hint = "Back at the village.", ask = "The raiders loop.",
                        say = "\"Loops. They're running loops.\" She laughs too loud. \"Like us, you mean. Like us.\"" },
                } },
            new QuestDef { id = "server_room", title = "Lights That Wait", source = "Flash", era = "modern", xp = 300,
                lore = "The salvage from the mountains' foot has lights in it that blink with your heartbeat, and stop when you hold your breath.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Collect, item = "salvage", count = 2, take = false, text = "Find machines like the server room.", hint = "Architect wreckage at the far edge of the Plains." },
                    new QuestStep { kind = StepKind.Talk, target = "tinkerer", text = "Show Tomas.", hint = "The Tinkerer.", ask = "These lights wait for me.",
                        say = "He holds his own breath, watching. The lights wait for him too. He puts it down very gently." },
                } },
            new QuestDef { id = "painted_cave", title = "The Blue Between", source = "Flash", era = "stone_age", xp = 300,
                lore = "Out on the Plains the stalkers' hides glow blue in the cuts, like the lines between the painted hands.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "plains_stalker", count = 3, text = "Find the blue light from the cave.", hint = "Things that hunt in the tall grass." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the hearth.", ask = "The stalkers glow blue inside.",
                        say = "\"Then they are made too. Everything out there is made.\"" },
                } },
            new QuestDef { id = "long_winter", title = "Snow Falling Up", source = "Flash", era = "stone_age", xp = 300,
                lore = "The Husks walk against the wind the way the snow fell upward. Half-made people. Oru wept when you told him.",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Kill, target = "husk", count = 2, text = "Find what moves against the wind on the Plains.", hint = "Out past the Grass Stone." },
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Tell Oru.", hint = "The old man by the hearth.", ask = "There are people out there, half made.",
                        say = "Oru is quiet a long time. \"Then they tried to make us, and some of us didn't come out right.\"" },
                } },

            // ---- Curious objects ----
            new QuestDef { id = "bone", title = "The Carved Bone", source = "Item", xp = 140,
                lore = "The bone carries a map scratched by someone who woke here before you: the river, the stones, and a note in a hand you nearly recognise: 'It resets.'",
                steps = new[]
                {
                    new QuestStep { kind = StepKind.Talk, target = "elder", text = "Ask Oru about the carved bone.", hint = "The old man reads marks.", ask = "Can you read this bone?",
                        say = "\"Not my marks. Someone who came before. Take it to the first stone, where you all wake. Hold it up.\"" },
                    new QuestStep { kind = StepKind.Bring, target = "forest_1", item = "carved_bone", count = 1, text = "Hold the bone up at the Waking Stone.", hint = "The first stone, where everyone wakes.",
                        say = "In the stone's light the scratches line up into a map, and two words: 'It resets.'" },
                } },
        };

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
