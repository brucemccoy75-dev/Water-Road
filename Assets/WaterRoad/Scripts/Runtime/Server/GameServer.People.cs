using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The people of the three settlements (the Waking Camp, the Ford, the Edge) and the greeters who
    /// keep the stones. Nobody here is an authority: each one explains the world from where they stand,
    /// and the explanations do not agree.
    ///
    /// Greeters are the in-world tutorial: Ruth, at the Waking Stone, talks new arrivals through their
    /// first hour (GameServer.Opening.cs); the others hand the dawn pile (plain cloth clothes and a
    /// ration) to anyone who reaches them before touching a stone, give one rule each visit, and meet you again when you die at their stone. Their
    /// welcome is word for word the same at every stone, whoever says it; a player who hears it from two
    /// of them has noticed something (Suspicion).
    /// </summary>
    public sealed partial class GameServer
    {
        public const string GreeterRole = "Greeter";

        /// <summary>The same words at every stone.</summary>
        public const string Welcome = "\"Easy. You're here now. Touch the stone so it knows you. If you die, you wake here. It hurts the first few times.\"";

        static readonly string[] DawnPile = { "cloth_shirt", "cloth_pants", "cloth_wraps" };

        static readonly Dictionary<string, string> GreeterLooks = new Dictionary<string, string>
        {
            ["greeter_1"] = "Ruth has a stack of folded cloth over one arm and is already holding a shirt out to the next person. She says it kindly, and fast, the way you say a thing for the hundredth time today.",
            ["greeter_2"] = "Tak looks you over from head to foot, the way a hunter checks an animal for hurts. He has few words of your tongue. These ones come out whole.",
            ["greeter_3"] = "Halloran sits with his back against the stone and his eyes half shut. The words come out flat, worn smooth as river rock.",
        };

        /// <summary>One rule a visit, in turn: binding, the ration, the sickness, the way on.</summary>
        static readonly Dictionary<string, string[]> GreeterRules = new Dictionary<string, string[]>
        {
            ["greeter_1"] = new[]
            {
                "\"Touch every stone you come to. The last one you touched is the one that takes you back.\"",
                "\"At dawn there's a ration in the cylinder at its foot. One each. Eat it; it's the only breakfast going.\"",
                "\"Dying costs. You come back weak for a few minutes: slower, softer. Die again before it lifts and it's worse. Sit by the stone until it passes.\"",
                "\"There are people at the ford. Follow the river east and keep the water on your right. It's a fair walk. Don't leave the path for anything that calls you by name.\"",
            },
            ["greeter_2"] = new[]
            {
                "He lays his palm flat on the stone, then on your chest. \"Touch. Each stone. Last one keeps you.\"",
                "He points at the cylinder, then at the sky where the sun comes up. \"Dawn. Food. One.\"",
                "He mimes falling, then getting up slowly, one hand on his ribs. \"Come back small. Sit. Wait.\"",
                "He points east along the water. \"Old ones. Where trees stop.\" Then south, across the river, and shakes his head.",
            },
            ["greeter_3"] = new[]
            {
                "\"Bind here. It's the last stone with anyone standing at it.\"",
                "\"The ration comes at dawn. Out on the grass, Greg's people take the dawn pile before you're awake. So eat here.\"",
                "\"You'll die out there. Everyone does. You come back weak, and you come back, and after a while that's the part that frightens you.\"",
                "\"Past the trees it's grass, and Greg's bandits. The stones out there have a cold fire and a note. Read the note.\"",
            },
        };

        static readonly Dictionary<string, string> Answers = new Dictionary<string, string>
        {
            // The word in the note. Nobody has one; everybody does something when they hear it.
            ["greeter_1:captain"] = "Ruth's stick stops halfway to the fire. \"Who's been saying that word to you?\" Then she is busy with the coals again. \"There's no captain here, love. There isn't a boat. I'd not go asking it too loudly, if I were you. There's some across the water who'd come a long way to hear it.\"",
            ["builder:captain"] = "\"Captain?\" Maud weighs a stone in her hand and forgets to put it down. \"No boats, no captains. Folk have tried boats. The river takes them apart and leaves the planks on the bank, tidy, like it was handing them back.\"",
            ["preacher:captain"] = "\"A captain!\" Amos beams. \"I like that. Somebody steering.\" The smile takes a moment too long to go. \"No. I'd have remembered.\"",
            ["fisher:captain"] = "Sela's knife stops. \"The old women had a story. A man who rides up the water against the pull, to see where it comes from.\" She starts gutting again. \"In the story he does not come back down.\"",
            ["tinkerer:captain"] = "\"You'd want a boat first.\" Tomas looks at the river the way he looks at a broken radio. \"Something with an engine. Metal hull. There isn't that much metal on this whole bank.\" He is already counting on his fingers. \"Ask me again if you find some.\"",
            ["elder:captain"] = "Oru closes his eyes. \"I walked toward the top of the river for a season, and I met a man walking down. He asked me whether the captain had come. I said, what is a captain? He sat down and wept.\"",
            ["dana:captain"] = "Dana stops pacing. \"Where did you read that? No. Don't tell me here.\" She glances at the nearest stone. \"If this place has an operator, it has somebody who's supposed to be in charge of the operator. I'd like a word with them.\"",
            ["trader:captain"] = "\"You're the fourth to ask me that.\" Nkem doesn't look up from the blanket. \"The other three asked it with the same face. I never saw them again, and I never forget a customer.\"",
            ["watch:captain"] = "\"Greg asks that.\" Ilse still doesn't turn round. \"Everyone his people take off the road, he asks them that before anything else. Has the captain come. He never says what he'll do about it.\"",

            // The greeters. Asked how long, they all say the same thing.
            ["greeter_2:who"] = "He taps his chest. \"Tak.\" He holds up both hands, all fingers, closes them, opens them again, many times, and shrugs.",
            ["greeter_2:place"] = "He crouches and draws in the dirt: a long wavy line, and stones standing along it at even spaces. He looks at the spaces for a while. Then he rubs it out.",
            ["greeter_2:advice"] = "He points at the woman laying the wall. \"Maud. Work.\" Then at the wolves' side of the woods, and shows you his teeth.",
            ["greeter_3:who"] = "\"Halloran. I was going somewhere when I woke here. I stopped at this stone to rest.\" He looks at his hands. \"I'm still resting.\"",
            ["greeter_3:place"] = "\"The old ones at the Edge will tell you. Oru says somebody made it. Dana says it's a machine dreaming. Me, I think it's a waiting room, and nobody is coming out to call a name.\"",
            ["greeter_3:advice"] = "\"Go and see the Edge. It's a short walk east, where the trees give up. They've been here longest. Then decide if you want to see the grass.\"",

            // The Ford: a second chance.
            ["builder:who"] = "\"Maud Ashby. I laid brick for thirty years, then I woke up here with no bricks. So I'm learning mud and timber. It's the same job. Things fall down unless somebody minds.\"",
            ["builder:place"] = "\"A ford with a wall round half of it, because we put one there. Three hundred dawns, give or take. Before us there was nobody at this stone, and now there's a dozen. That's all the answer I need.\"",
            ["builder:advice"] = "\"Gather driftwood on the bank and reeds by the water. Lend me a hand and I'll see you right. Nobody here teaches anybody anything, mind; you get better by doing, same as anywhere. And when you've outgrown the boars, the old ones live at the edge of the trees. Tomas is with them. He knows wire, if wire's your thing.\"",
            ["preacher:who"] = "\"Amos. Brother Amos, they call me, which is a joke that stuck. I sold insurance. I know what a second policy looks like.\"",
            ["preacher:place"] = "\"We were given another go. Every one of us died, and every one of us woke up fed, whole and young enough to work. You don't have to know who signed it to know what it is. Don't waste it.\"",
            ["preacher:advice"] = "\"Build something. That's the whole of it. And don't listen to the old ones at the Edge. A woman there will tell you none of this is real. Ask her why she eats.\"",
            ["fisher:who"] = "\"Sela. I fished the cold water before the ice took me. This water is warmer and the fish are stupider. I am not complaining.\"",
            ["fisher:place"] = "\"A river. It has fish in it, the same fish, in the same pools, every morning. I do not ask a river questions.\"",
            ["fisher:advice"] = "\"Bring me reeds or hides and I will trade. Cross on the bridge, never swim it: the current throws you back at your own bank and wears you out till you go under. And keep away from the hollow south of the bridge where the trees stand in the water. Something long lives there. If you must walk somewhere, walk to the black tree, past the second stone and back from the river. No storm did that to it.\"",

            // The Edge: the oldest arrivals, tired and split.
            ["tinkerer:who"] = "\"Tomas Reyes. I fixed radios, then phones, then things that didn't have names yet. Here I fix eels.\" He grins. \"It's a living.\"",
            ["tinkerer:place"] = "\"Honestly? Something built. Look at the stones: no tool marks, no weathering, and they hum at a steady pitch. Nature isn't that tidy. But don't quote me by the stones.\"",
            ["tinkerer:advice"] = "\"Catch an eel or two, bring me copper if you find it, and I'll show you a trick or two. Can't teach you more than that; it comes to you or it doesn't. And bind at the Pine Stone before you go out on the grass. You wake where you're bound.\"",
            ["elder:who"] = "\"Oru. I was old before your people had a word for old. I have died here more times than I have fingers, and I wake by the same stone each time, and the fire is always this warm.\"",
            ["elder:place"] = "\"The river runs one way and does not end. I walked it for a season. The stones are always the same distance apart. A hunter knows a made thing from a grown thing.\"",
            ["elder:advice"] = "\"Eat what the stone gives at dawn. Do work for people: the wall-woman at the ford, the wire-man here. Hands that work get clever. And when you die, listen to what you dream. Then come and tell me.\"",
            ["dana:who"] = "\"Dana Whitfield. Structural engineer. I know what load paths look like and I know what rendering shortcuts look like, and I am telling you this place is full of the second kind.\"",
            ["dana:place"] = "\"Count the tree shapes. There are about nine. Watch the river: the ripples repeat. Somebody built this cheaply and well, which is the worst combination.\"",
            ["dana:advice"] = "\"Keep a log. Write down everything that's wrong. One odd thing is a mistake. Ten odd things are a design.\"",
            ["trader:who"] = "\"Nkem. I had a stall in a market that smelled of diesel and oranges. Now I have a blanket. The trade is the same: you have a thing, I have a thing.\"",
            ["trader:place"] = "\"I don't sell answers. Oru and Dana give those away, and you see what they're worth. Ask who was here first. Everyone names somebody older. I've followed it round twice and ended up back at myself.\"",
            ["trader:advice"] = "\"Bring pelts, bring salvage off the grass. And don't bring me anything with Greg's mark on it. His people come back for their things.\"",
            ["watch:who"] = "\"Ilse. I keep the watch. Somebody has to face the grass.\"",
            ["watch:place"] = "\"Out there? Greg's. He woke early and worked out before anyone that dying doesn't stick. Decided that meant nothing counts. He's very calm about it. That's the frightening part.\"",
            ["watch:advice"] = "\"His people are bandits, and they'd die for him. He feeds them better than anyone on the river: tins, biscuit, coffee. Nobody knows where from. They hold a stone of their own under the north mountains, and a town on a rock past Watch Hill that you can only reach by his bridge. Kill one and he's back by dark. That's the trouble with Greg.\"",
        };

        /// <summary>Barter: what a person will swap. (talker, option id, what they say, give, count, get, count)</summary>
        static readonly (string talker, string id, string label, string give, int n, string get, int m)[] Trades =
        {
            ("fisher", "reeds", "Four reeds for an eel's organ.", "reeds", 4, "eel_organ", 1),
            ("fisher", "hides", "Two boar hides for reed sandals.", "boar_hide", 2, "reed_sandals", 1),
            ("trader", "pelts", "Three wolf pelts for a hide cap.", "wolf_pelt", 3, "hide_cap", 1),
            ("trader", "salvage", "Three pieces of salvage for two batteries.", "salvage", 3, "battery", 2),
            ("trader", "hide", "Two stalker hides for a rope belt.", "stalker_hide", 2, "rope_belt", 1),
        };

        static bool IsGreeter(Talker t) => t != null && t.role == GreeterRole;

        /// <summary>What a person says when you walk up (null = the older tables).</summary>
        string PeopleGreeting(Session s, Talker t)
        {
            if (t.id == RuthId) return RuthGreeting(s);
            if (IsGreeter(t))
            {
                GreeterLooks.TryGetValue(t.id, out string look);
                return (look ?? t.displayName + " meets you at the stone.") + "\n\n" + Welcome;
            }
            switch (t.id)
            {
                case "preacher": return "Amos is splitting kindling and talking to nobody in particular, loudly. \"Another one! Good. You look terrible. That's how you know it's a fresh start.\"";
                case "fisher": return "Sela is gutting fish on a flat stone without looking at her hands. \"You want to trade, or you want to stare?\"";
                case "trader": return "Nkem has a blanket spread with things: pelts, a coil of wire, half a boot. \"Everything here came out of somebody's hands. Yours next.\"";
                case "watch": return "Ilse doesn't turn round. She is watching the grass. \"Say what you want. I can listen and look.\"";
            }
            return null;
        }

        void PeopleOpen(Session s, Talker t, StringBuilder text, List<(string, string)> options)
        {
            if (IsGreeter(t))
            {
                // The dawn pile, once, for anyone who reached a greeter before their first stone
                // (the welcome kit has clothes in it). Ruth sends you to the stone for yours.
                if (t.id != RuthId && Flag(s, "dawnpile") == null && Flag(s, "kit") == null)
                {
                    SetFlag(s, "dawnpile", "1");
                    foreach (string item in DawnPile) AddItem(s, item, 1, false, keep: true);
                    AddItem(s, "ration_recovery", 1, false, keep: true);
                    text.Append("\n\nA bundle is pushed into your arms: a cloth shirt, cloth pants, wraps for your feet, a ration. \"Every dawn there's a pile by the stone. Nobody's ever seen it arrive.\"");
                    Tell(s, "You are given a cloth shirt, cloth pants, cloth wraps and a ration. Open your bag (I) to put them on.", ChatKind.Loot);
                    Log($"{s.Name} takes the dawn pile from {t.id}");
                }
                // One rule a visit (Ruth's start once you have your kit).
                if (GreeterRules.TryGetValue(t.id, out string[] rules) && (t.id != RuthId || Flag(s, "kit") != null))
                {
                    int n = int.TryParse(Flag(s, "greet:" + t.id), out int k) ? k : 0;
                    text.Append("\n\n" + rules[n % rules.Length]);
                    SetFlag(s, "greet:" + t.id, (n + 1).ToString());
                }
                HeardWelcome(s, t);
                options.Add(("ask:long", "How long have you been here?"));
            }
            MoneyOpen(s, t, options);
            if (Trades.Any(tr => tr.talker == t.id)) options.Add(("shop:swap", "Would you swap for something?"));
        }

        /// <summary>The second greeter you hear say it: the same words, from a different mouth.</summary>
        void HeardWelcome(Session s, Talker t)
        {
            if (Flag(s, "heard:" + t.id) != null) return;
            SetFlag(s, "heard:" + t.id, "1");
            int heard = s.Character.Flags.Keys.Count(k => k.StartsWith("heard:"));
            int index = System.Array.FindIndex(StoryTables.Slips, sl => sl.talker == "greeters");
            if (heard < 2 || index < 0 || Flag(s, "slip:" + index) != null) return;
            SetFlag(s, "slip:" + index, $"{t.displayName}|{PlaceName(s.Player.transform.position)}");
            Tell(s, StoryTables.Slips[index].line, ChatKind.Story);
            Tell(s, "Noted in your Discovery Log: the greeters all say the same words.", ChatKind.Slip);
            Log($"{s.Name} notices the greeters' welcome; suspicion {Suspicion(s)}");
        }

        bool PeopleChoice(Session s, Talker t, string option)
        {
            if (MoneyChoice(s, t, option)) return true;
            if (option == "shop:swap") { ShopCounter(s, t, "swap"); return true; }
            if (!option.StartsWith("trade:")) return false;
            string id = option.Substring(6);
            foreach (var tr in Trades)
            {
                if (tr.talker != t.id || tr.id != id) continue;
                var give = data.Item(tr.give); var get = data.Item(tr.get);
                if (give == null || get == null) return false;
                if (CountItem(s, tr.give) < tr.n) { Say(s, t, $"\"{tr.n} {give.displayName.ToLower()}. You have {CountItem(s, tr.give)}. Come back when you can count.\""); return true; }
                RemoveItem(s, tr.give, tr.n);
                AddItem(s, tr.get, tr.m, keep: true);
                Log($"{s.Name} trades {tr.n} {tr.give} for {tr.m} {tr.get} with {t.id}");
                ShopCounter(s, t, "swap", "\"Done. A fair swap. They're all fair here; nobody's worked out how to cheat yet.\"");
                SendState(s);
                return true;
            }
            return false;
        }

        /// <summary>Waking at a stone someone keeps: they have seen you before.</summary>
        void GreetTheDead(Session s, Vector3 at)
        {
            Talker g = Interactables.All.OfType<Talker>().FirstOrDefault(t => IsGreeter(t) && Flat(t.transform.position - at) < 16f);
            if (g == null)
            {
                Monolith m = Monolith.Find(s.Character.BoundMonolith);
                if (m != null && m.held && m.id == RebornStoneId) Tell(s, $"You wake at {m.displayName}, on warm iron plates. Hoods turn toward you, and under them, a ring of red eyes.", ChatKind.Story);
                else if (m != null && m.held) Tell(s, $"You wake at {m.displayName}, inside the bandits' wall. Heads in red sashes turn.", ChatKind.Story);
                else if (m != null && m.biome == "plains") Tell(s, "You wake by a cold fire. Nobody is here to say anything.", ChatKind.Story);
                return;
            }
            string line = g.id == "greeter_2" ? "He holds up fingers for how many times, and almost smiles. \"Back. Easier now. Should not be.\""
                : "\"Back already? It gets easier. It shouldn't, but it does.\"";
            Tell(s, $"{g.displayName}: {line}", ChatKind.Say);
        }

        // ---- Greg's Chosen: people, not monsters ----

        public const string Creed = "\"Nothing sticks. Take what's given. Greg chose us.\"";
        float nextCreedTick;

        /// <summary>The Chosen say the creed when they fight, word for word, every one of them.</summary>
        void ChosenTick()
        {
            if (Time.time < nextCreedTick) return;
            nextCreedTick = Time.time + Random.Range(9f, 16f);
            var fighting = Npc.All.Where(n => n != null && n.Def != null && n.Def.group == "raiders" && n.Def.id != GregId && n.Mind == Npc.State.Engaged).ToList();
            if (fighting.Count == 0) return;
            Npc who = fighting[Random.Range(0, fighting.Count)];
            foreach (Session o in Playing)
                if ((o.Player.transform.position - who.transform.position).sqrMagnitude < 30f * 30f)
                    Tell(o, $"The {who.DisplayName} says: {Creed}", ChatKind.Say);
        }

        /// <summary>The stone the Chosen hold, where their dead wake (null on a world without it).</summary>
        public static Monolith ChosenStone => Monolith.All.FirstOrDefault(m => m.held && m.id == "broken");
        public static Monolith RebornStone => Monolith.All.FirstOrDefault(m => m.held && m.id == RebornStoneId);

        /// <summary>The stone a faction holds, where its dead wake (raiders: the broken stone; the Reborn: the Quiet Stone).</summary>
        public static Monolith HeldStoneOf(string group) => group switch
        {
            "raiders" => ChosenStone,
            "reborn" => RebornStone,
            _ => null,
        };
    }
}
