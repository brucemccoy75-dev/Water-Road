using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Companions (Bruce 12-14): NPC "players" who join you for a stretch of the story. A reusable piece: a
    /// companion is a friendly NPC with a person body, its own level (its leader's), its own gear and its own
    /// loot, run by a brain here. It follows its leader, fights what its leader fights or what comes at either of
    /// them, wears anything better it picks up, and is shown in the party frame. Its leader cannot order it about.
    ///
    /// Two so far, each a short story kept in the leader's flags ("comp:a", "comp:b": met / with / waiting):
    ///  - Juno (companion_a): after your first death she runs up and asks what got you, says she is good at
    ///    fighting those, and offers to come along.
    ///  - Bram (companion_b): soon after level 4, in a fight, he runs in and helps, then says "let's join forces".
    /// Bruce 12-15: they never leave for good. Turned down or sent away, they go and wait at your bound stone
    /// ("waiting"; old saves' "gone" and "done" read the same), and you can ask them along again there. For now
    /// they only follow; when you run from a fight they break off and run with you.
    /// </summary>
    public sealed partial class GameServer
    {
        sealed class Companion
        {
            public string key;          // "a", "b"
            public Session leader;
            public Npc npc;
            public float respawnAt = -1f;   // after a death: when they catch up again
            public string cause;            // Juno: what killed the leader
            public bool fought;             // ...and whether it was something you fought (not a fall or the water)
            public float fightOverSince = -1f;
            public float nextDialog;
            public float spawnedAt;
            public bool waiting;            // standing at the leader's bound stone until asked along again
            public string waitingAt;        // ...which stone
            public float fleeUntil = -1f;   // the leader ran from the fight: break off and go with them until then
            public Vector3 lastLeaderPos;
            public float lastLeaderAt = -1f;
            public float leaderSpeed;
            public Vector3 stuckFrom;           // where they were when the stuck clock started
            public float stuckSince = -1f;
            public readonly Dictionary<EquipSlot, ItemDef> worn = new Dictionary<EquipSlot, ItemDef>();
        }

        static readonly (string key, string def, string name)[] CompanionKinds = { ("a", "companion_a", "Juno"), ("b", "companion_b", "Bram") };
        readonly List<Companion> companions = new List<Companion>();
        float nextCompanionTick;

        Companion CompanionOf(Session s, string key) => companions.FirstOrDefault(c => c.leader == s && c.key == key);
        Companion CompanionOf(Npc n) => n == null ? null : companions.FirstOrDefault(c => c.npc == n);
        /// <summary>null (not met yet), "met" (asked, no answer yet), "with", or "waiting" (at the leader's stone).</summary>
        string CompanionState(Session s, string key)
        {
            string st = Flag(s, "comp:" + key);
            return st == "gone" || st == "done" ? "waiting" : st;   // nobody leaves for good any more (Bruce 12-15)
        }
        static string CompanionName(string key) => CompanionKinds.First(k => k.key == key).name;

        // ---- Spawning ----

        Companion SpawnCompanion(Session s, string key, Vector3 near, float distance)
        {
            var kind = CompanionKinds.First(k => k.key == key);
            EnemyDef def = data.Enemy(kind.def);
            if (def == null || s.Player == null) { Log($"no companion def {kind.def} (Build Game Data)"); return null; }
            Vector3 at = near;
            for (int i = 0; i < 12; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * distance;
                Vector3 p = near + new Vector3(r.x, 0, r.y);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, Water.LandMask) && Mathf.Abs(hit.position.y - near.y) < 4f)
                { at = hit.position; break; }
            }
            Companion c = CompanionOf(s, key) ?? new Companion { key = key, leader = s };
            if (!companions.Contains(c)) companions.Add(c);
            Npc npc = SpawnNpc(def, Mathf.Max(1, s.Pc.Level.Value), at, null, null, kind.name);
            npc.Form.Value = "companion";
            npc.Brain = n => CompanionBrain(c);
            c.npc = npc;
            c.respawnAt = -1f;
            c.spawnedAt = Time.time;
            LoadCompanionGear(c);
            ApplyCompanionGear(c);
            Log($"companion {kind.name} for {s.Name} at ({at.x:F0},{at.z:F0})");
            return c;
        }

        /// <summary>Off they go (a run, then gone). With state "waiting" they turn up at the leader's bound stone later.</summary>
        void DismissCompanion(Companion c, string state, string line)
        {
            if (c == null) return;
            if (state != null) SetFlag(c.leader, "comp:" + c.key, state);
            if (state == "waiting") waitReadyAt[(c.leader, c.key)] = Time.time + 20f;   // let them run off before they turn up at the stone
            if (line != null && c.npc != null) Tell(c.leader, $"{CompanionName(c.key)}: {line}", ChatKind.Say);
            Npc n = c.npc;
            companions.Remove(c);
            if (n != null && n.IsServerInitialized)
            {
                // Off they go, at a run, then gone.
                Vector3 away = n.transform.position + (n.transform.position - c.leader.Player.transform.position).normalized * 30f;
                n.Brain = x => { x.CompanionGo(away, x.Def.runSpeed, 1f); return true; };
                StartCoroutine(DespawnLater(n, 6f));
            }
            Log($"{c.leader.Name}'s companion {CompanionName(c.key)} leaves ({state})");
            SendState(c.leader);
        }

        System.Collections.IEnumerator DespawnLater(Npc n, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (n != null && n.IsServerInitialized) n.Despawn();
        }

        // ---- Gear: their own, from their own loot ----

        void LoadCompanionGear(Companion c)
        {
            c.worn.Clear();
            string saved = Flag(c.leader, $"comp:{c.key}:gear");
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string id in saved.Split('|'))
                if (data.Item(id) is ItemDef d && d.Equippable) c.worn[d.slot] = d;
        }

        /// <summary>Their swing, armour and look from what they wear, scaled like a player a little weaker than you.</summary>
        void ApplyCompanionGear(Companion c)
        {
            Npc n = c.npc;
            if (n == null || n.Def == null) return;
            int L = Mathf.Max(1, c.leader.Pc.Level.Value);
            if (n.Level.Value != L)
            {
                n.Level.Value = L;
                n.Vitals.SetPools(CombatRules.NpcHealth(n.Def, L), 100, false);
            }
            c.worn.TryGetValue(EquipSlot.MainHand, out ItemDef w);
            c.worn.TryGetValue(EquipSlot.OffHand, out ItemDef sh);
            // Gear numbers go through the NPC damage scale in a swing; this turns a weapon into 75% of what it does
            // in a player's hands at the same level.
            float k = 0.75f * Balance.PlayerLevelScale(L) / Mathf.Max(0.5f, CombatRules.NpcDamageScale(L));
            int min = w != null ? w.damageMin : 3, max = w != null ? w.damageMax : 7;
            n.Combatant.Gear = new CombatGear
            {
                WeaponName = w != null ? w.displayName.ToLowerInvariant() : "fists",
                Min = Mathf.Max(1, Mathf.RoundToInt(min * k)), Max = Mathf.Max(1, Mathf.RoundToInt(max * k)),
                Delay = w != null ? w.delay : 2.4f, Range = w != null && !w.ranged ? Mathf.Max(2.6f, w.range) : 2.8f,
                Ranged = false, Type = w != null ? w.damageType : DamageType.Physical,
                Armour = n.Def.armour + c.worn.Values.Sum(i => i.armour), Block = sh != null ? sh.block : 0f, Parry = true,
            };
            n.Carried.Value = string.Join("|", c.worn.Values.Select(i => i.id));
            SetFlag(c.leader, $"comp:{c.key}:gear", n.Carried.Value);
        }

        static float GearScore(ItemDef d) => d == null ? -1f
            : (d.slot == EquipSlot.MainHand ? d.Dps * 4f : 0f) + d.armour + 8f * d.block + 1.5f * (d.stats.STR + d.stats.CON + d.stats.DEX + d.stats.INT + d.stats.WIS + d.stats.LUCK) + (d.rare ? 2f : 0f) + (d.ultra ? 4f : 0f);

        /// <summary>A kill near a companion: they roll their own loot from it (not yours) and wear anything better.</summary>
        void CompanionsOnKill(List<Session> members, Npc dead)
        {
            if (dead == null || dead.Def == null || dead.IsCompanion) return;
            foreach (Companion c in companions.ToList())
            {
                if (!members.Contains(c.leader) || c.npc == null || c.waiting || c.npc.Vitals.Dead.Value) continue;
                if ((c.npc.transform.position - dead.transform.position).sqrMagnitude > 40f * 40f) continue;
                var found = new List<ItemDef>();
                foreach (LootEntry e in dead.Def.loot ?? System.Array.Empty<LootEntry>())
                    if (dead.Level.Value >= e.minLevel && data.Item(e.itemId) is ItemDef d && d.Equippable && d.slot != EquipSlot.Light && Random.value < e.chance)
                        found.Add(d);
                var basic = new List<(string, int)>();
                RollBasicGear(new List<Session> { c.leader }, dead, basic);
                foreach (var (id, _) in basic) if (data.Item(id) is ItemDef d) found.Add(d);
                foreach (ItemDef d in found)
                {
                    c.worn.TryGetValue(d.slot, out ItemDef cur);
                    if (d.slot == EquipSlot.Ring || d.slot == EquipSlot.Implant || GearScore(d) <= GearScore(cur)) continue;
                    c.worn[d.slot] = d;
                    Tell(c.leader, $"{CompanionName(c.key)} picks up {AOrAn(d.displayName).ToLower()} and puts it on{(cur != null ? $" instead of {AOrAn(cur.displayName).ToLower()}" : "")}.", ChatKind.Loot);
                    Log($"companion {CompanionName(c.key)} equips {d.id}");
                }
                if (found.Count > 0) ApplyCompanionGear(c);
            }
        }

        /// <summary>Kill credit: a companion's work counts as its leader's.</summary>
        Combatant CreditOf(Combatant c)
        {
            if (c == null || c.IsPlayer || c.Npc == null || !c.Npc.IsCompanion) return c;
            Companion comp = CompanionOf(c.Npc);
            return comp != null && comp.leader.Player != null ? CombatantOf(comp.leader) : null;
        }

        // ---- The brain ----

        bool CompanionBrain(Companion c)
        {
            Npc me = c.npc;
            Session s = c.leader;
            if (me == null || s.Player == null) return true;
            Combatant mine = me.Combatant;
            Vector3 lp = s.Player.transform.position;
            Vector3 mp = me.transform.position;
            bool leaderDead = s.Vitals.Dead.Value;
            if (c.waiting) return WaitingBrain(c);

            // How fast the leader is going (sampled), to tell a run from a fight.
            if (c.lastLeaderAt < 0f) { c.lastLeaderPos = lp; c.lastLeaderAt = Time.time; }
            else if (Time.time - c.lastLeaderAt >= 0.3f)
            {
                Vector3 step = lp - c.lastLeaderPos; step.y = 0f;
                c.leaderSpeed = step.magnitude / (Time.time - c.lastLeaderAt);
                c.lastLeaderPos = lp; c.lastLeaderAt = Time.time;
            }

            // Out of combat they get their breath back fast, like anyone sitting down after a fight.
            if (!me.Vitals.InCombat.Value && me.Vitals.Health.Value < me.Vitals.MaxHealth.Value) me.Vitals.Heal(Mathf.CeilToInt(me.Vitals.MaxHealth.Value * 0.01f));

            // Stairs, a fall, a long way behind: catch up.
            // Bruce 12-16: stuck (behind a rock, up a bank, lost a path) or far behind: warp to the leader.
            bool otherZone = DungeonLayout.FloorAt(lp)?.id != DungeonLayout.FloorAt(mp)?.id;
            if (!leaderDead && (otherZone || (lp - mp).sqrMagnitude > 45f * 45f || CompanionStuck(c, lp, mp)))
            {
                Vector3 behind = lp - s.Player.transform.forward * 2.5f;
                if (me.CompanionWarp(behind)) { mine.SetTarget(null); c.stuckSince = -1f; return true; }
            }

            if (leaderDead) { if (mine.TargetCombatant != null) mine.SetTarget(null); me.CompanionStop(); return true; }
            Combatant foe = CompanionFoe(c);
            // Bruce 12-15: when the leader runs from the fight, they break off and come along.
            if (foe != null && LeaderRunning(c, foe)) c.fleeUntil = Time.time + 4f;
            if (Time.time < c.fleeUntil)
            {
                if (mine.TargetCombatant != null) mine.SetTarget(null);
                Vector3 with = lp - s.Player.transform.forward * 2.5f;
                me.CompanionGo(with, me.Def.runSpeed * 1.15f, 1.5f);
                c.fightOverSince = -1f;
                return true;
            }
            if (foe != null && !leaderDead)
            {
                if (mine.TargetCombatant != foe) mine.Engage(foe);
                float reach = mine.Gear.Range - 0.4f;
                if (mine.DistanceTo(foe) > reach) me.CompanionGo(foe.transform.position, me.Def.runSpeed, Mathf.Max(1f, reach - 0.4f));
                else { me.CompanionStop(); me.CompanionFace(foe.transform.position); }
                c.fightOverSince = -1f;
                return true;
            }
            if (mine.TargetCombatant != null) mine.SetTarget(null);
            if (c.fightOverSince < 0f) c.fightOverSince = Time.time;

            // Follow: behind and to the right, running to keep up.
            float d = Vector3.Distance(lp, mp);
            Vector3 spot = lp - s.Player.transform.forward * 2.2f + s.Player.transform.right * 1.6f;
            if (d > 4f) me.CompanionGo(spot, d > 9f ? me.Def.runSpeed : me.Def.walkSpeed * 1.4f, 1.2f);
            else if (!me.CompanionMoving) me.CompanionFace(lp);

            CompanionStory(c);
            return true;
        }

        /// <summary>More than 10 m from the leader (or a storey up or down) and hardly moved (under 1.5 m) for 4 s while not fighting:
        /// stuck. A companion trading blows stands still on purpose, so a fight doesn't count.</summary>
        bool CompanionStuck(Companion c, Vector3 lp, Vector3 mp)
        {
            bool fighting = c.npc.Combatant.TargetCombatant != null && Time.time >= c.fleeUntil;
            // Far off on the level, or a storey away (down a stairwell) and not right beside: either counts.
            Vector3 flat = lp - mp; float dy = Mathf.Abs(flat.y); flat.y = 0f;
            bool away = flat.sqrMagnitude > 10f * 10f || (dy > 2.5f && flat.sqrMagnitude + dy * dy > 4f * 4f);
            if (fighting || !away) { c.stuckSince = -1f; return false; }
            if (c.stuckSince < 0f || (mp - c.stuckFrom).sqrMagnitude > 1.5f * 1.5f) { c.stuckSince = Time.time; c.stuckFrom = mp; return false; }
            return Time.time - c.stuckSince > 4f;
        }

        /// <summary>Is the leader running from the fight: not swinging, moving at a run, and well clear of the foe
        /// (or of their own target)?</summary>
        bool LeaderRunning(Companion c, Combatant foe)
        {
            Combatant leader = CombatantOf(c.leader);
            if (leader == null) return false;
            Combatant t = leader.TargetCombatant;
            if (leader.Attacking.Value && t != null && t.Alive && leader.DistanceTo(t) < 6f) return false;   // still trading blows
            if (c.leaderSpeed < 3.2f) return false;
            float fromFoe = Vector3.Distance(c.leader.Player.transform.position, foe.transform.position);
            return fromFoe > 9f;
        }

        /// <summary>At the leader's bound stone, waiting to be asked along again. They stand, turn to the leader
        /// when they come close, and say hello once.</summary>
        bool WaitingBrain(Companion c)
        {
            Npc me = c.npc;
            Combatant mine = me.Combatant;
            if (mine.TargetCombatant != null) mine.SetTarget(null);
            Vector3 lp = c.leader.Player.transform.position;
            float d = Vector3.Distance(lp, me.transform.position);
            if (me.CompanionMoving) return true;
            if (d < 12f) me.CompanionFace(lp);
            if (d < 4.5f && Time.time >= c.nextDialog && !c.leader.Vitals.Dead.Value)
            {
                c.nextDialog = Time.time + 60f;
                Tell(c.leader, $"{CompanionName(c.key)}: \"{(c.key == "a" ? "There you are. Still alive, then." : "Back again? Need a hand?")}\" (E to talk)", ChatKind.Say);
            }
            return true;
        }

        /// <summary>What to fight: the leader's enemy target if the leader is fighting it, else whatever is after
        /// the leader or the companion, nearest first, within 30 m and on the same floor.</summary>
        Combatant CompanionFoe(Companion c)
        {
            Combatant leader = CombatantOf(c.leader), mine = c.npc.Combatant;
            Vector3 mp = c.npc.transform.position;
            Combatant t = leader.TargetCombatant;
            if (t != null && t.Alive && t.Npc != null && !t.Npc.IsCompanion && t.Npc.Def != null && t.Npc.Def.disposition != Disposition.Friendly
                && (leader.Attacking.Value || t.Npc.HateOf(leader) > 0f) && Mathf.Abs(t.transform.position.y - mp.y) < 5f && mine.DistanceTo(t) < 30f)
                return t;
            Combatant best = null; float bd = 30f;
            foreach (Npc n in Npc.All)
            {
                if (n == null || n.IsCompanion || n.Mind == Npc.State.Dead || !n.Combatant.Alive) continue;
                if (n.HateOf(leader) <= 0f && n.HateOf(mine) <= 0f) continue;
                if (Mathf.Abs(n.transform.position.y - mp.y) > 5f) continue;
                float dd = Vector3.Distance(n.transform.position, mp);
                if (dd < bd) { bd = dd; best = n.Combatant; }
            }
            return best;
        }

        // ---- The two stories ----

        void CompanionStory(Companion c)
        {
            Session s = c.leader;
            if (Time.time < c.nextDialog || s.Vitals.Dead.Value) return;
            float d = Vector3.Distance(s.Player.transform.position, c.npc.transform.position);
            string state = CompanionState(s, c.key);
            if (state == "with" || state == "waiting") return;
            if (d > 4.5f) return;
            if (c.key == "b" && Time.time - c.fightOverSince < 2.5f) return;   // Bram waits for the fight to end
            CompanionOpen(s, c);
        }

        void CompanionOpen(Session s, Companion c)
        {
            Npc n = c.npc;
            string state = CompanionState(s, c.key);
            c.nextDialog = Time.time + 20f;
            if (state == "waiting" || c.waiting)
            {
                NpcDialog(s, n, c.key == "a"
                        ? "Juno is sitting with her back to the stone, turning a pebble over in her fingers. \"Thought you'd be back. Want company again?\""
                        : "Bram is leaning on the stone with his arms folded. \"Still on your feet. Good. Going somewhere?\"",
                    ($"comp:{c.key}:yes", "Come with me."), ("bye", "Not yet. Wait here."));
                return;
            }
            if (state == "with")
            {
                NpcDialog(s, n, c.key == "a"
                        ? "Juno is checking the edge on a blade with her thumb. \"Still breathing? Good. Me too.\""
                        : "Bram nods without looking round. He is watching the trees. \"Quiet. I don't trust quiet.\"",
                    ($"comp:{c.key}:gear", "What are you carrying?"), ($"comp:{c.key}:kick", "Wait for me at my stone."), ("bye", "Let's keep moving."));
                return;
            }
            if (c.key == "a")
            {
                string got = string.IsNullOrEmpty(c.cause) ? "Something got me." : $"{Cap(c.cause)} got me.";
                NpcDialog(s, n, "A woman comes jogging up the slope, a little out of breath. \"Hey! Hey, you. You just woke, didn't you? I saw the light go up.\" She looks you over. \"So what got you?\"",
                    ("comp:a:told", got), ("comp:a:no", "I'd rather not talk about it."));
            }
            else
                NpcDialog(s, n, "The man who came running in leans on his knees while he gets his breath. \"Ha. That was close. Bram. I've been working this stretch on my own and I'm tired of it.\" He straightens up. \"Let's join forces!\"",
                    ("comp:b:yes", "Yes. Let's go together."), ("comp:b:no", "No. I work alone."));
        }

        /// <summary>Dialog answers to a companion ("npc:companion_a" ...). True if it was one.</summary>
        bool CompanionChoice(Session s, string talker, string option)
        {
            if (talker == null || !talker.StartsWith("npc:companion")) return false;
            string key = talker.EndsWith("_a") ? "a" : "b";
            Companion c = CompanionOf(s, key);
            if (option == "bye" || c == null || c.npc == null) return true;
            if ((c.npc.transform.position - s.Player.transform.position).sqrMagnitude > 8f * 8f) return true;
            Npc n = c.npc;
            string name = CompanionName(key);
            switch (option)
            {
                case "comp:a:told":
                {
                    string what = string.IsNullOrEmpty(c.cause) ? "That" : Cap(c.cause);
                    bool beast = c.fought;
                    NpcDialog(s, n, (beast ? $"\"{what}? Oh, I'm good at fighting those.\"" : $"\"{what}. Huh. It gets everybody once.\"")
                        + " She grins. \"Juno. Want to come with me? Two's better than one out here, and you look like you could use the company.\"",
                        ("comp:a:yes", "Yes. Come with me."), ("comp:a:no", "No, thanks."));
                    return true;
                }
                case "comp:a:yes":
                case "comp:b:yes":
                    SetFlag(s, "comp:" + key, "with");
                    c.waiting = false; c.waitingAt = null; c.fleeUntil = -1f;
                    Tell(s, $"{name} joins your group. {(key == "a" ? "She" : "He")} follows you and fights beside you, and keeps what {(key == "a" ? "she" : "he")} finds.", ChatKind.Story);
                    NpcDialog(s, n, key == "a" ? "\"Good. You lead; I'll keep up.\"" : "\"Good. Lead on; I'll watch your back.\"", ("bye", "Let's go."));
                    Log($"{s.Name}: {name} joins");
                    SendState(s);
                    return true;
                case "comp:a:no":
                    DismissCompanion(c, "waiting", "\"Suit yourself. I'll be round your stone if you change your mind.\"");
                    return true;
                case "comp:b:no":
                    DismissCompanion(c, "waiting", "\"Your loss. You know where your stone is; I'll hang about there a while.\"");
                    return true;
                case "comp:a:gear":
                case "comp:b:gear":
                {
                    string list = c.worn.Count == 0 ? "Nothing worth the name yet." : string.Join(", ", c.worn.Values.Select(i => i.displayName.ToLower()));
                    NpcDialog(s, n, $"{name} shows you: {list}. \"Mine, mind. I find my own.\"", ($"comp:{key}:kick", "Wait for me at my stone."), ("bye", "Let's keep moving."));
                    return true;
                }
                case "comp:a:kick":
                case "comp:b:kick":
                    DismissCompanion(c, "waiting", key == "a" ? "\"Right. I'll wait at your stone. Don't take forever.\"" : "\"Fair enough. I'll be at your stone when you want me.\"");
                    return true;
            }
            return true;
        }

        /// <summary>Talking (E) to a companion.</summary>
        bool CompanionTalk(Session s, Npc n)
        {
            if (n == null || !n.IsCompanion) return false;
            Companion c = CompanionOf(n);
            if (c == null || c.leader != s) { Tell(s, $"{n.DisplayName} is with someone else."); return true; }
            CompanionOpen(s, c);
            return true;
        }

        // ---- Events ----

        /// <summary>The leader died: Juno's first meeting, or her leaving.</summary>
        void CompanionsOnDeath(Session s, string cause, bool fought)
        {
            // Bruce 12-15: Juno no longer walks out after your next death; she just catches you up.
            Companion a = CompanionOf(s, "a");
            if (CompanionState(s, "a") == null && a == null)
            {
                SetFlag(s, "comp:a", "met");
                pendingJuno[s] = (cause, fought);
            }
        }

        readonly Dictionary<Session, (string cause, bool fought)> pendingJuno = new Dictionary<Session, (string, bool)>();

        /// <summary>The leader woke at a stone: Juno comes running.</summary>
        void CompanionsOnRespawn(Session s)
        {
            if (!pendingJuno.TryGetValue(s, out var why)) return;
            pendingJuno.Remove(s);
            Companion c = SpawnCompanion(s, "a", s.Player.transform.position, 16f);
            if (c != null) { c.cause = why.cause; c.fought = why.fought; c.nextDialog = Time.time + 2f; }
        }

        void CompanionsOnLevel(Session s)
        {
            int L = s.Pc.Level.Value;
            if (L == 4 && CompanionState(s, "b") == null && Flag(s, "comp:b:due") == null)
                SetFlag(s, "comp:b:due", "1");
            // Bruce 12-15: Bram no longer leaves at level 5.
            foreach (Companion c in companions.Where(c => c.leader == s).ToList()) ApplyCompanionGear(c);
        }

        readonly Dictionary<(Session, string), float> waitReadyAt = new Dictionary<(Session, string), float>();

        /// <summary>A companion who is "waiting" stands by the leader's bound stone while the leader is near it
        /// (and is put away again when they go far off, or bind somewhere else).</summary>
        void CompanionAtStone(Session s, string key)
        {
            Companion c = CompanionOf(s, key);
            Monolith m = Monolith.Find(s.Character.BoundMonolith);
            Vector3 lp = s.Player.transform.position;
            if (c != null)
            {
                if (!c.waiting) return;
                if (c.npc != null && (m == null || c.waitingAt != m.id || (lp - m.transform.position).sqrMagnitude > 110f * 110f))
                {
                    if (c.npc.IsServerInitialized) c.npc.Despawn();
                    companions.Remove(c);
                }
                return;
            }
            if (m == null || (lp - m.transform.position).sqrMagnitude > 70f * 70f) return;
            if (waitReadyAt.TryGetValue((s, key), out float ready) && Time.time < ready) return;
            c = SpawnCompanion(s, key, m.transform.position, 6f);
            if (c == null) return;
            c.waiting = true;
            c.waitingAt = m.id;
            c.nextDialog = Time.time + 3f;
        }

        void CompanionsGone(Session s)
        {
            foreach (Companion c in companions.Where(c => c.leader == s).ToList())
            {
                if (c.npc != null && c.npc.IsServerInitialized) c.npc.Despawn();
                companions.Remove(c);
            }
            pendingJuno.Remove(s);
            waitReadyAt.Remove((s, "a")); waitReadyAt.Remove((s, "b"));
        }

        void CompanionDied(Npc n)
        {
            Companion c = CompanionOf(n);
            if (c == null) return;
            c.npc = null;
            c.respawnAt = Time.time + 25f;
            if (c.waiting) { companions.Remove(c); return; }
            Tell(c.leader, $"{CompanionName(c.key)} goes down. ({(c.key == "a" ? "She" : "He")}'ll wake at a stone and catch you up.)", ChatKind.Combat);
        }

        void CompanionTick()
        {
            if (Time.time < nextCompanionTick) return;
            nextCompanionTick = Time.time + 1f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals.Dead.Value) continue;
                // Back with you after a death or a logout.
                foreach (var k in CompanionKinds)
                {
                    if (CompanionState(s, k.key) != "with") continue;
                    Companion c = CompanionOf(s, k.key);
                    if (c != null && (c.npc != null || Time.time < c.respawnAt)) continue;
                    Companion back = SpawnCompanion(s, k.key, s.Player.transform.position, 6f);
                    if (back != null && c != null) Tell(s, $"{k.name} catches you up.", ChatKind.Say);
                }
                // Bram: due after level 4, he arrives in the next fight.
                // Met but never answered: after three minutes they go and wait at your stone.
                foreach (Companion c in companions.Where(c => c.leader == s && c.npc != null && !c.waiting && CompanionState(s, c.key) == "met" && Time.time - c.spawnedAt > 180f).ToList())
                    DismissCompanion(c, "waiting", "\"Suit yourself. I'll be round your stone if you want me.\"");
                foreach (var k in CompanionKinds)
                {
                    // Met, then logged out before answering: they wait at the stone instead.
                    if (CompanionState(s, k.key) == "met" && CompanionOf(s, k.key) == null && !(k.key == "a" && pendingJuno.ContainsKey(s)))
                        SetFlag(s, "comp:" + k.key, "waiting");
                    if (CompanionState(s, k.key) == "waiting") CompanionAtStone(s, k.key);
                }
                if (Flag(s, "comp:b:due") == "1" && s.Pc.Level.Value < 5 && CompanionState(s, "b") == null && CompanionOf(s, "b") == null)
                {
                    Combatant me = CombatantOf(s);
                    Npc foe = Npc.All.FirstOrDefault(n => n != null && !n.IsCompanion && n.Mind == Npc.State.Engaged && n.HateOf(me) > 0f
                        && (n.transform.position - s.Player.transform.position).sqrMagnitude < 25f * 25f);
                    if (foe != null)
                    {
                        SetFlag(s, "comp:b", "met");
                        Companion b = SpawnCompanion(s, "b", s.Player.transform.position, 18f);
                        if (b != null) Tell(s, "Someone comes running in from the side, shouting, and throws himself into the fight.", ChatKind.Story);
                    }
                }
            }
        }

        void FillViewCompanions(Session s, PlayerView v)
        {
            foreach (Companion c in companions)
                if (c.leader == s && CompanionState(s, c.key) == "with") v.party.Add(CompanionName(c.key));
            // The Followers tab: everyone met so far, whether they can join now, and why not.
            foreach (var k in CompanionKinds)
            {
                string st = CompanionState(s, k.key);
                if (st == null || (k.key == "a" && pendingJuno.ContainsKey(s))) continue;
                Companion c = CompanionOf(s, k.key);
                bool with = st == "with";
                string status = with
                    ? (c != null && c.npc == null && c.respawnAt > Time.time ? $"Down: catching you up in {Mathf.CeilToInt(c.respawnAt - Time.time)} s" : "In your group")
                    : st == "met" ? "Waiting for your answer" : "Waiting at your stone";
                string why = with ? null : FollowerBlocked(s, k.key, false);
                v.followers.Add(new PlayerView.Follower { key = k.key, name = k.name, status = status, with = with, canAdd = !with && why == null, canRemove = with, reason = why ?? "" });
            }
        }

        /// <summary>Why a follower can't join right now, or null if they can. Story can bar one for a while with the
        /// flag "comp:&lt;key&gt;:busy" = the reason to show (Bruce 12-16: some followers won't always be free).
        /// fighting: also check the leader isn't mid-fight (asked when they press Add; the tab isn't refreshed for it).</summary>
        string FollowerBlocked(Session s, string key, bool fighting)
        {
            string busy = Flag(s, $"comp:{key}:busy");
            if (!string.IsNullOrEmpty(busy)) return busy;
            if (s.Vitals.Dead.Value) return "Not while you're dead.";
            if (fighting && s.Vitals.InCombat.Value) return "Not in the middle of a fight.";
            return null;
        }

        /// <summary>The Followers tab's Add / Remove: "/follower add|remove a|b".</summary>
        bool FollowerCommand(Session s, string cmd, string[] p)
        {
            if (cmd != "follower") return false;
            string verb = p.Length > 1 ? p[1] : "";
            string key = p.Length > 2 && CompanionKinds.Any(k => k.key == p[2]) ? p[2] : null;
            if (key == null || s.Player == null) { Tell(s, "/follower add|remove a|b"); return true; }
            string name = CompanionName(key), st = CompanionState(s, key);
            if (st == null) { Tell(s, $"You haven't met anyone called {name}."); return true; }
            Companion c = CompanionOf(s, key);
            if (verb == "add")
            {
                if (st == "with") { Tell(s, $"{name} is already with you."); return true; }
                string why = FollowerBlocked(s, key, true);
                if (why != null) { Tell(s, $"{name} can't join you now. {why}"); return true; }
                SetFlag(s, "comp:" + key, "with");
                waitReadyAt.Remove((s, key));
                if (c != null) { c.waiting = false; c.waitingAt = null; c.fleeUntil = -1f; c.stuckSince = -1f; }
                Tell(s, c != null && c.npc != null && Vector3.Distance(c.npc.transform.position, s.Player.transform.position) < 20f
                    ? $"{name} joins your group." : $"{name} joins your group and is on {(key == "a" ? "her" : "his")} way to you.", ChatKind.Story);
                Log($"{s.Name}: {name} added from the Followers tab");
            }
            else if (verb == "remove")
            {
                if (st != "with") { Tell(s, $"{name} isn't in your group."); return true; }
                string line = key == "a" ? "\"Right. I'll wait at your stone.\"" : "\"Fair enough. I'll be at your stone.\"";
                if (c != null && c.npc != null) DismissCompanion(c, "waiting", line);
                else
                {
                    if (c != null) companions.Remove(c);
                    SetFlag(s, "comp:" + key, "waiting");
                    waitReadyAt[(s, key)] = Time.time + 20f;
                    Tell(s, $"{name}: {line}", ChatKind.Say);
                }
                Log($"{s.Name}: {name} removed from the Followers tab");
            }
            else { Tell(s, "/follower add|remove a|b"); return true; }
            SendState(s);
            return true;
        }

        /// <summary>Dev: /companion a|b [reset].</summary>
        bool CompanionCommand(Session s, string cmd, string[] p)
        {
            if (FollowerCommand(s, cmd, p)) return true;
            if (cmd != "companion" || !devMode) return false;
            string key = p.Length > 1 && (p[1] == "a" || p[1] == "b") ? p[1] : null;
            if (key == null) { Tell(s, "companion a|b [reset|with]; state a=" + CompanionState(s, "a") + " b=" + CompanionState(s, "b")); return true; }
            string what = p.Length > 2 ? p[2] : "";
            if (what == "reset")
            {
                if (CompanionOf(s, key) is Companion old) { if (old.npc != null) old.npc.Despawn(); companions.Remove(old); }
                s.Character.Flags.Remove("comp:" + key); s.Character.Flags.Remove($"comp:{key}:gear"); s.Character.Flags.Remove("comp:b:due");
                Tell(s, $"Companion {key} reset.");
                return true;
            }
            if (what == "with") SetFlag(s, "comp:" + key, "with");
            Companion c = SpawnCompanion(s, key, s.Player.transform.position, 10f);
            if (c != null && key == "a") { c.cause = "a grey wolf"; c.fought = true; }
            Tell(s, $"Companion {key} spawned.");
            return true;
        }
    }
}
