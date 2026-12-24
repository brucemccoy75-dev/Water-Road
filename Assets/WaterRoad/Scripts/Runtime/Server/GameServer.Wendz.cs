using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Beat 3 (Bruce 12-18): the story up to Ezra's capture, and Wendz, who replaces Bram.
    ///
    /// From level 4, the first time you head for a bridge over the river (Bruce 12-24), you hear screaming from the
    /// Waking Stone (chat, every half minute, with the direction). No bridge lets you over until Wendz comes with you:
    /// nobody reaches the estate without having met her. The Reborn have overrun it: the new arrivals lie dead round the stone, robed acolytes go through
    /// their things, and a tall one in purple goes from body to body reading each one's sealed note. Before you are
    /// close enough to see faces, Wendz (a fighter of your level) hauls you into the brush. From there you watch the
    /// dead wake again at the stone, one by one, and get searched again. She tells you about the Reborn and Ezra,
    /// marks Ezra on your map (the quest pin), and insists you go and stop her. She leads: over the Ford bridge, to
    /// the Reborn gate, to the house, up through it to the Librarian and the clock, down behind the hearth (the
    /// Librarian has the door's words), to the basement and the cat. Capturing Ezra and making her talk ends it.
    ///
    /// The hints this beat carries (nothing says Ezra is not human, docs/REBORN.md): she reads every note looking for
    /// one; she greets you by name, quotes your note, knows how you died and asks whether Mom's snack was still warm;
    /// Greg's tins and coffee are stacked at the Reborn gate, and Ezra knows where Greg's stores come from.
    ///
    /// Flags: q:stop_ezra (the steps), comp:w (Wendz, the companion system), wz:&lt;topic&gt; (asked her), wz:said =
    /// the last step she remarked on, wz:shallows = read the notes in the shallows, ezra:greeted, bridge:open = tests only.
    /// </summary>
    public sealed partial class GameServer
    {
        const string WendzKey = "w", WakingStoneId = "forest_1";
        const float RaidSpawnRange = 170f, RaidCatchRange = 70f, BridgeRange = 75f;
        const int RaidLevel = 4;

        sealed class Raid
        {
            public Session s;
            public readonly List<Npc> looters = new List<Npc>();
            public readonly List<Npc> bodies = new List<Npc>();
            public readonly List<Npc> woken = new List<Npc>();
            public Npc tall;
            public Vector3 stone;
            public float startedAt, nextBeat, leaveAt = -1f, goneAt = -1f;
            public int beat;
            public int nextBody;
            public bool watched;   // they saw the cutscene: no need to tell it again in the chat
        }

        readonly Dictionary<Session, Raid> raids = new Dictionary<Session, Raid>();
        readonly Dictionary<Session, float> nextScream = new Dictionary<Session, float>();

        static readonly string[] ArrivalNames = { "Marisol", "Tobiah", "Anneke", "Kwame", "Old Hester", "Bertil", "Yuki" };

        // ---- Hooks the companion system calls (GameServer.Companions.cs) ----

        static string CompanionLine(string key, string what) => what switch
        {
            "hello" => "There you are. Still breathing. Good.",
            "waiting" => "Wendz is sitting against the stone with her sword across her knees, sharpening it with a pebble. \"Ready, then? People are still dying while we sit here.\"",
            "with" => "Wendz checks the edge of her sword with her thumb, then looks at you. \"Still with me? Good.\"",
            "joined" => "\"Good. Stay close and keep your head down.\"",
            "kick" => "\"Fine. I'll be at your stone. Don't make me come looking.\"",
            "thisway" => "This way! Keep up!",
            _ => "",
        };

        static string CompanionStartingGear(string key) => key == WendzKey ? "rusty_sword|hide_wraps" : null;

        /// <summary>Wendz is held back from the Followers tab while her first scene is still playing.</summary>
        bool CompanionStoryHolds(Session s, string key) => key == WendzKey && StepOf(s, StoryTables.WendzQuest) == 0;

        void CompanionStoriesOnLevel(Session s) { }

        void CompanionStoriesOnRespawn(Session s) { }

        void CompanionStoriesGone(Session s)
        {
            EndRaid(s, true);
            nextScream.Remove(s);
        }

        void CompanionStoriesTick(Session s)
        {
            StartScreams(s);
            int step = StepOf(s, StoryTables.WendzQuest);
            if (step == 0) ScreamStep(s);
            if (step == 1) MeetStep(s);
            if (raids.TryGetValue(s, out Raid r)) RaidTick(r);
            if (step >= 2) WendzRemarks(s, step);
            else if (step < 0 && QuestDone(s, StoryTables.WendzQuest)) WendzRemarks(s, 7);
            NotesInTheShallows(s);
            // Whoever caught Ezra before there was anything after her.
            if (step < 0 && QuestDone(s, StoryTables.WendzQuest) && !QuestKnown(s, StoryTables.AfterEzra)) StartQuest(s, StoryTables.AfterEzra);
            // A capture from before this quest reached that step doesn't count: Ezra has to be caught for it.
            if (step == 5 && Flag(s, "wz:fresh") == null) { SetFlag(s, "wz:fresh", "1"); SetFlag(s, "ezra_caught", null); }
        }

        // ---- The screaming ----

        void StartScreams(Session s)
        {
            if (s.Character == null || s.Pc.Level.Value < RaidLevel || QuestKnown(s, StoryTables.WendzQuest)) return;
            if (!HasClass(s) || Flag(s, "kit") == null || !NearABridge(s.Player.transform.position)) return;
            if (!StartQuest(s, StoryTables.WendzQuest, true)) return;
            Toast(s, "Somewhere far off, people are screaming.");
            Tell(s, $"You have one foot turned toward the bridge when it reaches you. Screaming. Far off, {DirectionTo(s, WakingStone())}, back toward the Waking Stone: a lot of voices, and then fewer.", ChatKind.Story);
            Tell(s, "New in your Discovery Log: Stop Ezra. Find out who is screaming at the Waking Stone. (It's on your map, M.)", ChatKind.Story);
            nextScream[s] = Time.time + 30f;
        }

        static bool NearABridge(Vector3 p)
        {
            if (DungeonLayout.Inside(p)) return false;
            foreach (string id in Wilds.BridgeMarkers)
                if (WorldMarker.Find(id) is WorldMarker m && Flat(m.transform.position - p) < BridgeRange) return true;
            return false;
        }

        /// <summary>The bridges are shut to you until Wendz takes you over (the client holds you: PlayerMotor.Leash).</summary>
        void FillViewBridges(Session s, PlayerView v)
        {
            int step = StepOf(s, StoryTables.WendzQuest);
            bool open = QuestDone(s, StoryTables.WendzQuest) || step >= 2 || Flag(s, "bridge:open") != null;
            v.bridgeText = open ? ""
                : step == 1 ? "Wendz knows the way over there. I'm not going without her."
                : step == 0 ? "Those people are still screaming. I can't walk away from that."
                : "Purple robes on the far bank, and they've seen me. Ruth said not yet. She's right. (Level 4)";
        }

        Vector3 WakingStone() => Monolith.Find(WakingStoneId) is Monolith m ? m.transform.position : new Vector3(146f, 0f, 470f);

        static string DirectionTo(Session s, Vector3 to)
        {
            Vector3 d = to - s.Player.transform.position;
            float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (a < 0) a += 360f;
            string[] names = { "to the north", "to the north-east", "to the east", "to the south-east", "to the south", "to the south-west", "to the west", "to the north-west" };
            return names[Mathf.RoundToInt(a / 45f) % 8];
        }

        static readonly string[] Screams =
        {
            "Screaming again, {0}. Someone is shouting a name, over and over.",
            "A long scream carries along the river, {0}, and stops short.",
            "From the Waking Stone, {0}: people screaming, and under it, laughter.",
            "Another scream, {0}. Then a crash like metal on stone, and a cheer.",
        };

        void ScreamStep(Session s)
        {
            if (DungeonLayout.Inside(s.Player.transform.position)) return;
            Vector3 stone = WakingStone();
            float d = Flat(stone - s.Player.transform.position);
            if (d > 90f && (!nextScream.TryGetValue(s, out float at) || Time.time >= at))
            {
                nextScream[s] = Time.time + Random.Range(26f, 38f);
                Tell(s, string.Format(Screams[Random.Range(0, Screams.Length)], DirectionTo(s, stone)), ChatKind.Story);
            }
            if (d < RaidSpawnRange && !raids.ContainsKey(s)) SpawnRaid(s, stone);
            if (d < RaidCatchRange && raids.ContainsKey(s)) PulledAside(s, stone);
        }

        // ---- The raid at the stone ----

        void SpawnRaid(Session s, Vector3 stone)
        {
            var r = new Raid { s = s, stone = stone, startedAt = Time.time };
            raids[s] = r;
            EnemyDef arrival = data.Enemy("story_arrival"), acolyte = data.Enemy("reborn_acolyte"), tall = data.Enemy("reborn_keeper") ?? data.Enemy("reborn_warden");
            int L = Mathf.Max(1, s.Pc.Level.Value);
            for (int i = 0; i < 6 && arrival != null; i++)
            {
                Vector3 p = NearOnLand(stone, 6f + i * 1.6f, i * 61f);
                Npc b = SpawnNpc(arrival, 1, p, null, "raid_" + s.Name, ArrivalNames[i % ArrivalNames.Length]);
                b.Form.Value = "companion";
                LayDead(b);
                r.bodies.Add(b);
            }
            for (int i = 0; i < 5 && acolyte != null; i++)
            {
                Npc a = SpawnNpc(acolyte, Mathf.Clamp(L, 3, 5), NearOnLand(stone, 9f + i * 2f, 30f + i * 70f), null, "raid_" + s.Name);
                int k = i;
                a.Brain = n => LooterBrain(n, r, k);
                r.looters.Add(a);
            }
            if (tall != null)
            {
                r.tall = SpawnNpc(tall, 7, NearOnLand(stone, 5f, 200f), null, "raid_" + s.Name, "a tall one in purple");
                r.tall.Brain = n => TallBrain(n, r);
            }
            Log($"{s.Name}: the raid at the Waking Stone ({r.bodies.Count} dead, {r.looters.Count} looters)");
        }

        Vector3 NearOnLand(Vector3 c, float radius, float angle)
        {
            Vector3 p = c + Quaternion.Euler(0, angle, 0) * Vector3.forward * radius;
            for (int i = 0; i < 8; i++)
            {
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, Water.LandMask) && Mathf.Abs(hit.position.y - c.y) < 5f) return hit.position;
                p = c + Quaternion.Euler(0, angle + 40f * (i + 1), 0) * Vector3.forward * radius;
            }
            return c;
        }

        /// <summary>A body: down and still, but not a corpse the server clears in 8 s (the raid stands it up again).</summary>
        static void LayDead(Npc b)
        {
            b.Brain = n => true;
            b.Vitals.Health.Value = 0;
            b.Vitals.Dead.Value = true;
        }

        bool LooterBrain(Npc n, Raid r, int k)
        {
            if (r.leaveAt >= 0f) { n.CompanionGo(r.stone + new Vector3(80f, 0f, -20f), n.Def.walkSpeed * 1.6f, 1f); return true; }
            var bodies = r.bodies.Where(b => b != null).ToList();
            if (bodies.Count == 0) return true;
            // Each looter works on one body for a while, then the next.
            Npc b = bodies[(k + (int)((Time.time - r.startedAt) / 11f)) % bodies.Count];
            if (Vector3.Distance(n.transform.position, b.transform.position) > 1.6f) n.CompanionGo(b.transform.position, n.Def.walkSpeed, 1.2f);
            else { n.CompanionStop(); n.CompanionFace(b.transform.position); }
            return true;
        }

        bool TallBrain(Npc n, Raid r)
        {
            if (r.leaveAt >= 0f) { n.CompanionGo(r.stone + new Vector3(80f, 0f, -20f), n.Def.walkSpeed * 1.4f, 1f); return true; }
            // The tall one reads the notes: body to body, and to each one who wakes at the stone.
            var all = r.woken.Where(w => w != null).Concat(r.bodies.Where(b => b != null)).ToList();
            if (all.Count == 0) return true;
            Npc b = all[(int)((Time.time - r.startedAt) / 7f) % all.Count];
            if (Vector3.Distance(n.transform.position, b.transform.position) > 1.4f) n.CompanionGo(b.transform.position, n.Def.walkSpeed, 1f);
            else { n.CompanionStop(); n.CompanionFace(b.transform.position); }
            return true;
        }

        /// <summary>What you watch from the brush while Wendz talks: the dead wake at the stone and get read again. Told in
        /// words only when the cutscene couldn't show it.</summary>
        static readonly string[] RaidBeats =
        {
            "Down by the stone, the tall one in purple kneels by a body, takes something from its hand, unfolds it and reads it. Then lets it fall into the water.",
            "The stone flares white. One of the bodies on the bank is simply gone, and the same woman comes up out of the shallows beside the stone, coughing, alive. Two acolytes are waiting for her.",
            "The tall one is beside her before she can stand. A hand out: give it. She holds out her note. It is read, and dropped in the river, and the tall one moves on without a word.",
            "The stone flares again, and again. The dead keep coming back, wet and new, and every one of them is searched for the same small folded square of paper.",
            "The tall one stops, holding a note up to the light a long moment. Then that one goes in the water too.",
        };

        void RaidTick(Raid r)
        {
            Session s = r.s;
            float t = Time.time;
            if (r.goneAt >= 0f && t >= r.goneAt) { EndRaid(s, true); return; }
            if (r.leaveAt >= 0f && t >= r.leaveAt)
            {
                foreach (Npc n in r.looters.Concat(new[] { r.tall })) if (n != null && n.IsServerInitialized) n.Despawn();
                r.looters.Clear(); r.tall = null;
                r.leaveAt = float.MaxValue;   // gone; the bodies stand up on their own
            }
            // While you watch (after Wendz pulls you in): beats, and the dead wake one by one.
            if (StepOf(s, StoryTables.WendzQuest) >= 1 && t >= r.nextBeat && r.nextBeat > 0f)
            {
                if (r.beat < RaidBeats.Length && !r.watched) Tell(s, RaidBeats[r.beat], ChatKind.Story);
                r.beat++;
                r.nextBeat = t + 13f;
                WakeOneBody(r);
            }
        }

        void WakeOneBody(Raid r)
        {
            Npc b = r.bodies.FirstOrDefault(x => x != null);
            EnemyDef arrival = data.Enemy("story_arrival");
            if (b == null || arrival == null) return;
            string name = b.NameOverride.Value;
            r.bodies.Remove(b);
            if (b.IsServerInitialized) b.Despawn();
            Npc w = SpawnNpc(arrival, 1, NearOnLand(r.stone, 3f, Random.Range(0f, 360f)), null, "raid_" + r.s.Name, name);
            w.Form.Value = "companion";
            Vector3 stone = r.stone;
            w.Brain = n => { if (!n.CompanionMoving && Random.value < 0.05f) n.CompanionGo(stone + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(4f, 12f), n.Def.walkSpeed, 1f); return true; };
            r.woken.Add(w);
        }

        void EndRaid(Session s, bool now)
        {
            if (!raids.TryGetValue(s, out Raid r)) return;
            if (!now)
            {
                if (r.leaveAt < 0f) { r.leaveAt = Time.time + 14f; r.goneAt = Time.time + 90f; }
                return;
            }
            foreach (Npc n in r.looters.Concat(r.bodies).Concat(r.woken).Concat(new[] { r.tall }))
                if (n != null && n.IsServerInitialized) n.Despawn();
            raids.Remove(s);
            Log($"{s.Name}: the raid at the Waking Stone is over");
        }

        // ---- Wendz pulls you aside ----

        void PulledAside(Session s, Vector3 stone)
        {
            if (s.Vitals.Dead.Value || !raids.TryGetValue(s, out Raid r)) return;
            // Always the same brush, east of the stone above the trail: the cutscene's shots are composed from it.
            Vector2 h = Cutscenes.RaidScene.Hide, w = Cutscenes.RaidScene.WendzFromYou;
            Vector3 hide = NearOnLand(stone + new Vector3(h.x, 0f, h.y), 0f, 0f);
            Vector3 look = stone - hide; look.y = 0f;
            Teleport(s, hide + Vector3.up * 0.2f, Quaternion.LookRotation(look).eulerAngles.y);
            s.Vitals.SetSitting(true);

            SetFlag(s, "comp:" + WendzKey, "met");
            Companion c = CompanionOf(s, WendzKey);
            if (c == null || c.npc == null) c = SpawnCompanion(s, WendzKey, hide, 1.6f);
            if (c == null) return;
            c.waiting = false;
            c.nextDialog = Time.time + 120f;
            c.npc.CompanionWarp(hide + new Vector3(w.x, 0f, w.y));
            c.npc.CompanionFace(stone);
            c.npc.Vitals.SetSitting(true);
            CompleteStep(s, StoryTables.Quest(StoryTables.WendzQuest), false);
            Log($"{s.Name}: Wendz pulls them aside at ({hide.x:F0},{hide.z:F0})");
            // Everything above is already done and saved: the scene only shows it. Once per character.
            if (Flag(s, "wz:scene") != null) { Hidden(false); return; }
            SetFlag(s, "wz:scene", "1");
            r.nextBeat = Time.time + 120f;   // the dead stay down until the scene is over (Hidden sets it again)
            PlayScene(s, Cutscenes.RaidScene.Id, 37f, Hidden);

            void Hidden(bool played)
            {
                if (!played) Tell(s, "A hand closes on your collar and hauls you sideways into the brush, hard enough to knock the wind out of you. A woman's voice, right at your ear: \"Down! Stay down. They'll see you.\"", ChatKind.Story);
                r.watched = played;
                r.nextBeat = Time.time + 9f;
                c.nextDialog = Time.time + 60f;
                if (c.npc != null) WendzOpen(s, c);
            }
        }

        /// <summary>She is your companion before you have answered her: keep her with you until you do.</summary>
        void MeetStep(Session s)
        {
            Companion c = CompanionOf(s, WendzKey);
            string st = CompanionState(s, WendzKey);
            if (st == "waiting" || st == "with") return;   // turned down: she waits at your stone (the companion system)
            if (c == null || (c.npc == null && Time.time >= c.respawnAt))
            {
                SetFlag(s, "comp:" + WendzKey, "met");
                c = SpawnCompanion(s, WendzKey, s.Player.transform.position, 4f);
                if (c != null) c.nextDialog = Time.time + 3f;
            }
        }

        // ---- Talking to Wendz ----

        bool CompanionStoryOpen(Session s, Companion c, string state)
        {
            if (c.key != WendzKey) return false;
            int step = StepOf(s, StoryTables.WendzQuest);
            if (step == 1) { WendzOpen(s, c); return true; }
            if (state != "with" || c.waiting) return false;
            string line = step switch
            {
                2 => "Wendz keeps her voice low. \"East to the Ford, over the bridge, then along the river. Their gate's at the end of it. I'll go first.\"",
                3 => "\"The house is behind the hedges, and the hedges are a maze. I don't know the way through any more than you do. You pick, I'll watch our backs. Don't stop to stare at anything.\"",
                4 => "Wendz is breathing hard. \"Down, and down again. Somewhere there's a door that talks. I've heard the Librarian has its words on a list.\"",
                5 => "\"She's down here. I can feel it, like the air before a storm.\" She glances at you. \"Ezra can look like anyone. Or anything. Don't trust anything that looks harmless.\"",
                6 => "Wendz watches the woman on the floor without blinking. \"Make her talk. Whatever she was looking for up there, I want to know what it was.\"",
                _ => QuestDone(s, StoryTables.WendzQuest)
                    ? "Wendz checks the edge of her sword with her thumb. \"So that was Ezra. I thought there'd be more to her.\" She looks up the river, toward the Plains. \"With her down, Greg's going to get ideas. He's been waiting for this.\""
                    : CompanionLine(c.key, "with"),
            };
            var options = new List<(string, string)>();
            if (QuestDone(s, StoryTables.WendzQuest) && Flag(s, "wz:knew") == null) options.Add(("wz:knew", "What do you make of what she said?"));
            if (Flag(s, "note:read") != null && Flag(s, "wz:captain") == null) options.Add(("wz:captain", "Do you know of a captain?"));
            if (Flag(s, "wz:greg") == null) options.Add(("wz:greg", "Is anyone else like the Reborn?"));
            options.Add(($"comp:{c.key}:gear", "What are you carrying?"));
            options.Add(($"comp:{c.key}:kick", "Wait for me at my stone."));
            options.Add(("bye", "Let's keep moving."));
            NpcDialog(s, c.npc, line, options.ToArray());
            return true;
        }

        static readonly (string topic, string label, string after)[] WendzTopics =
        {
            ("what", "What's happening down there?", null),
            ("reborn", "Who are they?", null),
            ("notes", "What is that tall one reading?", "what"),
            ("ezra", "Who leads them?", "reborn"),
            ("greg", "Is anyone else like the Reborn?", "reborn"),
        };

        void WendzOpen(Session s, Companion c)
        {
            bool first = Flag(s, "wz:met") == null;
            SetFlag(s, "wz:met", "1");
            string text = first
                ? "A woman is crouched beside you in the brush, a sword across her knees, her hand still fisted in your collar. About your age here, a fighter by the scars on her knuckles. She lets go. \"Don't. Don't go down there. That's Reborn, six of them, and you're one.\" She peers through the leaves toward the stone. \"I'm Wendz. I've been following this lot since the Ford.\""
                : CompanionState(s, WendzKey) == "waiting"
                    ? "Wendz is waiting by your stone, sword across her knees. \"Changed your mind? Good. They're still out there, and she's still under that house.\""
                    : "Wendz keeps low, watching the stone through the leaves. \"Quietly.\"";
            NpcDialog(s, c.npc, text, WendzOptions(s));
        }

        (string, string)[] WendzOptions(Session s)
        {
            var fresh = new List<(string, string)>();
            var asked = new List<(string, string)>();
            foreach (var (topic, label, after) in WendzTopics)
            {
                if (after != null && Flag(s, "wz:" + after) == null) continue;
                (Flag(s, "wz:" + topic) == null ? fresh : asked).Add(("wz:" + topic, label));
            }
            fresh.Add(("wz:stop", "We can't just watch this."));
            fresh.AddRange(asked);
            return fresh.ToArray();
        }

        bool CompanionStoryChoice(Session s, Companion c, string option)
        {
            if (c.key != WendzKey || !option.StartsWith("wz:")) return false;
            Npc n = c.npc;
            string topic = option.Substring(3);
            bool scene = StepOf(s, StoryTables.WendzQuest) == 1;
            if (topic != "go" && topic != "later" && topic != "stop") SetFlag(s, "wz:" + topic, "1");
            switch (topic)
            {
                case "what":
                    NpcDialog(s, n, "\"Watch.\" She points with two fingers. \"They come at dawn, sometimes, when there's a lot of new ones. They kill whoever's come up out of the water, and then they wait. Your stone brings you back. It brings everyone back. And when the dead wake up again, they're waiting for them.\" Her jaw works. \"Over and over, till they've had what they came for.\"", WendzOptions(s));
                    return true;
                case "reborn":
                    NpcDialog(s, n, "\"Reborn. The R-Cult, Ruth calls them. Purple robes, red eyes in the dark. They've got the whole far bank past the Ford: an iron gate, a maze, and one great stone house with iron growing up through it. Nobody saw it built. Skeletons that walk.\" She spits. \"They think dying's a door and they've got the key. Maybe they do. I've seen one of them raise a man I'd just killed, before he'd even hit the ground.\"", WendzOptions(s));
                    return true;
                case "notes":
                    NpcDialog(s, n, "\"Notes. Everybody wakes with one. You did too, didn't you? Sealed, your name on the outside.\" She doesn't look away from the stone. \"She's reading them. Every single one, everyone who comes up out of that water. Like she's looking for one in particular.\" A pause. \"What did yours say?\"",
                        ("wz:mine", Flag(s, "note:read") != null ? "Mine said I'm different. Special." : "I haven't read mine."), ("wz:secret", "That's my business."));
                    return true;
                case "mine":
                    NpcDialog(s, n, Flag(s, "note:read") != null
                        ? "Wendz looks at you properly for the first time. \"So did mine. So does everyone's, I think. 'You're special.'\" She almost laughs. \"Then why's she still looking?\" She turns back to the stone. \"Keep yours close. And keep your head down.\""
                        : "\"Then don't. Not here.\" She glances at the tall figure going from body to body. \"Whatever it says, she wants it. That's reason enough to keep it to yourself.\"", WendzOptions(s));
                    return true;
                case "secret":
                    NpcDialog(s, n, "\"Fair.\" She nods slowly. \"Keep it that way. Whatever's in it, she wants it.\"", WendzOptions(s));
                    return true;
                case "captain":
                    NpcDialog(s, n, "\"Captain of what?\" She looks at the river, then at you. \"There's nothing on this water bigger than a raft. You'd need something to be captain of.\" She thinks about it. \"If somebody told you there was one, I'd want to know who told them. Try whoever reads other people's post.\"",
                        scene ? WendzOptions(s) : new[] { ("back", "Back."), ("bye", "Let's keep moving.") });
                    AskedAboutCaptain(s);
                    return true;
                case "knew":
                    NpcDialog(s, n, "Wendz takes a while to answer. \"She knew your name. She knew how you died. She knew what was in your pocket.\" She turns the sword over. \"I've killed people on this river, and I've been killed by them, and that's the first time I've been frightened of somebody sitting down.\" She shakes it off. \"She was looking for one note. We stopped her reading. We didn't stop whoever's writing them. And they come down the river from somewhere.\"",
                        ("back", "Back."), ("bye", "Let's keep moving."));
                    return true;
                case "ezra":
                    NpcDialog(s, n, "\"Ezra. One of the first ever to wake on the bank, so they say.\" She lowers her voice even more. \"Nobody can tell you what she looks like. Ask three people who've seen her and you get three different women. One swore it was a man.\" She nods at the tall one. \"That could be her. Could be anyone.\" She pulls a stick of charcoal from her belt. \"But I know where she sleeps. Under that house of theirs, at the very bottom. I've heard it from three people who don't know each other.\"", WendzOptions(s));
                    return true;
                case "greg":
                    NpcDialog(s, n, "\"Greg.\" She says it like a bad taste. \"Up on the Plains, on that rock past Watch Hill. Him and his bandits. They say the same words when they fight, every one of them, like they learned it off a page. And they eat well. Tinned meat. Coffee. Real coffee, on a river with no beans.\" She shakes her head. \"Somebody's feeding Greg. It isn't the river.\"",
                        scene ? WendzOptions(s) : new[] { ("back", "Back."), ("bye", "Let's keep moving.") });
                    return true;
                case "stop":
                    NpcDialog(s, n, "\"No. We can't.\" She grips your arm. \"Not here, though. Not six of them in the open. But all of this is her: the raids, the dead, the notes. Cut off the head.\" She marks your map with the charcoal: the house on the far bank. \"Ezra. We go and find her, and we make her stop. I'll take you. I know the way to the Ford and over, and I know their gate.\"",
                        ("wz:go", "Lead the way."), ("wz:later", "Not yet."));
                    return true;
                case "go":
                {
                    n.Vitals.SetSitting(false);
                    CompanionJoins(s, c);
                    QuestDef q = StoryTables.Quest(StoryTables.WendzQuest);
                    if (StepOf(s, q.id) == 1) CompleteStep(s, q, false);
                    Toast(s, "Wendz marked Ezra on your map (M)");
                    NpcDialog(s, n, "\"Good.\" She is up in a crouch, already moving. \"Stay low till we're past them. Then we run.\" Down at the stone the tall one straightens and looks east, and all the robed ones turn the same way at once, as if somebody called them.", ("bye", "Go."));
                    EndRaid(s, false);
                    return true;
                }
                case "later":
                    n.Vitals.SetSitting(false);
                    DismissCompanion(c, "waiting", "\"Not yet? People keep dying down there while we wait.\" She lets go of your arm. \"I'll be at your stone. Don't make me wait long.\"");
                    EndRaid(s, false);
                    return true;
            }
            return true;
        }

        // ---- Leading ----

        /// <summary>Where Wendz is taking you now, or null (then she just follows).</summary>
        Vector3? CompanionLeadPoint(Companion c)
        {
            if (c.key != WendzKey) return null;
            Session s = c.leader;
            int step = StepOf(s, StoryTables.WendzQuest);
            Vector3 lp = s.Player.transform.position;
            DungeonLayout.Floor floor = DungeonLayout.FloorAt(lp);
            switch (step)
            {
                case 2: return floor == null ? MarkerAt("curio_reborn_gate") : null;
                // In the maze she follows: finding the way is yours (Bruce 12-23).
                case 3: return floor == null && !EstateLayout.BeforeYard(lp) ? MarkerAt(DungeonLayout.HillLanding) : null;
                case 4:
                    if (floor == null && EstateLayout.BeforeYard(lp)) return null;
                    if (floor == null) return MarkerAt(DungeonLayout.HillLanding) is Vector3 hill && Flat(hill - lp) > 6f ? hill : (Vector3?)null;
                    return HouseLead(s, floor);
                case 5:
                {
                    if (!DungeonLayout.InDeep(lp) || !(MarkerAt(DungeonLayout.CatSpot) is Vector3 cat)) return null;
                    Vector3 from = DungeonLayout.In("way") - cat; from.y = 0f;
                    return cat + from.normalized * 10f;
                }
            }
            return null;
        }

        /// <summary>The next part of the way through the house: up to the Librarian's words and the clock warden's key, down
        /// the hatch, in at the hearth, and as far as the still water. Which boards hold is yours to see.</summary>
        Vector3? HouseLead(Session s, DungeonLayout.Floor floor)
        {
            bool words = HasLabWords(s), key = Flag(s, "estate:" + EstateState.Key) != null;
            Vector3 lp = s.Player.transform.position;
            switch (floor.index)
            {
                case DungeonLayout.Ground: return Interactables.Find(words && key ? "stairs:hearth" : "stairs:up_hall")?.Position;
                case DungeonLayout.Upper: return Interactables.Find("stairs:up_back")?.Position;
                case DungeonLayout.Top:
                    if (words && key) return Interactables.Find("stairs:hatch")?.Position;
                    Npc boss = Npc.All.FirstOrDefault(x => x != null && x.Vitals != null && !x.Vitals.Dead.Value && (words ? x.NameOverride.Value == DungeonLayout.ClockWarden : x.DefId.Value == LibrarianId));
                    return boss != null ? boss.transform.position : (Vector3?)null;
                default:
                    string room = DungeonLayout.RoomAt(lp)?.id;
                    if (room == "water" || room == "way" || room == "ezra") return null;
                    if (room == "neck" && Flat(DungeonLayout.Spot("word_in") - lp) < 5f) return null;
                    return Talker.Find(DungeonLayout.LabDoor)?.transform.position;
            }
        }

        static Vector3? MarkerAt(string id) => WorldMarker.Find(id) is WorldMarker m ? m.transform.position : (Vector3?)null;

        /// <summary>What Wendz says as each part of the way starts (once each): the Greg hints ride on these.</summary>
        void WendzRemarks(Session s, int step)
        {
            if (!int.TryParse(Flag(s, "wz:said"), out int said)) said = 1;
            if (step <= said || CompanionState(s, WendzKey) != "with" || CompanionOf(s, WendzKey)?.npc == null) return;
            SetFlag(s, "wz:said", step.ToString());
            string line = step switch
            {
                3 => "Wendz stops by the gate, beside a stack of crates under a tarp, and lifts one corner. Tins. Rows of tins with no labels, and a sack that smells, impossibly, of coffee. \"That's Greg's. Same as his bandits eat.\" She lets the tarp fall. \"So he trades with them. Or pays them. Either way, they know each other.\"",
                4 => "On the porch Wendz looks back at the hedges, then up at the clock, which says the same time it said from the river. The door opens on a stair going down. \"The bottom. That's what they said.\" She takes a breath. \"After you. No, wait. Me first.\"",
                5 => "Wendz stops at the foot of the last stair and listens. Nothing. Water dripping. \"She's here,\" she whispers. \"Whatever she looks like, don't trust it.\"",
                6 => "Wendz lowers her sword slowly. \"That's her? That's Ezra?\" She doesn't sound sure. \"Ask her. Ask her what she wanted with the notes.\"",
                7 => "Wendz is quiet the whole way back to the stairs. At the bottom step she says, \"Greg's going to hear about this. Everyone's going to hear. Somebody always fills a hole like that.\"",
                _ => null,
            };
            if (line != null) Tell(s, line, ChatKind.Story);
        }

        /// <summary>After the raid: the notes the tall one dropped in the shallows.</summary>
        void NotesInTheShallows(Session s)
        {
            if (Flag(s, "wz:shallows") != null || StepOf(s, StoryTables.WendzQuest) < 2 && !QuestDone(s, StoryTables.WendzQuest)) return;
            if (raids.ContainsKey(s) || Flat(WakingStone() - s.Player.transform.position) > 20f) return;
            SetFlag(s, "wz:shallows", "1");   // not wz:notes: that is asking Wendz about them
            Tell(s, "Sodden paper turns in the shallows by the stone: the notes the tall one dropped. Most have run to grey. A few you can still read. \"Stay by the water.\" \"The woman by the fire will help you.\" \"Find the source of the river.\" \"You are different. You are special.\" Every one in a different hand, and none of them is yours.", ChatKind.Story);
            AddWrong(s, "notes", "The notes in the shallows", "the Waking Stone", "Every new arrival's note is different, and the Reborn read them all and threw them away. Whatever they want is one note.");
            SendState(s);
        }

        // ---- Things that were wrong (log entries the story adds by name) ----

        /// <summary>A "Things that were wrong" entry by name (flag slip:x:&lt;id&gt; = title|where|text). Counts toward suspicion.</summary>
        /// <param name="quiet">Say nothing yet: the caller tells it when its scene is over.</param>
        void AddWrong(Session s, string id, string title, string where, string text, bool quiet = false)
        {
            if (Flag(s, "slip:x:" + id) != null) return;
            SetFlag(s, "slip:x:" + id, $"{title}|{where}|{text}");
            if (!quiet) Tell(s, $"Noted in your Discovery Log: {text}", ChatKind.Slip);
        }

        void FillViewWrong(Session s, PlayerView v)
        {
            foreach (var kv in s.Character.Flags.Where(k => k.Key.StartsWith("slip:x:")).OrderBy(k => k.Key))
            {
                string[] parts = kv.Value.Split('|');
                if (parts.Length < 3) continue;
                v.log.Add(new PlayerView.LogEntry { id = kv.Key, kind = "slip", title = parts[0], source = parts[1], text = parts[2], done = true });
            }
        }

        // ---- Ezra, caught (GameServer.Dungeon.cs calls these) ----

        void WendzOnEzraCaught(Session s)
        {
            QuestDef q = StoryTables.Quest(StoryTables.WendzQuest);
            if (StepOf(s, q.id) == 5) CompleteStep(s, q, false);
        }

        /// <summary>The first thing Ezra says to you once she's caught: your name, and Mom's snack.</summary>
        string EzraGreeting(Session s)
        {
            if (Flag(s, "ezra:greeted") != null) return null;
            SetFlag(s, "ezra:greeted", "1");
            string snack = s.Character.Era == "stone_age" ? "nut cake" : "cookie";
            string about = Flag(s, "snack:eaten") != null
                ? $"\"Hello, {s.Name}.\" Nobody has said your name down here. \"Was the {snack} still warm? I always worry about that part.\""
                : $"\"Hello, {s.Name}.\" Nobody has said your name down here. \"You never ate the {snack}. It's still warm, you know. It will be warm for as long as you carry it.\"";
            AddWrong(s, "ezra_snack", "Ezra", "the deep room", "Ezra knew my name, and she knew about Mom's " + snack + ".");
            return about + "\n\n";
        }

        static string EraDeath(Session s) => s.Character.Era == "stone_age"
            ? "\"The ice on the big river. You heard it go before you felt it. You still look down at your feet before you take a step, don't you?\""
            : "\"A mountain road, going dark. You looked down at the thing you were building, and it worked, it finally worked, and when you looked up the road was gone. You still flinch at a bright light.\"";

        /// <summary>Ezra's extra answers once caught. True if it was one of them.</summary>
        bool EzraStoryChoice(Session s, Npc n, string option)
        {
            switch (option)
            {
                case "ezra:stone":
                {
                    bool read = Flag(s, "note:read") != null;
                    NpcDialog(s, n, "\"Looking.\" She draws her knees up. \"Every one of you comes up out of that water with a note, and every note is written for one reader. I read them. All of them. I have been reading them since before there was a camp on that shore.\" Her eyes come to you and stay there. " +
                        (read ? "\"Yours said captain, didn't it. 'He should be waiting for you.'\" Something like pity crosses her face. \"He isn't. He never waits. He's very bad at it.\""
                              : "\"Yours is still sealed. You haven't even read it.\" She smiles at that. \"It says captain. Go on, look. I'll wait.\""),
                        ("ezra:captain", "Who is the captain?"), ("ezra:died", "How do you know any of this?"), ("ezra:greg", "What about Greg?"), ("back", "Back"));
                    AddWrong(s, "ezra_note", "Ezra", "the deep room", "Ezra knew the words of my note before I told her.");
                    QuestDef q = StoryTables.Quest(StoryTables.WendzQuest);
                    if (StepOf(s, q.id) == 6) CompleteStep(s, q, false);
                    return true;
                }
                case "ezra:captain":
                    NpcDialog(s, n, "\"Somebody who should have been here by now.\" For the first time she looks away from you, at the wall, in the direction the river comes from. \"Go up the river if you want to be disappointed in person. All the way up, to where it starts. Everything on this shore came down that water: the notes, the biscuits, you.\" A small shrug. \"You'll have to get past Greg. He thinks it starts with him.\"",
                        ("ezra:died", "How do you know any of this?"), ("ezra:greg", "What about Greg?"), ("back", "Back"));
                    EzraOnTheCaptain(s);
                    return true;
                case "ezra:died":
                    NpcDialog(s, n, "\"I know how you got here.\" " + EraDeath(s) + " She says it gently, the way you'd tell someone their shoe is untied. \"I know how all of you got here. It's the first thing I read.\"",
                        ("ezra:greg", "What about Greg?"), ("back", "Back"));
                    AddWrong(s, "ezra_death", "Ezra", "the deep room", "Ezra knew how I died.");
                    return true;
                case "ezra:greg":
                    NpcDialog(s, n, "\"Greg.\" She laughs, one short breath through her nose. \"Tinned meat. Coffee. Knives with a maker's stamp, on a river with no forges and no factories. He thinks he earned them. Ask him who leaves them for him. Ask him what he gives back.\" She tilts her head. \"And enjoy his bridge while it's there.\"",
                        ("ezra:died", "How do you know any of this?"), ("back", "Back"));
                    AddWrong(s, "ezra_greg", "Ezra", "the Basement", "Ezra knows where Greg's stores come from, and she talked about his bridge as if it won't be there long.");
                    return true;
            }
            return false;
        }

        // ---- Beat 2: Mom's snack ----

        string SnackId(Session s) => s.Character.Era == "stone_age" ? "honey_nut_cake" : "warm_cookie";

        void GiveSnack(Session s)
        {
            if (Flag(s, "snack") != null || data.Item(SnackId(s)) == null) return;
            SetFlag(s, "snack", "1");
            AddItem(s, SnackId(s), 1, false);
        }

        /// <summary>Characters who took the kit before the snack existed find it at their next touch of a stone.</summary>
        bool GiveLateSnack(Session s, Monolith m)
        {
            if (Flag(s, "kit") == null || Flag(s, "snack") != null || m.underground || data.Item(SnackId(s)) == null) return false;
            GiveSnack(s);
            string what = s.Character.Era == "stone_age" ? "a honeyed nut cake wrapped in a leaf" : "a chocolate chip cookie in a paper napkin";
            Tell(s, $"In the cylinder at the foot of {m.displayName}, where your kit was: {what}, still warm. You're sure it wasn't there before.", ChatKind.Story);
            SendState(s);
            return true;
        }

        bool EatSnack(Session s, ItemDef d, string slot)
        {
            if (!d.Edible || !slot.StartsWith("bag")) return false;
            ItemCount c = ItemsOf(s)[slot];
            if (c.count <= 1) ItemsOf(s).Remove(slot); else ItemsOf(s)[slot] = new ItemCount(c.item, c.count - 1);
            SetFlag(s, "snack:eaten", "1");
            Tell(s, d.id == "honey_nut_cake"
                ? "You unwrap the leaf and eat the cake slowly. Honey, toasted nuts, the burnt edge she always left on. It's still warm."
                : "You eat the cookie in three bites. Brown sugar, the chips still soft, a little too much salt the way she always did it. It's still warm.", ChatKind.Loot);
            Toast(s, "...It's identical to Mom's. How?");
            AddWrong(s, "snack", d.id == "honey_nut_cake" ? "Mom's nut cake" : "Mom's cookie", "the welcome kit", "Someone knows what my mother baked.");
            Log($"{s.Name} eats {d.id}");
            SendState(s);
            return true;
        }

        // ---- Ruth, after the raid ----

        void RuthStoryOptions(Session s, List<(string, string)> options)
        {
            if (StepOf(s, StoryTables.WendzQuest) >= 2 || QuestDone(s, StoryTables.WendzQuest))
                options.Insert(0, ("ruth:raid", Flag(s, "ruth:raid") == null ? "Where were you when the Reborn came?" : "The raid again..."));
        }

        bool RuthStoryChoice(Session s, Talker t, string option)
        {
            if (option != "ruth:raid") return false;
            SetFlag(s, "ruth:raid", "1");
            Say(s, t, "Ruth doesn't look up from the fire. \"In the hut, love. With the door shut.\" She turns a stick in the coals. \"They don't come in. They never have. Not once, in all the times.\" She says it as if it should comfort you. Then, quieter: \"They always put the notes back in the water. I fish them out, after, when I can. Nobody should have to lose that twice.\"");
            AddWrong(s, "ruth_raid", "Ruth", "the Waking Stone", "The Reborn kill everyone at the Waking Stone, and they have never once gone into Ruth's hut.");
            SendState(s);
            return true;
        }

        // ---- Dev ----

        /// <summary>Dev: /wendz [step n | reset | raid]: jump the story about for tests.</summary>
        bool WendzCommand(Session s, string cmd, string[] p)
        {
            if (cmd != "wendz" || !devMode) return false;
            string what = p.Length > 1 ? p[1] : "";
            if (what == "reset")
            {
                EndRaid(s, true);
                if (CompanionOf(s, WendzKey) is Companion old) { if (old.npc != null) old.npc.Despawn(); companions.Remove(old); }
                foreach (string k in s.Character.Flags.Keys.Where(k => k.StartsWith("wz:") || k == "comp:w" || k == "comp:w:gear" || k == "bridge:open" || k.EndsWith(":" + StoryTables.AfterEzra) || k == "q:" + StoryTables.WendzQuest || k == "ezra:greeted" || k.StartsWith("slip:x:ezra")).ToList())
                    s.Character.Flags.Remove(k);
                Tell(s, "Wendz's story reset.");
            }
            else if (what == "step" && p.Length > 2 && int.TryParse(p[2], out int n))
            {
                if (!QuestKnown(s, StoryTables.WendzQuest)) StartQuest(s, StoryTables.WendzQuest, true);
                if (n >= 2) EndRaid(s, true);   // a jump past the meeting: no raid, and any Wendz already up is the one who comes along
                SetFlag(s, "q:" + StoryTables.WendzQuest, n.ToString());
                if (n >= 2) { SetFlag(s, "comp:" + WendzKey, "with"); SetFlag(s, "wz:said", n.ToString()); }
                Tell(s, $"Stop Ezra: step {n + 1}.");
                SendState(s);
            }
            else if (what == "open") { SetFlag(s, "bridge:open", "1"); Tell(s, "The bridges are open."); SendState(s); }
            else Tell(s, $"/wendz step n | reset | open. Now: q={Flag(s, "q:" + StoryTables.WendzQuest)} comp:w={CompanionState(s, WendzKey)} raid={raids.ContainsKey(s)}");
            Log($"wendz {s.Name}: q={Flag(s, "q:" + StoryTables.WendzQuest)} comp={CompanionState(s, WendzKey)} raid={raids.ContainsKey(s)}");
            return true;
        }
    }
}
