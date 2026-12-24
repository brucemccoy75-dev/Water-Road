using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 7, the story layer: the Earth-death intro, clue flash rolls, Memory Threads and
    /// the "Where Are We?" line, the Discovery Log, Echoes, curious objects and the NPCs who slip.
    ///
    /// Everything is kept in the character's flags: q:id = current step (or "done"), qc:id = count on
    /// that step, qn:id = the order it was started, flash:id, echo:id, slip:n.
    /// </summary>
    public sealed partial class GameServer
    {
        float nextStoryTick, nextShout;

        // ---- Flags ----

        static string Flag(Session s, string key) => s.Character.Flags.TryGetValue(key, out string v) ? v : null;
        static void SetFlag(Session s, string key, string value)
        {
            if (value == null) s.Character.Flags.Remove(key);
            else s.Character.Flags[key] = value;
        }

        static bool QuestDone(Session s, string id) => Flag(s, "q:" + id) == "done";
        static bool QuestActive(Session s, string id) => int.TryParse(Flag(s, "q:" + id), out _);
        static bool QuestKnown(Session s, string id) => Flag(s, "q:" + id) != null;
        static int StepOf(Session s, string id) => int.TryParse(Flag(s, "q:" + id), out int n) ? n : -1;
        static int CountOn(Session s, string id) => int.TryParse(Flag(s, "qc:" + id), out int n) ? n : 0;
        bool EchoKnown(Session s, string id) => Flag(s, "echo:" + id) != null;
        static int Suspicion(Session s) => s.Character.Flags.Keys.Count(k => k.StartsWith("slip:"));

        IEnumerable<(QuestDef q, QuestStep step)> ActiveSteps(Session s)
        {
            foreach (QuestDef q in StoryTables.Quests)
            {
                int i = StepOf(s, q.id);
                if (i >= 0 && i < q.steps.Length) yield return (q, q.steps[i]);
            }
        }

        // ---- Quests ----

        public bool StartQuest(Session s, string id, bool quiet = false)
        {
            QuestDef q = StoryTables.Quest(id);
            if (q == null || QuestKnown(s, id)) return false;
            if (q.era != null && q.era != s.Character.Era) return false;
            int order = s.Character.Flags.Keys.Count(k => k.StartsWith("qn:")) + 1;
            SetFlag(s, "q:" + id, "0");
            SetFlag(s, "qn:" + id, order.ToString());
            SetFlag(s, "qc:" + id, null);
            if (id == StoryTables.Line) SetFlag(s, LineVersion, "2");
            Log($"{s.Name} starts quest {id}");
            if (!quiet) Tell(s, $"New in your Discovery Log: {q.title}{(q.title.EndsWith("?") ? "" : ".")} {q.steps[0].text}", ChatKind.Story);
            CheckPassiveSteps(s);
            SendState(s);
            return true;
        }

        /// <summary>The current step of quest id is done: move on, and the same step for groupmates on it.</summary>
        void CompleteStep(Session s, QuestDef q, bool group = true)
        {
            int i = StepOf(s, q.id);
            if (i < 0) return;
            QuestStep step = q.steps[i];
            if (group)
                foreach (Session m in GroupOf(s))
                    if (m != s && m.Player != null && StepOf(m, q.id) == i
                        && (m.Player.transform.position - s.Player.transform.position).sqrMagnitude < 100f * 100f
                        && step.kind != StepKind.Collect && step.kind != StepKind.Bring)
                    {
                        Tell(m, $"{s.Name} finds it for the group.", ChatKind.Story);
                        CompleteStep(m, q, false);
                    }
            if (!string.IsNullOrEmpty(step.say) && step.kind != StepKind.Talk) Tell(s, step.say, ChatKind.Story);
            SetFlag(s, "qc:" + q.id, null);
            OnStepDone(s, q, step);
            int next = NextStep(s, q, i + 1);
            if (next < q.steps.Length)
            {
                SetFlag(s, "q:" + q.id, next.ToString());
                Log($"{s.Name} quest {q.id} step {next + 1}/{q.steps.Length}{(q.steps[next].id != null ? " (" + q.steps[next].id + ")" : "")}");
                Tell(s, $"{q.title}: {q.steps[next].text}", ChatKind.Story);
                OnStepEntered(s, q, q.steps[next]);
                CheckPassiveSteps(s);
            }
            else FinishQuest(s, q);
            SendState(s);
        }

        void FinishQuest(Session s, QuestDef q)
        {
            SetFlag(s, "q:" + q.id, "done");
            Log($"{s.Name} finishes quest {q.id}");
            Tell(s, $"Thread complete: {q.title}.", ChatKind.Story);
            if (q.xp > 0) AddXp(s, q.xp * Mathf.Max(1, s.Character.Level / 2), "quest");
            if (!string.IsNullOrEmpty(q.rewardItem)) AddItem(s, q.rewardItem, 1, keep: true);
            if (!string.IsNullOrEmpty(q.lore)) Tell(s, "Discovery Log: " + q.lore, ChatKind.Story);
            if (!string.IsNullOrEmpty(q.echo)) LearnEcho(s, q.echo);
            if (!string.IsNullOrEmpty(q.next)) StartQuest(s, q.next);
            OnQuestFinished(s, q);
            CheckPassiveSteps(s);
            db.SaveCharacter(s.Character);
        }

        partial void OnQuestFinished(Session s, QuestDef q);

        void LearnEcho(Session s, string id)
        {
            AbilityDef d = data.Ability(id);
            if (d == null || EchoKnown(s, id)) return;
            SetFlag(s, "echo:" + id, "1");
            Tell(s, $"Something wakes in your blood. You have learned an Echo: {d.displayName}. {d.description}", ChatKind.Story);
            Log($"{s.Name} learns echo {id}");
            EnsureHotbar(s);
            SendState(s);
        }

        /// <summary>Steps that can be checked at any moment: carrying items, the three threads.</summary>
        void CheckPassiveSteps(Session s)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                bool advanced = false;
                foreach (var (q, step) in ActiveSteps(s).ToList())
                {
                    if (step.kind == StepKind.Collect && CountItem(s, step.item) >= step.count)
                    {
                        if (step.take) RemoveItem(s, step.item, step.count);
                        CompleteStep(s, q, false);
                        advanced = true;
                    }
                    else if (step.kind == StepKind.Bind && string.IsNullOrEmpty(step.target) && Flag(s, "kit") != null)
                    {
                        // Took the kit before Ruth sent you for it: that step is done already.
                        CompleteStep(s, q, false);
                        advanced = true;
                    }
                    else if (step.kind == StepKind.Threads && StoryTables.Threads.All(t => QuestDone(s, t)))
                    {
                        CompleteStep(s, q, false);
                        advanced = true;
                    }
                }
                if (!advanced) return;
            }
        }

        /// <summary>Once a second: places reached, things seen.</summary>
        void StoryTick()
        {
            if (Time.time < nextStoryTick) return;
            nextStoryTick = Time.time + 1f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals.Dead.Value) continue;
                Vector3 p = s.Player.transform.position;
                foreach (var (q, step) in ActiveSteps(s).ToList())
                {
                    switch (step.kind)
                    {
                        case StepKind.Go:
                            if (AtPlace(step.target, p)) CompleteStep(s, q);
                            break;
                        case StepKind.Bring:
                            if (AtPlace(step.target, p) && CountItem(s, step.item) >= step.count)
                            {
                                RemoveItem(s, step.item, step.count);
                                CompleteStep(s, q, false);
                            }
                            break;
                        case StepKind.Sight:
                            if (AtPlace(step.target, p) && (s.Effects.Has(EffectIds.Sight) || Placed.InLampLight(p))) CompleteStep(s, q);
                            break;
                    }
                }
            }
            ShoutTick();
            TutorialTick();
        }

        /// <summary>A marker or a monolith; the monolith counts within its safe zone.</summary>
        static bool AtPlace(string id, Vector3 p)
        {
            WorldMarker m = WorldMarker.Find(id);
            if (m != null) return Flat(m.transform.position - p) < m.radius;
            Monolith mono = Monolith.Find(id);
            return mono != null && Flat(mono.transform.position - p) < 8f;
        }


        void StoryOnBound(Session s, Monolith m, bool first)
        {
            foreach (var (q, step) in ActiveSteps(s).ToList())
                if (step.kind == StepKind.Bind && (string.IsNullOrEmpty(step.target) || step.target == m.id))
                    CompleteStep(s, q);
        }

        void OnGotItem(Session s, string item, int count)
        {
            ItemDef d = data.Item(item);
            if (d != null && d.kind == ItemKind.Curious && !string.IsNullOrEmpty(d.startsQuest) && !QuestKnown(s, d.startsQuest))
                Tell(s, $"The {d.displayName.ToLower()} is strange. Examine it (I, then Examine).", ChatKind.Story);
            CheckPassiveSteps(s);
        }

        void ExamineItem(Session s, ItemDef d)
        {
            if (UseKitItem(s, d)) return;
            Tell(s, d.description, ChatKind.Story);
            if (!string.IsNullOrEmpty(d.startsQuest)) StartQuest(s, d.startsQuest);
        }

        void StoryOnKill(Session owner, List<Session> members, Npc npc)
        {
            string enemy = npc.Def != null ? npc.Def.id : null;
            foreach (Session m in members)
            {
                foreach (var (q, step) in ActiveSteps(m).ToList())
                {
                    if (step.kind == StepKind.Event && step.id == "hunt") { HuntKill(m, q, enemy); continue; }
                    if (step.kind != StepKind.Kill || step.target != enemy) continue;
                    int n = CountOn(m, q.id) + 1;
                    if (n >= step.count) CompleteStep(m, q, false);
                    else
                    {
                        SetFlag(m, "qc:" + q.id, n.ToString());
                        Tell(m, $"{q.title}: {n}/{step.count}.", ChatKind.Story);
                        SendState(m);
                    }
                }
                // The scorched shard: the Den Mother always has one for anyone who hasn't found it.
                if (npc.NameOverride.Value == "the Den Mother" && !QuestKnown(m, "shard") && CountItem(m, "scorched_shard") == 0)
                {
                    Tell(m, "In the Den Mother's bedding, something glints: a scorched shard.", ChatKind.Story);
                    AddItem(m, "scorched_shard", 1);
                }
            }
            TutorialOnKill(owner, npc);
            OnKillStoryMore(owner, members, npc);
        }

        partial void OnKillStoryMore(Session owner, List<Session> members, Npc npc);

        /// <summary>Gather nodes that hold a quest item give it once, to whoever needs it.</summary>
        bool StoryGatherBlocked(Session s, GatherNode node)
        {
            ItemDef d = data.Item(node.item);
            if (d == null || (d.kind != ItemKind.Curious && d.kind != ItemKind.Quest)) return false;
            if (CountItem(s, d.id) > 0 || (d.startsQuest != null && QuestKnown(s, d.startsQuest)))
            { Tell(s, "There's nothing more here for you."); return true; }
            return false;
        }

        // ---- Intro and waking ----

        public void IntroDone(PlayerActions a)
        {
            Session s = SessionOf(a);
            if (s == null || s.Character == null) return;
            if (!s.Character.IntroSeen) Log($"{s.Name} saw the intro");
            s.Character.IntroSeen = true;
            StartQuest(s, StoryTables.Line);
            db.SaveCharacter(s.Character);
            SendState(s);
            RuthWelcomeSoon(s, 1.4f);
        }

        partial void StoryOnSpawned(Session s)
        {
            // Characters made before the story existed, and anyone who closed the game mid-intro.
            MigrateLine(s);
            if (s.Character.IntroSeen) StartQuest(s, StoryTables.Line, true);
            if (s.Character.IntroSeen) { RuthWelcomeSoon(s, 2.5f); TutorialResume(s); }
        }

        // ---- Clue flashes ----

        (string, string) RollFlash(Session s, string zone)
        {
            string era = s.Character.Era;
            var pool = StoryTables.Flashes.Where(f => f.era == era && Flag(s, "flash:" + f.id) == null).ToList();
            if (pool.Count == 0) return (null, null);
            int tier = pool.Min(f => f.tier);
            FlashDef flash = pool.Where(f => f.tier == tier).OrderBy(f => System.Array.IndexOf(StoryTables.Flashes, f)).First();

            bool forced = Flag(s, "force_flash") != null;
            bool firstInBiome = !db.DiedIn(s.Character.Id, zone);
            bool pity = db.DeathsSinceFlash(s.Character.Id) >= 6;
            float chance = 0.10f + 0.01f * Mathf.Max(0, s.Pc.Effective().LUCK - 10);
            // One death in ten (a little more with LUCK); the pity rule guarantees one after six without.
            // A first death in a biome no longer guarantees one (playtest: three deaths, three flashes).
            bool hit = forced || pity || Random.value < chance;
            Log($"{s.Name} flash roll in {zone}: chance {chance:P0} first {firstInBiome} pity {pity} forced {forced} -> {(hit ? flash.id : "none")}");
            if (!hit) return (null, null);
            SetFlag(s, "force_flash", null);
            SetFlag(s, "flash:" + flash.id, "1");
            StartCoroutine(AfterFlash(s, flash));
            return (flash.title, flash.text);
        }

        IEnumerator AfterFlash(Session s, FlashDef flash)
        {
            yield return new WaitForSeconds(RespawnDelay + 0.5f);
            if (s.Player == null) yield break;
            Tell(s, $"You remember: {flash.title}.", ChatKind.Story);
            if (!StartQuest(s, flash.quest)) SendState(s);
        }

        // ---- Echoes ----

        void UseEcho(Session s, Combatant me, AbilityDef d, Combatant target)
        {
            int wis = s.Pc.Effective().WIS;
            switch (d.id)
            {
                case "recall":
                {
                    Monolith m = Monolith.Find(s.Character.BoundMonolith);
                    if (m == null) { Tell(s, "You aren't bound to any stone.", ChatKind.Combat); return; }
                    Teleport(s, m.RespawnPoint(), 0);
                    Tell(s, "The world folds. You are at " + m.displayName + ".", ChatKind.Combat);
                    break;
                }
                case "mend":
                {
                    float total = s.Vitals.MaxHealth.Value * d.magnitude * (1f + 0.04f * (wis - 10));
                    s.Effects.Add(EffectIds.Mend, total / d.duration, d.duration);
                    StartCoroutine(Mend(s, total, d.duration));
                    Tell(s, "You hum the three notes. Your wounds begin to close.", ChatKind.Combat);
                    break;
                }
                case "sight_of_makers":
                {
                    float seconds = d.duration * (1f + 0.05f * Mathf.Max(0, wis - 10));
                    s.Effects.Add(EffectIds.Sight, 1f, seconds);
                    Vector3 p = s.Player.transform.position;
                    var near = Object.FindObjectsByType<Glyph>(FindObjectsSortMode.None)
                        .Where(g => Flat(g.transform.position - p) < d.radius).ToList();
                    Tell(s, near.Count == 0 ? "The world sharpens. Nothing here is more than it seems. Here."
                        : $"The world sharpens. Lines of light where there were none: {string.Join(", ", near.Select(g => g.description).Distinct())}.", ChatKind.Story);
                    break;
                }
            }
        }

        IEnumerator Mend(Session s, float total, float seconds)
        {
            float perTick = total / seconds, carry = 0;
            for (float t = 0; t < seconds; t += 1f)
            {
                yield return new WaitForSeconds(1f);
                if (s.Player == null || s.Vitals.Dead.Value) yield break;
                carry += perTick;
                int n = Mathf.FloorToInt(carry);
                carry -= n;
                if (n > 0) s.Vitals.Heal(n);
            }
        }

        void OnLampPlaced(Session s, Vector3 at)
        {
            // The lamp "shows hidden things": Sight steps check Placed.InLampLight every second.
        }

        // ---- Talking: quest steps, the NPCs who start threads, slips ----

        string TalkGreeting(Session s, Talker t)
        {
            int sus = Suspicion(s);
            if (t.role == "Waking") return t.displayName + " stares past you. " + WakerLine(t, t.GetInstanceID() + (int)Time.time / 9);
            string people = PeopleGreeting(s, t);
            if (people != null) return people;
            switch (t.id)
            {
                case "elder":
                    return sus >= 3
                        ? "Oru grips your sleeve before you speak. \"You notice things. Good. Don't stop. They count the ones who notice, I think. Count them and... I don't know what.\""
                        : "Oru sits by the Edge's hearth, too close to it, and doesn't seem to feel the heat. \"Another one. Sit. The stones are humming tonight. They always are. Things that are born don't hum.\"";
                case "dana":
                    return sus >= 3
                        ? "Dana is drawing squares in the dirt, one inside another. \"You see it too. I can tell. Don't say it out loud near the stones.\""
                        : "Dana Whitfield is pacing a tight line by the watch post, her back to the grass. \"Look at the shadows. Look at the river. It's too clean. This is a simulation. I'm not crazy. I was an engineer.\"";
            }
            return null;
        }

        /// <summary>What each stranger says: their own era first, then what anybody might.</summary>
        static readonly Dictionary<string, string[]> OwnLines = new Dictionary<string, string[]>
        {
            ["waker1"] = new[] { "\"Where is this? Where's my car? I was in my car.\"" },
            ["waker2"] = new[] { "\"The ice broke. The ice broke and I went under and now it's warm.\"" },
            ["waker3"] = new[] { "\"Has anyone got signal? Anyone? Just one bar.\"" },
            ["waker4"] = new[] { "\"My spear. Where is my spear? Where are my people?\"" },
            ["waker5"] = new[] { "\"I died. I know I died. I watched the monitor go flat.\"" },
        };

        static readonly string[] AnyLines =
        {
            "\"Stop touching the stone! Something's wrong with the stone!\"",
            "\"The water's real. I keep checking. It's real.\"",
            "\"Follow the river, she said. To what? Who's at the end of it?\"",
        };

        static string WakerLine(Talker t, int pick)
        {
            string[] own = OwnLines.TryGetValue(t.id, out string[] mine) ? mine : System.Array.Empty<string>();
            int n = Mathf.Abs(pick) % (own.Length * 2 + AnyLines.Length);   // their own about as often as the rest
            return n < own.Length * 2 ? own[n / 2] : AnyLines[n - own.Length * 2];
        }

        void TalkOpenMore(Session s, Talker t, StringBuilder text, List<(string, string)> options)
        {
            foreach (var (q, step) in ActiveSteps(s))
                if (step.kind == StepKind.Talk && step.target == t.id)
                    options.Add(("q:" + q.id, step.ask ?? "About " + q.title));
            if (t.id == "elder" && !QuestKnown(s, "hum") && QuestKnown(s, "where_threads"))
                options.Add(("start:hum", "What do you mean, the stones hum?"));
            if (t.id == "dana" && !QuestKnown(s, "hum") && QuestKnown(s, "where_threads"))
                text.Append("\n\n\"The old man by the fire knows something. He won't say it plainly. Ask him about the hum.\"");
            if (t.id == "elder" && QuestActive(s, "where_threads") && !QuestKnown(s, "spiral"))
                text.Append("\n\n\"And you. When you die, and you will, listen to what you dream. The dead dream true here.\"");
            TrySlip(s, t, text);
        }

        bool TalkChoiceMore(Session s, Talker t, string option)
        {
            if (option.StartsWith("q:"))
            {
                QuestDef q = StoryTables.Quest(option.Substring(2));
                int i = q != null ? StepOf(s, q.id) : -1;
                if (i < 0 || q.steps[i].kind != StepKind.Talk || q.steps[i].target != t.id) return false;
                Say(s, t, q.steps[i].say);
                CompleteStep(s, q);
                return true;
            }
            if (option == "start:hum")
            {
                QuestDef hum = StoryTables.Quest("hum");
                Say(s, t, "\"Made things hum. Your machines hummed, didn't they? The stones hum. So: who made them?\" " + hum.steps[0].say);
                if (StartQuest(s, "hum", true)) CompleteStep(s, hum, false);
                return true;
            }
            return false;
        }

        /// <summary>Some of the people under the roles surface for a moment. Each one noticed is logged.</summary>
        void TrySlip(Session s, Talker t, StringBuilder text)
        {
            int sus = Suspicion(s);
            var candidates = StoryTables.Slips.Select((sl, i) => (sl, i))
                .Where(x => x.sl.talker == t.id && x.sl.minSuspicion <= sus && Flag(s, "slip:" + x.i) == null).ToList();
            if (candidates.Count == 0) return;
            bool plains = WorldLayout.BiomeAt(s.Player.transform.position) == "plains";
            float chance = 0.18f + 0.08f * sus + (plains ? 0.15f : 0f) + (Flag(s, "force_slip") != null ? 1f : 0f);
            if (Random.value >= chance) return;
            var (slip, index) = candidates[0];
            SetFlag(s, "force_slip", null);
            SetFlag(s, "slip:" + index, $"{t.displayName}|{PlaceName(s.Player.transform.position)}");
            text.Append("\n\n" + slip.line);
            Tell(s, $"Noted in your Discovery Log: something was wrong with {t.displayName}.", ChatKind.Slip);
            Log($"{s.Name} notices slip {index} ({t.id}); suspicion {Suspicion(s)}");
            SendState(s);
        }

        static string PlaceName(Vector3 p)
        {
            if (DungeonLayout.FloorAt(p) is DungeonLayout.Floor under) return (DungeonLayout.RoomAt(p)?.name ?? under.name) + " in the Reborn house";
            Monolith near = Monolith.All.Where(m => !m.underground).OrderBy(m => (m.transform.position - p).sqrMagnitude).FirstOrDefault();
            if (Flat(WorldLayoutVillage() - p) < 60f) return "the Edge";
            WorldMarker ford = WorldMarker.Find("ford_hamlet"), camp = WorldMarker.Find("camp_fire");
            if (ford != null && Flat(ford.transform.position - p) < 45f) return "the Ford";
            if (camp != null && Flat(camp.transform.position - p) < 40f) return "the Waking Camp";
            return near != null ? "near " + near.displayName : WorldLayout.BiomeName(WorldLayout.BiomeAt(p));
        }

        static Vector3 WorldLayoutVillage()
        {
            WorldMarker h = WorldMarker.Find("village_hearth");
            return h != null ? h.transform.position : new Vector3(WorldLayout.VillageX, 0, WorldLayout.RiverZ(WorldLayout.VillageX) + 62f);
        }

        /// <summary>The strangers on the bank shout to anyone near.</summary>
        void ShoutTick()
        {
            if (Time.time < nextShout) return;
            nextShout = Time.time + Random.Range(6f, 11f);
            var wakers = Interactables.All.OfType<Talker>().Where(t => t.role == "Waking").ToList();
            if (wakers.Count == 0) return;
            Talker w = wakers[Random.Range(0, wakers.Count)];
            foreach (Session o in Playing)
                if (Flat(o.Player.transform.position - w.transform.position) < 28f)
                    Tell(o, $"{w.displayName} shouts: {WakerLine(w, Random.Range(0, 1000))}", ChatKind.Say);
        }

        // ---- The Discovery Log ----

        void FillViewStory(Session s, PlayerView v)
        {
            v.introSeen = s.Character.IntroSeen;
            v.suspicion = Suspicion(s);
            var quests = StoryTables.Quests.Where(q => QuestKnown(s, q.id))
                .OrderBy(q => QuestDone(s, q.id) ? 1 : 0)
                .ThenByDescending(q => int.TryParse(Flag(s, "qn:" + q.id), out int n) ? n : 0);
            foreach (QuestDef q in quests)
            {
                bool done = QuestDone(s, q.id);
                int i = StepOf(s, q.id);
                QuestStep step = i >= 0 ? q.steps[i] : null;
                string progress = step != null && step.kind == StepKind.Kill && step.count > 1 ? $" ({CountOn(s, q.id)}/{step.count})"
                    : step != null && (step.kind == StepKind.Collect || step.kind == StepKind.Bring) && step.count > 1 ? $" ({Mathf.Min(CountItem(s, step.item), step.count)}/{step.count})"
                    : step != null && step.kind == StepKind.Threads ? $" ({StoryTables.Threads.Count(t => QuestDone(s, t))}/3)"
                    : step != null && step.id == "hunt" ? HuntProgress(s) : "";
                int shown = q.steps.Count(x => StepApplies(s, x)), at = i >= 0 ? q.steps.Take(i + 1).Count(x => StepApplies(s, x)) : 0;
                v.log.Add(new PlayerView.LogEntry
                {
                    id = q.id, kind = "quest", title = q.title, source = q.source, done = done,
                    step = done ? "Done." : step.text + progress, hint = done ? "" : step.hint,
                    text = done ? q.lore : (shown > 1 ? $"Step {Mathf.Max(1, at)} of {shown}" : ""),
                    // Which step this is, whatever its wording: the bot playthrough reads it (Dev/Playthrough.cs).
                    stepId = done || step == null ? "" : step.id ?? $"{step.kind}:{step.target ?? step.item}",
                });
            }
            foreach (FlashDef f in StoryTables.Flashes)
                if (Flag(s, "flash:" + f.id) != null)
                    v.log.Add(new PlayerView.LogEntry { id = f.id, kind = "flash", title = f.title, source = "Flash", text = f.text, done = true });
            FillViewCurios(s, v);
            for (int i = 0; i < StoryTables.Slips.Length; i++)
            {
                string f = Flag(s, "slip:" + i);
                if (f == null) continue;
                string[] parts = f.Split('|');
                v.log.Add(new PlayerView.LogEntry
                {
                    id = "slip" + i, kind = "slip", title = parts[0], source = parts.Length > 1 ? parts[1] : "",
                    text = StoryTables.Slips[i].line, done = true,
                });
            }
        }

        // ---- Commands ----

        bool StoryCommand(Session s, string cmd, string[] p)
        {
            switch (cmd)
            {
                case "log":
                    Log($"log {s.Name}: suspicion {Suspicion(s)}; " + string.Join("; ", StoryTables.Quests.Where(q => QuestKnown(s, q.id))
                        .Select(q => $"{q.id}={Flag(s, "q:" + q.id)}{(CountOn(s, q.id) > 0 ? "/" + CountOn(s, q.id) : "")}"))
                        + "; flashes " + string.Join(",", StoryTables.Flashes.Where(f => Flag(s, "flash:" + f.id) != null).Select(f => f.id))
                        + "; echoes " + string.Join(",", new[] { "recall", "mend", "sight_of_makers" }.Where(e => EchoKnown(s, e))));
                    return true;
            }
            if (!devMode) return false;
            switch (cmd)
            {
                case "flash":
                    SetFlag(s, "force_flash", "1");
                    Tell(s, "Your next death will dream.");
                    return true;
                case "slip":
                    SetFlag(s, "force_slip", "1");
                    Tell(s, "The next person you talk to will slip, if they can.");
                    return true;
                case "quest":
                {
                    QuestDef q = p.Length > 1 ? StoryTables.Quest(p[1]) : null;
                    if (q == null) { Tell(s, "Quests: " + string.Join(", ", StoryTables.Quests.Select(x => x.id))); return true; }
                    if (p.Length > 2 && p[2] == "done") { if (!QuestKnown(s, q.id)) StartQuest(s, q.id, true); FinishQuest(s, q); SendState(s); }
                    else if (p.Length > 2 && p[2] == "step") CompleteStep(s, q, false);
                    else if (p.Length > 2 && p[2] == "reset") { SetFlag(s, "q:" + q.id, null); SetFlag(s, "qc:" + q.id, null); SetFlag(s, "qn:" + q.id, null); SendState(s); }
                    else StartQuest(s, q.id);
                    return true;
                }
                case "echo":
                    if (p.Length > 1) LearnEcho(s, p[1]);
                    return true;
                case "magic":   // /magic life|death|pain|none: set Ezra's choice (character sheet tests)
                    SetFlag(s, "magic", p.Length > 1 && p[1] != "none" ? p[1] : null);
                    SendState(s);
                    return true;
                case "intro":
                    s.Character.IntroSeen = false;
                    SendState(s);
                    return true;
            }
            return false;
        }

        void InteractMore(Session s, IInteractable target) { }
    }
}
