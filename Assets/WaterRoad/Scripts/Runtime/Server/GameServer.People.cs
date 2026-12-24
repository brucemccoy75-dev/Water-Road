using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The people of the Waking Camp and the Landing (the one town, since 12-24). Nobody here is an authority: each one explains the world from where they stand,
    /// and the explanations do not agree.
    ///
    /// Ruth, at the Waking Stone, is the greeter: she talks new arrivals through their first hour
    /// (GameServer.Opening.cs), gives one rule each visit, and meets you again when you die at her stone. Maud, in
    /// town, says Ruth's welcome to a newcomer word for word; a player who has heard it from both has noticed
    /// something (Suspicion).
    /// </summary>
    public sealed partial class GameServer
    {
        public const string GreeterRole = "Greeter";

        /// <summary>The same words, whoever says them.</summary>
        public const string Welcome = "\"Easy. You're here now. Touch the stone so it knows you. If you die, you wake here. It hurts the first few times.\"";

        /// <summary>One rule a visit, in turn: binding, the ration, the sickness, the way on.</summary>
        static readonly Dictionary<string, string[]> GreeterRules = new Dictionary<string, string[]>
        {
            ["greeter_1"] = new[]
            {
                "\"Touch every stone you come to. The last one you touched is the one that takes you back.\"",
                "\"At dawn there's a ration in the cylinder at its foot. One each. Eat it; it's the only breakfast going.\"",
                "\"Dying costs. You come back weak for a few minutes: slower, softer. Die again before it lifts and it's worse. Sit by the stone until it passes.\"",
                "\"There are people at the Landing. Follow the river east and keep the water on your right. It isn't far; you can see the smoke. Don't leave the path for anything that calls you by name.\"",
            },
        };

        static readonly Dictionary<string, string> Answers = new Dictionary<string, string>
        {
            // The word in the note. Nobody has one; everybody does something when they hear it.
            ["greeter_1:captain"] = "Ruth's stick stops halfway to the fire. \"Who's been saying that word to you?\" Then she is busy with the coals again. \"There's no captain here, love. There isn't a boat. I'd not go asking it too loudly, if I were you. There's some across the water who'd come a long way to hear it.\"",
            ["builder:captain"] = "\"Captain?\" Maud weighs a stone in her hand and forgets to put it down. \"No boats, no captains. Folk have tried boats. The river takes them apart and leaves the planks on the bank, tidy, like it was handing them back.\"",
            ["fisher:captain"] = "Sela's knife stops. \"The old women had a story. A man who rides up the water against the pull, to see where it comes from.\" She starts gutting again. \"In the story he does not come back down.\"",
            ["tinkerer:captain"] = "\"You'd want a boat first.\" Tomas looks at the river the way he looks at a broken radio. \"Something with an engine. Metal hull. There isn't that much metal on this whole bank.\" He is already counting on his fingers. \"Ask me again if you find some.\"",
            ["elder:captain"] = "Oru closes his eyes. \"I walked toward the top of the river for a season, and I met a man walking down. He asked me whether the captain had come. I said, what is a captain? He sat down and wept.\"",
            ["dana:captain"] = "Dana stops pacing. \"Where did you read that? No. Don't tell me here.\" She glances at the nearest stone. \"If this place has an operator, it has somebody who's supposed to be in charge of the operator. I'd like a word with them.\"",
            ["trader:captain"] = "\"You're the fourth to ask me that.\" Nkem doesn't look up from the counter. \"The other three asked it with the same face. I never saw them again, and I never forget a customer.\"",
            ["watch:captain"] = "\"Greg asks that.\" Ilse still doesn't turn round. \"Everyone his people take off the road, he asks them that before anything else. Has the captain come. He never says what he'll do about it.\"",

            // The Landing.
            ["builder:who"] = "\"Maud Ashby. I laid brick for thirty years, then I woke up here with no bricks. So I'm learning mud and timber, and whatever the others brought in their heads. It's the same job. Things fall down unless somebody minds.\"",
            ["builder:place"] = "\"A town. Look at it: a Roman's porch, a brick terrace, tents, a shed made of doors. Everybody builds the house they remember. Three hundred dawns, give or take, and before that there was grass. We were given another go. That's all the answer I need.\"",
            ["builder:advice"] = "\"Gather driftwood on the bank and reeds by the water. Lend me a hand and I'll see you right. Nobody here teaches anybody anything, mind; you get better by doing, same as anywhere. Tomas is across the square, under the blue sheet. He knows wire, if wire's your thing. And sit with old Oru by the fire. He's been here longest.\"",
            ["fisher:who"] = "\"Sela. I fished the cold water before the ice took me. This water is warmer and the fish are stupider. I am not complaining.\"",
            ["fisher:place"] = "\"A river. It has fish in it, the same fish, in the same pools, every morning. I do not ask a river questions.\"",
            ["fisher:advice"] = "\"Bring me reeds or hides and I will trade. Cross on the bridge, never swim it: the current throws you back at your own bank and wears you out till you go under. And keep away from the hollow south of the bridge where the trees stand in the water. Something long lives there. If you must walk somewhere, walk to the black tree. Up the river past the second stone, then back from the water. No storm did that to it.\"",

            ["tinkerer:who"] = "\"Tomas Reyes. I fixed radios, then phones, then things that didn't have names yet. Here I fix eels.\" He grins. \"It's a living.\"",
            ["tinkerer:place"] = "\"Honestly? Something built. Look at the stones: no tool marks, no weathering, and they hum at a steady pitch. Nature isn't that tidy. But don't quote me by the stones.\"",
            ["tinkerer:advice"] = "\"Catch an eel or two, bring me copper if you find it, and I'll show you a trick or two. Can't teach you more than that; it comes to you or it doesn't. And bind at the Pine Stone before you go out on the grass, a long way up the river. You wake where you're bound.\"",
            ["elder:who"] = "\"Oru. I was old before your people had a word for old. I have died here more times than I have fingers, and I wake by the same stone each time, and the fire is always this warm.\"",
            ["elder:place"] = "\"The river runs one way and does not end. I walked it for a season. The stones are always the same distance apart. A hunter knows a made thing from a grown thing.\"",
            ["elder:advice"] = "\"Eat what the stone gives at dawn. Do work for people: the wall-woman at the gate, the wire-man under his blue sheet. Hands that work get clever. And when you die, listen to what you dream. Then come and tell me.\"",
            ["dana:who"] = "\"Dana Whitfield. Structural engineer. I know what load paths look like and I know what rendering shortcuts look like, and I am telling you this place is full of the second kind.\"",
            ["dana:place"] = "\"Count the tree shapes. There are about nine. Watch the river: the ripples repeat. Somebody built this cheaply and well, which is the worst combination.\"",
            ["dana:advice"] = "\"Keep a log. Write down everything that's wrong. One odd thing is a mistake. Ten odd things are a design.\"",
            ["trader:who"] = "\"Nkem. I had a stall in a market that smelled of diesel and oranges. Now I have a striped awning and nobody collecting the rent. The trade is the same: you have a thing, I have a thing.\"",
            ["trader:place"] = "\"I don't sell answers. Oru and Dana give those away, and you see what they're worth. Ask who was here first. Everyone names somebody older. I've followed it round twice and ended up back at myself.\"",
            ["trader:advice"] = "\"Bring pelts, bring salvage off the grass. And don't bring me anything with Greg's mark on it. His people come back for their things.\"",
            ["watch:who"] = "\"Ilse. I keep the watch. Somebody has to face up the river.\"",
            ["watch:place"] = "\"Up there? Woods, then grass, and the grass is Greg's. He woke early and worked out before anyone that dying doesn't stick. Decided that meant nothing counts. He's very calm about it. That's the frightening part.\"",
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
            switch (t.id)
            {
                case "fisher": return "Sela is gutting fish on a flat stone without looking at her hands. \"You want to trade, or you want to stare?\"";
                case "trader": return "Nkem has a counter spread with things under a striped awning: pelts, a coil of wire, half a boot. \"Everything here came out of somebody's hands. Yours next.\"";
                case "watch": return "Ilse doesn't turn round. She is watching the road up the river, where it goes in under the trees. \"Say what you want. I can listen and look.\"";
            }
            return null;
        }

        void PeopleOpen(Session s, Talker t, StringBuilder text, List<(string, string)> options)
        {
            if (IsGreeter(t))
            {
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
            if (t.id == "builder") MaudsWelcome(s, t, text);
            MoneyOpen(s, t, options);
            if (Trades.Any(tr => tr.talker == t.id)) options.Add(("shop:swap", "Would you swap for something?"));
        }

        /// <summary>Once, if Ruth has said it to you: somebody else has just come in at the gate, and Maud tells them.</summary>
        void MaudsWelcome(Session s, Talker t, StringBuilder text)
        {
            if (Flag(s, "heard:" + RuthId) == null || Flag(s, "heard:" + t.id) != null) return;
            text.Append("\n\nSomebody has wandered in at the gate behind you, still dripping. Maud looks past your shoulder, and her voice goes kind and quick, like someone else's. " + Welcome + " Then she picks up her hammer as if she hadn't spoken.");
            HeardWelcome(s, t);
        }

        /// <summary>The second person you hear say it: the same words, from a different mouth.</summary>
        void HeardWelcome(Session s, Talker t)
        {
            if (Flag(s, "heard:" + t.id) != null) return;
            SetFlag(s, "heard:" + t.id, "1");
            int heard = s.Character.Flags.Keys.Count(k => k.StartsWith("heard:"));
            int index = System.Array.FindIndex(StoryTables.Slips, sl => sl.talker == "welcome");
            if (heard < 2 || index < 0 || Flag(s, "slip:" + index) != null) return;
            SetFlag(s, "slip:" + index, $"{t.displayName}|{PlaceName(s.Player.transform.position)}");
            Tell(s, StoryTables.Slips[index].line, ChatKind.Story);
            Tell(s, "Noted in your Discovery Log: Ruth and Maud say the same words.", ChatKind.Slip);
            Log($"{s.Name} notices the welcome; suspicion {Suspicion(s)}");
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
            string line = "\"Back already? It gets easier. It shouldn't, but it does.\"";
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
