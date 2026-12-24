using System.Collections.Generic;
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
    /// The Reborn dungeon under the hill (DungeonLayout): the stairs, the Librarian and the lab door
    /// on the second floor, and the basement: three waves of the dead, a grey cat, and Ezra.
    ///
    /// Ezra (secret, never said to players: one of the few Architect minds walking about in a body)
    /// fights in four bodies:
    ///   robe  (100-66%): a hooded robe with only eyes in it. Hits like a person; the dead rise to help.
    ///   golem (66-33%):  stone. Very hard to hurt (armour at the cap and half damage taken), slow, and
    ///                    every 12 s it lifts both fists for 2.5 s and brings them down on everyone
    ///                    within 5 m of it. Step out.
    ///   robe  (33-5%):   back to the eyes, and now the "magic": a bolt at someone every 4 s, and every
    ///                    20 s she Readies the Unmaking (4 s) that hits everyone within 12 m hard,
    ///                    unless an Electronics stun or snare breaks it.
    ///   woman (5%):      she cannot be brought lower. "Stop. Stop." Killing her is catching her: the
    ///                    group gets the kill, and each of them may ask her to teach one of three:
    ///                    Life, Death or Pain. Only the choice is recorded (flag "magic").
    /// She leaves after a while, and the basement wakes again about 30 minutes later.
    /// </summary>
    public sealed partial class GameServer
    {
        public const string EzraId = "ezra", LibrarianId = "librarian";
        const float EzraLingerSeconds = 600f, EzraRespawnSeconds = 1800f;   // linger 180 -> 600 s (12-18): long enough to talk her out
        static readonly string[] MagicSchools = { "life", "death", "pain" };

        enum Basement { Idle, Waves, Cat, Fight, Caught, Gone }

        sealed class EzraState
        {
            public Basement stage = Basement.Idle;
            public int wave;
            public float nextWave, nextRaise, nextSlam, nextBolt, nextUnmaking, leaveAt, wakeAt, emptySince = -1f;
            public bool slamming, unmaking;
            public float windupEnds;
            public Npc ezra;
            public int formStage;          // 0 robe, 1 golem, 2 robe with magic, 3 woman
            public CombatGear baseGear;
            public readonly List<Npc> adds = new List<Npc>();
        }

        readonly EzraState basement = new EzraState();

        sealed class LibrarianState
        {
            public float nextRecite, nextBook, windupEnds;
            public bool reciting;
            public readonly List<Npc> adds = new List<Npc>();
        }

        readonly Dictionary<Npc, LibrarianState> librarians = new Dictionary<Npc, LibrarianState>();

        // ---- Tick ----

        void DungeonTick()
        {
            CrawlTick();
            LibrarianTick();
            BasementTick();
            HouseTick();
        }

        /// <summary>Everyone alive in Ezra's room.</summary>
        IEnumerable<Session> InDeep() => Playing.Where(o => o.Character != null && !o.Vitals.Dead.Value && DungeonLayout.InDeep(o.Player.transform.position));

        void DungeonSay(Vector3 at, string text, float radius = 60f)
        {
            foreach (Session o in Playing)
                if ((o.Player.transform.position - at).sqrMagnitude < radius * radius) Tell(o, text, ChatKind.Story);
        }

        // ---- Stairs and doors ----

        /// <summary>E on a stairway: down (or up) to its marker.</summary>
        bool UseStairs(Session s, IInteractable target)
        {
            if (!(target is DungeonStairs st)) return false;
            if (st.id == "hill" && HillDoor(s, st)) return true;
            if (HouseWayShut(s, st)) return true;
            WorldMarker to = WorldMarker.Find(st.to);
            if (to == null) { Tell(s, "The stairs go down into rubble. (This way is not built yet.)"); return true; }
            int fromFloor = DungeonLayout.FloorAt(s.Player.transform.position)?.index ?? -1;
            Teleport(s, to.transform.position + Vector3.up * 0.2f, to.transform.eulerAngles.y);
            DungeonLayout.Floor f = DungeonLayout.FloorAt(to.transform.position);
            if (f != null && f.index != fromFloor) Toast(s, Cap(f.name));
            if (HouseWayText(st) is string way) Tell(s, way, ChatKind.Story);
            Log($"{s.Name} takes the stairs {st.id} -> {st.to}");
            return true;
        }

        bool HasLabWords(Session s) => Flag(s, "phrase:open_up") != null || CountItem(s, "phrase_list") > 0;

        /// <summary>The lab door, from either side. True if this talker was one of ours.</summary>
        bool DungeonTalk(Session s, Talker t)
        {
            if (t.id == DungeonLayout.LabDoor)
            {
                Dialog(s, t, "...", ("dng:openup", "Open up."), ("bye", "Leave it."));
                return true;
            }
            if (t.id == DungeonLayout.LabDoorInside)
            {
                Dialog(s, t, "The door is bolted on this side, with a plain iron bolt anyone could draw.", ("dng:leave", "Draw the bolt and go out."), ("bye", "Stay."));
                return true;
            }
            return false;
        }

        bool DungeonChoice(Session s, Talker t, string option)
        {
            if (t.id == DungeonLayout.LabDoor && option == "dng:openup")
            {
                if (!HasLabWords(s))
                {
                    Dialog(s, t, "...", ("dng:openup", "Open up."), ("bye", "Leave it."));
                    Log($"{s.Name} says open up without the words");
                    return true;
                }
                WorldMarker inside = WorldMarker.Find(DungeonLayout.LabInside);
                if (inside == null) return true;
                Teleport(s, inside.transform.position + Vector3.up * 0.2f, inside.transform.eulerAngles.y);
                Tell(s, "You say it the way it is written on the Librarian's list. Something behind the iron listens. A bolt draws back, the door gives just enough to let you through, and shuts behind you.", ChatKind.Story);
                Log($"{s.Name} opens the lab door");
                return true;
            }
            if (t.id == DungeonLayout.LabDoorInside && option == "dng:leave")
            {
                WorldMarker outside = WorldMarker.Find(DungeonLayout.LabOutside);
                if (outside != null) Teleport(s, outside.transform.position + Vector3.up * 0.2f, outside.transform.eulerAngles.y);
                return true;
            }
            return false;
        }

        // ---- The Librarian ----

        void LibrarianTick()
        {
            foreach (Npc n in Npc.All)
                if (n != null && n.Brain == null && n.DefId.Value == LibrarianId && n.Mind != Npc.State.Dead)
                {
                    var st = new LibrarianState();
                    librarians[n] = st;
                    n.Brain = npc => LibrarianBrain(npc, st);
                }
            foreach (Npc gone in librarians.Keys.Where(k => k == null || k.Mind == Npc.State.Dead).ToList())
            {
                ClearList(librarians[gone].adds);
                librarians.Remove(gone);
            }
        }

        bool LibrarianBrain(Npc l, LibrarianState st)
        {
            float t = Time.time;
            st.adds.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);
            if (l.Mind != Npc.State.Engaged)
            {
                if (st.reciting || st.adds.Count > 0) { ClearList(st.adds); st.reciting = false; l.Fx.Remove(EffectIds.WindupBeam); }
                st.nextRecite = 0;
                return false;
            }
            if (st.nextRecite == 0)
            {
                st.nextRecite = t + 14f; st.nextBook = t + 6f;
                DungeonSay(l.transform.position, "The Librarian closes his book on one finger to keep the place. \"This is a reading room.\"", 40f);
            }
            if (st.reciting)
            {
                l.Combatant.Attacking.Value = false;
                l.Hold();
                if (t < st.windupEnds) return true;
                st.reciting = false;
                l.Fx.Remove(EffectIds.WindupBeam);
                // At most one reader on you beside him (Bruce 12-13: no hordes, no crowd control yet).
                if (RaiseDead(l, st.adds, 1, "bone_reader", l.Level.Value - 1, 5f) > 0)
                    DungeonSay(l.transform.position, "The Librarian finishes the line. Under the reading desks, one of the dead puts down what it was holding and stands up.", 40f);
                else
                    DungeonSay(l.transform.position, "The Librarian finishes the line, and frowns: the reader he called is already standing.", 40f);
                l.Combatant.Attacking.Value = true;
                return false;
            }
            if (t >= st.nextBook)
            {
                st.nextBook = t + 8f;
                Session who = HatedPlayers(l).Where(o => Combatant.Sees(l.Combatant, CombatantOf(o))).OrderBy(_ => Random.value).FirstOrDefault();
                if (who != null)
                {
                    int dmg = Roll(l, 1.0f);
                    who.Vitals.TakeDamage(dmg, l.gameObject);
                    Tell(who, $"The Librarian throws a heavy book at you without looking up. It hits you for {dmg}.", ChatKind.Combat);
                }
            }
            if (t >= st.nextRecite)
            {
                st.nextRecite = t + 22f;
                st.reciting = true;
                st.windupEnds = t + 4f;
                l.Fx.Add(EffectIds.WindupBeam, 1f, 4f);
                DungeonSay(l.transform.position, "The Librarian begins to read aloud, slowly, in a tongue none of you know: he is Readying a Recital. 4 seconds. (Snare or stun him to break it!)", 40f);
                return true;
            }
            return false;
        }

        // ---- The basement: waves, the cat, Ezra ----

        void BasementTick()
        {
            EzraState b = basement;
            float t = Time.time;
            var here = InDeep().ToList();
            b.adds.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);
            switch (b.stage)
            {
                case Basement.Idle:
                {
                    WorldMarker cat = WorldMarker.Find(DungeonLayout.CatSpot);
                    if (cat == null) return;
                    if (!here.Any(o => (o.Player.transform.position - cat.transform.position).sqrMagnitude < 13f * 13f)) return;
                    b.stage = Basement.Waves; b.wave = 0; b.nextWave = t + 3f; b.emptySince = -1f;
                    DungeonSay(cat.transform.position, "The room is very quiet. Then, under the flagstones, something scrapes. And again, in a different place. The floor is full of the dead, and they have heard you.", 80f);
                    Log("basement wakes");
                    return;
                }
                case Basement.Waves:
                    if (Abandoned(b, here)) return;
                    if (b.adds.Count > 0 || t < b.nextWave) return;
                    if (b.wave >= BasementWaves)
                    {
                        SpawnCat(b);
                        return;
                    }
                    b.wave++;
                    SpawnWave(b, here);
                    b.nextWave = t + 5f;
                    return;
                case Basement.Cat:
                    if (b.ezra == null || b.ezra.Mind == Npc.State.Dead) { ResetBasement(b, 30f); return; }
                    if (here.Count == 0) { if (b.emptySince < 0) b.emptySince = t; if (t - b.emptySince > 120f) ResetBasement(b, 5f); }
                    else b.emptySince = -1f;
                    return;
                case Basement.Fight:
                    if (b.ezra == null || b.ezra.Mind == Npc.State.Dead) { ResetBasement(b, 60f); return; }
                    return;   // the brain runs the fight
                case Basement.Caught:
                    if (t >= b.leaveAt)
                    {
                        if (b.ezra != null)
                        {
                            DungeonSay(b.ezra.transform.position, "You look back and the woman is not there. Nobody passed you on the stairs. Somewhere above, very faintly, a cat is washing.", 80f);
                            if (b.ezra.IsServerInitialized) b.ezra.Despawn();
                        }
                        b.ezra = null;
                        b.stage = Basement.Gone;
                        b.wakeAt = t + EzraRespawnSeconds;
                        Log("ezra leaves");
                    }
                    return;
                case Basement.Gone:
                    if (t >= b.wakeAt) { b.stage = Basement.Idle; Log("basement can wake again"); }
                    return;
            }
        }

        /// <summary>Everyone left or died during the waves: the dead lie back down.</summary>
        bool Abandoned(EzraState b, List<Session> here)
        {
            if (here.Count > 0) { b.emptySince = -1f; return false; }
            if (b.emptySince < 0) b.emptySince = Time.time;
            if (Time.time - b.emptySince < 20f) return false;
            ResetBasement(b, 10f);
            return true;
        }

        void ResetBasement(EzraState b, float wait)
        {
            ClearList(b.adds);
            if (b.ezra != null && b.ezra.IsServerInitialized && b.ezra.Mind != Npc.State.Dead) b.ezra.Despawn();
            b.ezra = null;
            b.slamming = b.unmaking = false;
            b.stage = Basement.Gone;
            b.wakeAt = Time.time + wait;
            Log("basement resets");
        }

        const int BasementWaves = 4;

        void SpawnWave(EzraState b, List<Session> here)
        {
            var points = new List<Vector3>();
            foreach (HouseLayout.Place pl in HouseLayout.Places)
                if (pl.name == "grave") points.Add(DungeonLayout.Floors[pl.floor].World(pl.x, pl.y, pl.z));
            if (points.Count == 0) return;
            // Bruce 12-13: no crowd control yet, so never a horde. One or two more than there are of
            // you (2 for a pair or less, at most 4), and the next wave only once this one is down.
            int count = Mathf.Clamp(here.Count + 1, 2, 4);
            string[] kinds = b.wave == 1 ? new[] { "bone_minion" } : b.wave == 2 ? new[] { "bone_minion", "bone_archer" } : new[] { "bone_minion", "bone_guard", "bone_archer" };
            for (int i = 0; i < count; i++)
            {
                EnemyDef def = data.Enemy(kinds[i % kinds.Length]);
                if (def == null) continue;
                Vector3 p = points[Random.Range(0, points.Count)] + new Vector3(Random.Range(-1.2f, 1.2f), 0, Random.Range(-1.2f, 1.2f));
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                Npc a = SpawnNpc(def, Random.Range(5, 7), p, null, "basement_wave");   // the basement is 5-6 (Bruce 12-14)
                b.adds.Add(a);
                if (here.Count > 0) a.AddHate(CombatantOf(here[Random.Range(0, here.Count)]), 2f, false);
            }
            string line = b.wave == 1 ? "The flagstones lift. The first of them climb out, slow, as if they have been asleep a long time."
                : b.wave == 2 ? "More of them. Some of these were archers once, and their hands remember."
                : b.wave == 3 ? "The whole floor heaves. These ones still wear their armour."
                : "Every flagstone left goes over at once. Whatever is still down there is coming up now.";
            DungeonSay(points[0], $"{line} (Wave {b.wave} of {BasementWaves}.)", 80f);
            Log($"basement wave {b.wave}: {count}");
        }

        void SpawnCat(EzraState b)
        {
            WorldMarker spot = WorldMarker.Find(DungeonLayout.CatSpot);
            EnemyDef def = data.Enemy(EzraId);
            if (spot == null || def == null) { ResetBasement(b, 60f); return; }
            Vector3 p = spot.transform.position;
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
            Npc e = SpawnNpc(def, 7, p, null, null, "a grey cat");   // Ezra is level 7 (Bruce 12-14; was 10)
            e.Form.Value = "cat";
            b.ezra = e;
            b.formStage = -1;
            b.stage = Basement.Cat;
            b.emptySince = -1f;
            e.Brain = npc => EzraBrain(npc, b);
            DungeonSay(p, "The last of the dead falls apart and stays down. In the quiet, a grey cat walks out from between the bones, sits down in the middle of the floor, and starts washing a paw, as if none of this had anything to do with her.", 80f);
            Log("the cat appears");
        }

        /// <summary>The cat stops washing.</summary>
        void Wake(EzraState b, Session who)
        {
            Npc e = b.ezra;
            if (e == null || b.stage != Basement.Cat) return;
            b.stage = Basement.Fight;
            b.formStage = 0;
            b.baseGear = e.Combatant.Gear;
            e.Vitals.Floor = Mathf.Max(1, Mathf.CeilToInt(e.Vitals.MaxHealth.Value * 0.05f));
            e.Form.Value = "robe";
            e.NameOverride.Value = "Ezra";
            float t = Time.time;
            b.nextRaise = t + 12f; b.nextSlam = b.nextBolt = b.nextUnmaking = 0f;
            DungeonSay(e.transform.position, "The cat looks at you a moment too long. Then it stands up, and keeps on standing up, and the grey of it runs like water into a long torn gown that does not reach the floor, because she does not either. Two red eyes open, and a ring of iron hangs behind her head with nothing holding it. A woman's voice, bored: \"You came all this way to pet the cat?\"", 80f);
            foreach (Session o in InDeep()) e.AddHate(CombatantOf(o), o == who ? 5f : 1f, false);
            Log($"{who?.Name} wakes ezra");
        }

        bool EzraBrain(Npc e, EzraState b)
        {
            float t = Time.time;
            if (e.Mind == Npc.State.Dead) return false;
            if (b.stage == Basement.Cat)
            {
                // Anyone who hurts the cat finds out what it is.
                if (e.Hate.Count > 0)
                {
                    Session who = e.Hate.Keys.Where(c => c != null && c.IsPlayer).Select(c => SessionOf(c)).FirstOrDefault();
                    Wake(b, who);
                    return false;
                }
                e.Combatant.Attacking.Value = false;
                e.Hold();
                return true;
            }
            if (b.stage == Basement.Caught)
            {
                e.Combatant.Attacking.Value = false;
                e.Combatant.SetTarget(null);
                e.Hold();
                return true;
            }
            if (b.stage != Basement.Fight) return true;
            if (e.Mind != Npc.State.Engaged)
            {
                // Wiped, or everyone ran: she goes back to being a cat that isn't there.
                Log($"ezra disengages at {e.Vitals.HealthFraction:P0}");
                ResetBasement(b, 60f);
                return true;
            }
            b.adds.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);
            float frac = e.Vitals.HealthFraction;

            // At the floor (5%) she is caught. A little slack over it: her in-combat regeneration can tick
            // a point or two back between the blow that floored her and this check, and then nothing
            // could ever bring her lower (seen in the play test: the fight went on at 5%).
            if (e.Vitals.Health.Value <= e.Vitals.Floor + Mathf.CeilToInt(e.Vitals.MaxHealth.Value * 0.005f)) { Catch(e, b); return true; }
            int want = frac > 0.66f ? 0 : frac > 0.33f ? 1 : 2;
            if (want > b.formStage) Reform(e, b, want);

            switch (b.formStage)
            {
                case 0:
                    if (t >= b.nextRaise)
                    {
                        b.nextRaise = t + 18f;
                        // Tops up to two risen at a time, never more.
                        int up = RaiseDead(e, b.adds, 2, "bone_minion", 5, 7f);
                        if (up > 0) DungeonSay(e.transform.position, up == 1 ? "Ezra lifts one empty sleeve. One of the dead stands up out of the floor behind her." : "Ezra lifts one empty sleeve. Two of the dead stand up out of the floor behind her.", 60f);
                    }
                    return false;
                case 1:
                    if (b.slamming)
                    {
                        e.Combatant.Attacking.Value = false;
                        e.Hold();
                        if (t < b.windupEnds) return true;
                        b.slamming = false;
                        e.Fx.Remove(EffectIds.WindupBeam);
                        Slam(e, b);
                        e.Combatant.Attacking.Value = true;
                        return false;
                    }
                    if (t >= b.nextSlam)
                    {
                        b.nextSlam = t + 12f;
                        b.slamming = true;
                        b.windupEnds = t + 2.5f;
                        e.Fx.Add(EffectIds.WindupBeam, 1f, 2.5f);
                        DungeonSay(e.transform.position, "The golem lifts both fists over its head. (Get out from under it: 2.5 seconds!)", 60f);
                        return true;
                    }
                    return false;
                default:
                    // The eyes again, and now she doesn't bother with hands: she stands and casts.
                    e.Combatant.Attacking.Value = false;
                    e.Hold();
                    if (b.unmaking)
                    {
                        if (t < b.windupEnds) return true;
                        b.unmaking = false;
                        e.Fx.Remove(EffectIds.WindupBeam);
                        Unmaking(e);
                        return true;
                    }
                    if (t >= b.nextUnmaking)
                    {
                        b.nextUnmaking = t + 20f;
                        b.unmaking = true;
                        b.windupEnds = t + 4f;
                        e.Fx.Add(EffectIds.WindupBeam, 1f, 4f);
                        DungeonSay(e.transform.position, "Ezra's robe goes still, and the air around her goes thin and wrong: she is Readying the Unmaking. 4 seconds. (Snare or stun her to break it, or get more than 12 m away!)", 60f);
                        return true;
                    }
                    if (t >= b.nextBolt)
                    {
                        b.nextBolt = t + 4f;
                        Bolt(e);
                    }
                    return true;
            }
        }

        void Reform(Npc e, EzraState b, int stage)
        {
            b.formStage = stage;
            b.slamming = b.unmaking = false;
            e.Fx.Remove(EffectIds.WindupBeam);
            CombatGear g = b.baseGear;
            if (stage == 1)
            {
                e.Form.Value = "golem";
                g.Min = Mathf.RoundToInt(g.Min * 2.6f); g.Max = Mathf.RoundToInt(g.Max * 2.6f);
                g.Delay = 5f; g.Armour = 2000; g.Range += 0.8f; g.Parry = false;
                e.Combatant.Gear = g;
                e.Fx.Add("vulnerable", -0.5f, 0f);       // takes half damage from everything, on top of the armour cap
                e.Fx.Add(EffectIds.Slow, 0.55f, 0f);
                b.nextSlam = Time.time + 6f;
                DungeonSay(e.transform.position, "Ezra folds in on herself. The robe goes grey, then hard, then it is stone: a golem twice your height, moss in the cracks, two red slits for eyes. Your blows ring off it. It is slow. It does not need to be fast.", 80f);
                Log("ezra becomes the golem");
            }
            else
            {
                e.Form.Value = "robe";
                e.Combatant.Gear = b.baseGear;
                e.Fx.Remove("vulnerable");
                e.Fx.Remove(EffectIds.Slow);
                b.nextBolt = Time.time + 2f; b.nextUnmaking = Time.time + 8f;
                DungeonSay(e.transform.position, "The stone cracks down the middle and there is nothing inside it but the robe, and the eyes, and they are angry now. \"Fine. The hard way.\" The air starts to hum.", 80f);
                Log("ezra returns to the robe, casting");
            }
        }

        /// <summary>Golem: both fists down on everyone within 5 m in front or beside it.</summary>
        void Slam(Npc e, EzraState b)
        {
            int hit = 0;
            foreach (Session o in Playing)
            {
                if (o.Vitals.Dead.Value) continue;
                Vector3 d = o.Player.transform.position - e.transform.position; d.y = 0;
                if (d.magnitude > 5f || Mathf.Abs(o.Player.transform.position.y - e.transform.position.y) > 3f) continue;
                int dmg = Mathf.RoundToInt(Roll(e, 2.2f) * (1f - Mathf.Clamp(CombatantOf(o).Gear.Armour / 400f, 0f, 0.4f)));
                o.Vitals.TakeDamage(dmg, e.gameObject);
                Tell(o, $"The golem's fists come down. You take {dmg}.", ChatKind.Combat);
                hit++;
            }
            if (hit == 0) DungeonSay(e.transform.position, "The golem's fists come down on empty stone and crack the floor.", 40f);
        }

        /// <summary>Robe, casting: a bolt at someone she hates, not always the one in front of her.</summary>
        void Bolt(Npc e)
        {
            Session who = HatedPlayers(e).Where(o => (o.Player.transform.position - e.transform.position).sqrMagnitude < 30f * 30f)
                .Where(o => Combatant.Sees(e.Combatant, CombatantOf(o)))
                .OrderBy(_ => Random.value).FirstOrDefault();
            if (who == null) return;
            Combatant me = e.Combatant, them = CombatantOf(who);
            int dmg = Mathf.Max(1, Mathf.RoundToInt(CombatRules.ResistedDamage(me, them, Roll(e, 1.2f), DamageType.Nanite, false)));
            them.ReceiveDamage(me, dmg, DamageType.Nanite);
            Tell(who, $"Ezra looks at you, only looks, and it hurts: {dmg}.", ChatKind.Combat);
        }

        void Unmaking(Npc e)
        {
            int hit = 0;
            foreach (Session o in Playing)
            {
                if (o.Vitals.Dead.Value || (o.Player.transform.position - e.transform.position).sqrMagnitude > 12f * 12f) continue;
                Combatant them = CombatantOf(o);
                int dmg = Mathf.Max(1, Mathf.RoundToInt(CombatRules.ResistedDamage(e.Combatant, them, Roll(e, 3f), DamageType.Nanite, false)));
                them.ReceiveDamage(e.Combatant, dmg, DamageType.Nanite);
                Tell(o, $"For a moment you are not entirely there. The Unmaking takes {dmg} from you.", ChatKind.Combat);
                hit++;
            }
            DungeonSay(e.transform.position, hit > 0 ? $"The Unmaking goes through {hit} of you like a draught through a house." : "The Unmaking passes over empty floor.", 60f);
            Log($"ezra unmaking hits {hit}");
        }

        /// <summary>An Electronics stun or snare breaks a Readying (Ezra's Unmaking, the Librarian's Recital).</summary>
        bool DungeonInterrupt(Session s, Combatant target, AbilityDef d)
        {
            if (target.Npc == null || d.expertise != "electronics") return false;
            if (basement.ezra == target.Npc && basement.unmaking)
            {
                basement.unmaking = false;
                target.Fx.Remove(EffectIds.WindupBeam);
                DungeonSay(target.transform.position, $"{s.Name}'s {d.displayName} catches Ezra mid-word. The air stops humming. The red eyes narrow.", 60f);
                Log($"{s.Name} interrupts the unmaking");
                return true;
            }
            if (librarians.TryGetValue(target.Npc, out LibrarianState st) && st.reciting)
            {
                st.reciting = false;
                target.Fx.Remove(EffectIds.WindupBeam);
                target.Attacking.Value = true;
                DungeonSay(target.transform.position, $"{s.Name}'s {d.displayName} makes the Librarian lose his place. He glares, and starts hunting for the line.", 40f);
                return true;
            }
            return false;
        }

        /// <summary>5%: she cannot go lower. The fight is over; she is caught.</summary>
        void Catch(Npc e, EzraState b)
        {
            b.stage = Basement.Caught;
            b.formStage = 3;
            b.slamming = b.unmaking = false;
            b.leaveAt = Time.time + EzraLingerSeconds;
            ClearList(b.adds);
            e.Fx.Remove(EffectIds.WindupBeam);
            e.Fx.Remove("vulnerable");
            e.Fx.Remove(EffectIds.Slow);
            e.Combatant.Gear = b.baseGear;
            e.Combatant.Attacking.Value = false;
            e.Combatant.SetTarget(null);
            e.Form.Value = "woman";
            e.NameOverride.Value = "Ezra";
            DungeonSay(e.transform.position, "The robe empties and falls, and there is a woman on the floor where it was: barefoot on the wet stone, breathing hard, one hand up. \"Stop. Stop! ...Stop. That's enough.\"", 80f);

            // The kill, as if she had died: XP and her loot for the group, and they remember it.
            foreach (Combatant c in e.Hate.Keys.Where(c => c != null && c.IsPlayer).ToList())
            {
                Session m = SessionOf(c);
                if (m == null || m.Vitals.Dead.Value) continue;
                SetFlag(m, "ezra_caught", "1");
                Tell(m, "You have caught Ezra. Talk to her (E).", ChatKind.Story);
                WendzOnEzraCaught(m);
            }
            OnNpcKilled(e, null);
            CrawlEzraCaught();
            Log("ezra is caught");
        }

        /// <summary>Raises the dead until <paramref name="cap"/> of the caster's risen are up; returns how many rose.</summary>
        int RaiseDead(Npc caster, List<Npc> into, int cap, string id, int level, float radius)
        {
            EnemyDef def = data.Enemy(id);
            if (def == null) return 0;
            into.RemoveAll(a => a == null || a.Mind == Npc.State.Dead);
            int count = cap - into.Count;
            if (count <= 0) return 0;
            var players = caster.Hate.Keys.Where(c => c != null && c.Alive && c.IsPlayer).ToList();
            for (int i = 0; i < count; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * radius;
                Vector3 p = caster.transform.position + new Vector3(r.x, 0, r.y);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                else p = caster.transform.position;
                Npc a = SpawnNpc(def, Mathf.Max(1, level), p, null, null);
                into.Add(a);
                if (players.Count > 0) a.AddHate(players[Random.Range(0, players.Count)], 3f, false);
            }
            return count;
        }

        void ClearList(List<Npc> list)
        {
            foreach (Npc a in list) if (a != null && a.Mind != Npc.State.Dead && a.IsServerInitialized) a.Despawn();
            list.Clear();
        }

        IEnumerable<Session> HatedPlayers(Npc n) => n.Hate.Keys.Where(c => c != null && c.IsPlayer && c.Alive).Select(c => SessionOf(c)).Where(s => s != null);

        static int Roll(Npc n, float scale) =>
            Mathf.RoundToInt(Random.Range(n.Def.damageMin, n.Def.damageMax + 1) * CombatRules.NpcDamageScale(n.Level.Value) * scale);

        // ---- Talking to the cat, and to Ezra afterwards ----

        void NpcDialog(Session s, Npc n, string text, params (string id, string label)[] options)
        {
            var sb = new StringBuilder(text);
            AppendOptions(s, "npc:" + n.DefId.Value, sb, options);
            s.Actions.TargetDialog(s.Conn, $"npc:{n.DefId.Value}|{n.DisplayName}", sb.ToString());
        }

        bool TalkToNpc(Session s, IInteractable target)
        {
            if (!(target is NpcTalk nt)) return false;
            Npc n = nt.GetComponent<Npc>();
            if (n == null || !NpcTalk.Talks(n)) return true;
            if (CompanionTalk(s, n)) return true;
            NpcOpen(s, n);
            return true;
        }

        void NpcOpen(Session s, Npc n)
        {
            if (n.DefId.Value != EzraId) return;
            if (n.Form.Value == "cat")
            {
                NpcDialog(s, n, "A grey cat, sitting very upright among the bones. She stops washing and looks at you, and keeps looking.",
                    ("ezra:pet", "Here, puss. Come here."), ("ezra:what", "What are you doing down here?"), ("bye", "Leave her be."));
                return;
            }
            if (Flag(s, "ezra_caught") == null)
            {
                NpcDialog(s, n, "The woman looks through you as if you were weather. \"Not you. You weren't here.\"", ("bye", "Goodbye."));
                return;
            }
            string hello = EzraGreeting(s) ?? "";
            var asks = new List<(string, string)> { ("ezra:stone", "Why were your people at the Waking Stone?"), ("ezra:greg", "What about Greg?") };
            if (Flag(s, "note:read") != null) asks.Insert(1, ("ezra:captain", "Who is the captain?"));
            string chosen = Flag(s, "magic");
            if (chosen != null)
            {
                asks.InsertRange(0, new[] { ("ezra:who", "Who are you?"), ("ezra:what_are", "What are you?") });
                asks.Add(("bye", "Goodbye."));
                NpcDialog(s, n, hello + $"\"You chose {Cap(chosen)}. You don't get to choose twice. Nobody does. Not even me.\"", asks.ToArray());
                return;
            }
            asks.InsertRange(0, new[] { ("ezra:ask:life", "Teach me Life."), ("ezra:ask:death", "Teach me Death."), ("ezra:ask:pain", "Teach me Pain."), ("ezra:who", "Who are you?"), ("ezra:what_are", "What are you?") });
            asks.Add(("bye", "Not now."));
            NpcDialog(s, n, hello + "The woman sits on the wet stone with her knees drawn up. A face you would forget in a crowd, and eyes that are very, very steady. \"All right. You've made your point. You want what they think I have.\" She doesn't seem to need to breathe between sentences. \"I'll teach you one. One. Life, Death or Pain. Choose like it matters.\"",
                asks.ToArray());
        }

        static string MagicLine(string school) => school switch
        {
            "life" => "\"Life. Everybody's first guess. Keeping something going after it ought to stop. You'd be surprised what that costs.\"",
            "death" => "\"Death. The honest one. Down here it isn't an ending, it's a door that swings both ways. You'd learn which way.\"",
            _ => "\"Pain. Nobody ever says it out loud. Pain is just a message. I'd teach you to send it.\"",
        };

        bool NpcChoice(Session s, string talker, string option)
        {
            if (!talker.StartsWith("npc:")) return false;
            if (!(Interactables.Find(talker) is NpcTalk nt)) return true;
            Npc n = nt.GetComponent<Npc>();
            if (n == null || !NpcTalk.Talks(n) || Flat(n.transform.position - s.Player.transform.position) > nt.Range + 2.5f) return true;
            if (option == "bye") return true;
            if (option == "back") { NpcOpen(s, n); return true; }
            if (n.DefId.Value != EzraId) return true;

            if (n.Form.Value == "cat")
            {
                if (option == "ezra:pet" || option == "ezra:what") Wake(basement, s);
                return true;
            }
            if (option == "ezra:who")
            {
                NpcDialog(s, n, "\"Ezra. One of the first to wake on the bank, they say. They say a lot of things.\" She almost smiles. \"The ones upstairs think I'm their prophet. I let them. It keeps them busy.\"", ("back", "Back"), ("bye", "Goodbye."));
                return true;
            }
            if (option == "ezra:what_are")
            {
                NpcDialog(s, n, "\"Tired.\" For a moment her face does nothing at all, like a picture between frames, and then she is a woman again, scratching her ankle. \"Next question.\"", ("back", "Back"), ("bye", "Goodbye."));
                if (Flag(s, "slip:ezra") == null) AddWrong(s, "ezra_face", "Ezra", PlaceName(s.Player.transform.position), "Ezra's face stopped, for a moment, like a picture.");   // slip:ezra: characters from before 12-23
                return true;
            }
            if (Flag(s, "ezra_caught") != null && EzraStoryChoice(s, n, option)) return true;
            if (Flag(s, "ezra_caught") == null || Flag(s, "magic") != null) { NpcOpen(s, n); return true; }
            if (option.StartsWith("ezra:ask:"))
            {
                string school = option.Substring(9);
                if (System.Array.IndexOf(MagicSchools, school) < 0) return true;
                NpcDialog(s, n, MagicLine(school) + " \"Sure? There is no taking it back.\"", ($"ezra:take:{school}", $"Yes. Teach me {Cap(school)}."), ("back", "Let me think."));
                return true;
            }
            if (option.StartsWith("ezra:take:"))
            {
                string school = option.Substring(10);
                if (System.Array.IndexOf(MagicSchools, school) < 0) return true;
                SetFlag(s, "magic", school);
                SetFlag(s, "magic_from", "ezra");
                NpcDialog(s, n, $"She takes your hand. Hers is neither warm nor cold. \"{Cap(school)}, then.\" She says one word you don't catch, and something in the back of your head clicks, like a door shutting somewhere far off in a big house. \"That's the first lesson. You won't feel it yet. When you do, come and find me. You won't.\"", ("bye", "Goodbye."));
                Toast(s, $"Ezra will teach you {Cap(school)}.");
                Tell(s, $"You chose {Cap(school)}. Something was put in you, a long way down, and it is waiting.", ChatKind.Story);
                Log($"{s.Name} chooses {school} from ezra");
                Save(s, "magic choice");
                SendState(s);   // the Special tab of the character sheet shows it
                return true;
            }
            return true;
        }

        // ---- Kills ----

        static readonly string[] HintBooks = { "hint_book_stones", "hint_book_river", "hint_book_ezra", "hint_book_lab", "hint_book_eyes" };
        static readonly string[] LibrarianRares = { "reading_glass", "archivist_robe" };
        static readonly string[] EzraRares = { "ezra_needle", "stone_heart", "watcher_hood", "grey_collar" };
        // Ultra rares: one roll per kill, shared by the group the same way as the rares.
        const float LibrarianUltraChance = 0.05f, EzraUltraChance = 0.08f;
        static readonly string[] LibrarianUltras = { "the_index" };
        static readonly string[] EzraUltras = { "catching_rod", "first_eye" };

        void DungeonOnKill(Session owner, List<Session> members, Npc npc)
        {
            string id = npc.DefId.Value;
            HouseOnKill(members, npc);
            if (id == LibrarianId)
            {
                foreach (Session m in members)
                {
                    SetFlag(m, "phrase:open_up", "1");
                    if (CountItem(m, "phrase_list") == 0) AddItem(m, "phrase_list", 1);
                    Toast(m, "Among the Librarian's papers: a list of phrases. One of them is for a door: \"Open up.\"");
                }
                foreach (string book in HintBooks.OrderBy(_ => Random.value).Take(Random.Range(1, 3)))
                {
                    Session who = members[Random.Range(0, members.Count)];
                    AddItem(who, book, 1);
                }
                RollRare(members, LibrarianRares, 1);
                if (Random.value < LibrarianUltraChance) RollRare(members, LibrarianUltras, 1);
                Log($"librarian falls to {string.Join(", ", members.Select(m => m.Name))}");
            }
            else if (id == EzraId)
            {
                RollRare(members, EzraRares, Random.Range(2, 4));
                if (Random.value < EzraUltraChance) RollRare(members, EzraUltras, 1);
                foreach (Session o in Playing) Tell(o, $"Somewhere under the Reborn house, {owner.Name}'s group has caught something the Reborn would rather nobody caught.", ChatKind.Story);
            }
        }

        /// <summary>Need or greed for boss rares (need: you can wear it and it beats what you have on).</summary>
        void RollRare(List<Session> members, string[] pool, int count)
        {
            foreach (string id in pool.OrderBy(_ => Random.value).Take(count))
            {
                ItemDef d = data.Item(id);
                if (d == null) continue;
                var rolls = members.Select(m => (m, need: Needs(m, d), roll: Random.Range(1, 101))).ToList();
                var winner = rolls.OrderByDescending(r => r.need).ThenByDescending(r => r.roll).First();
                foreach (Session m in members)
                    Tell(m, $"{d.displayName}: " + string.Join(", ", rolls.Select(r => $"{r.m.Name} {(r.need ? "need" : "greed")} {r.roll}")) + $". {winner.m.Name} wins it.", ChatKind.Loot);
                AddItem(winner.m, id, 1);
                if (d.ultra) TellAll($"{winner.m.Name} has found {AOrAn(d.displayName)}, an ultra rare!", ChatKind.Loot);
                Log($"dungeon loot {id} -> {winner.m.Name}");
            }
        }

        // ---- Places ----

        static readonly (string id, string title, string first, string log)[] DungeonCurios =
        {
            ("curio_house_hall", "The entrance hall",
             "The door shuts behind you without being pushed. A hall two floors high, a stair, a stopped clock, and a chandelier with every candle lit and none of them any shorter than the rest. Somebody is playing a piano, two rooms away.",
             "Nobody has walked in this hall enough to wear the floor. The carpet is new. The dust on it is new too: it lies as evenly as paint."),
            ("curio_house_dining", "The dining room",
             "A table laid for ten. The bread is warm. The candles are lit, the wine is poured, and not one of the chairs has ever been pulled out. There are cards at the places. One of them has your name on it.",
             "They were expecting you, or somebody told the room to."),
            ("curio_house_music", "The music room",
             "It was playing until you came through the door. Now the lid is up, the candle on it is burning, and there is nobody on the stool. The last note is still going.",
             "The piano plays when nobody is in the room to hear it. You have checked. It always knows."),
            ("curio_house_hunt", "The hunt room",
             "Heads on the walls. A stag, near enough. Something with a stag's horns and a cat's jaw. Something with its eyes on the wrong way up. Whoever mounted them had been told about animals.",
             "None of the animals on those walls have ever lived in this valley. You are not sure any of them have ever lived."),
            ("curio_house_servants", "The servants' hall",
             "Two long tables, twenty wooden bowls, all clean. Above the door, ten brass bells on springs, one for each room. One of them is still swinging. It says NURSERY.",
             "The bells in the servants' hall ring for rooms nobody is in."),
            ("curio_house_chapel", "The chapel",
             "You are on your feet before you have finished falling. Benches, a stone table, candles, and over the table a ring of iron with two red lamps in it, set a face's width apart. The pews are worn by knees.",
             "The Reborn pray to a pair of eyes in a ring. You have seen that somewhere, or you are going to."),
            ("curio_house_gallery", "The portrait gallery",
             "Sixteen portraits in gold frames, forty paces of them. You know that face: the woman by the fire at the stone, in a high white ruff. The stranger who came up out of the water next to you is here in a lace collar, painted by somebody who died, by the look of the varnish, two hundred years ago.",
             "Everyone you have met on this river is hanging in the Reborn's gallery, in the clothes of some other century. There are hooks at the far end with nothing on them yet."),
            ("curio_house_nursery", "The nursery",
             "A cot, a rug, a dolls' house, and a ball, a rocking horse and a doll in a small chair. No child has ever been born on this river. Someone has turned down the blanket.",
             "In the dolls' house there is a very small nursery, and in the nursery there is a dolls' house."),
            ("curio_house_sick", "The sickroom",
             "Seven beds, made so tight you could bounce a coin. Seven pairs of slippers. In a place where dying is over by morning, somebody has built a room for being ill in.",
             "The Reborn keep a ward. They don't seem to know what one is for."),
            ("curio_house_nursery2", "The nursery, again",
             "You came up a floor. You are certain that you came up a floor. The cot, the rug, the dolls' house, the ball, the horse, the doll in the small chair.",
             "One room, twice. The windows look out on the other side of the house, and the light in them is the same light."),
            ("curio_dungeon_stacks", "The library",
             "Shelves twice your height, and every one of them full. Someone has dusted them. In the middle, under the only good lamp, a man sits reading and does not look up, and you have the feeling that you are what is on the page.",
             "A library in a house of people who say they can't read the old tongues. The Librarian keeps it, and he does not like visitors. Half the books have the same first chapter."),
            ("curio_house_map", "The map room",
             "The whole valley on a table, wall to wall, with the river laid in blue glass. There is the Waking Stone. There is the Ford. Small pegs stand all along the bank, and while you are looking at it one of them falls over.",
             "The Reborn's map shows a pin for everyone on the river. The estate is not on it. There is only a clean square, where one would go."),
            ("curio_house_still", "The still room",
             "Nothing in here has finished falling. A chair, a jug, a cup with the tea coming out of it in a long brown rope, forty books. You push one with a finger. It lets you, and then it goes back.",
             "They stopped a room. Not the people in it: there was nobody in it. They were practising."),
            ("curio_house_clock", "The clock room",
             "Wheels as tall as you are, all of them turning, and none of them touching. The three great faces glow from behind. The hands have not moved since you first saw them from the river, and the whole room is ticking.",
             "The tower clock is driven by nothing and tells nothing. What stood guard over it was only holding still, like the rest."),
            ("curio_dungeon_lab", "The workroom",
             "Tables in rows, and on the tables, people. Not dead: not anything. Their chests do not move. In the vats the water glows the colour of the Reborn's eyes, and overhead the roots of the tree in the court have come down through the roof to drink.",
             "This is where the Reborn's dead go between dying and waking. Somebody here has learned to catch them on the way."),
            ("curio_house_water", "The still water",
             "A black room, and boards laid over black water from this side to the other, a hundred of them. You kneel and look along the surface. The torches are in the water, upside down. So are some of the boards.",
             "Only what is really there has a reflection. The rest of it is a picture. You have started looking for reflections in other places too."),
            ("curio_dungeon_basement", "The deep room",
             "A round room, as high as a church, with pillars standing in a ring. The flagstones between them have been lifted and put back. It smells of old stone and, faintly, of cat.",
             "The bottom of the Reborn house. The floor is full of the dead, and they do not stay buried. Whatever the Reborn worship lives down here, and it was here before them."),
        };

        static IEnumerable<(string id, string title, string first, string log)> AllCurios => Curios.Concat(DungeonCurios);

        // ---- Testing ----

        /// <summary>Dev: /dng [0-3 | room <id> | key | hill | out | lab | ezra | words | forget | waves | cat | phase n | reset]</summary>
        bool DungeonCommand(Session s, string cmd, string[] p)
        {
            if (!devMode || cmd != "dng") return false;
            string a = p.Length > 1 ? p[1] : "0";
            WorldMarker m;
            switch (a)
            {
                case "0": case "1": case "2": case "3":
                    m = WorldMarker.Find(DungeonLayout.Landing(int.Parse(a)));
                    if (m != null) Teleport(s, m.transform.position + Vector3.up * 0.2f, 0);
                    else Tell(s, "No such landing (build the world).");
                    return true;
                case "hill":
                case "out":
                    m = WorldMarker.Find(DungeonLayout.HillLanding);
                    if (m != null) Teleport(s, m.transform.position + Vector3.up * 0.2f, 0);
                    return true;
                case "room":   // into the middle of any room, by its id (HouseLayout.Data.cs), or a point in it: /dng room hall 0.5 0.8
                {
                    if (p.Length < 3 || HouseLayout.Find(p[2]) == null) { Tell(s, "Rooms: " + string.Join(", ", HouseLayout.Rooms.Select(r => r.id))); return true; }
                    float u = p.Length > 4 && float.TryParse(p[3], out float pu) ? pu : 0.5f, w = p.Length > 4 && float.TryParse(p[4], out float pv) ? pv : 0.5f;
                    Teleport(s, DungeonLayout.In(p[2], u, w) + Vector3.up * 0.2f, 0f);
                    return true;
                }
                case "key":
                    SetFlag(s, "estate:" + EstateState.Key, "1"); SendState(s);
                    Tell(s, "You have the hearth key.");
                    return true;
                case "ezra":   // stand a few steps from where the cat sits
                    m = WorldMarker.Find(DungeonLayout.CatSpot);
                    if (m != null) Teleport(s, m.transform.position + Vector3.forward * 4f + Vector3.up * 0.2f, 180f);
                    return true;
                case "lab":
                    m = WorldMarker.Find(DungeonLayout.LabInside);
                    if (m != null) Teleport(s, m.transform.position + Vector3.up * 0.2f, 0);
                    return true;
                case "words":
                    SetFlag(s, "phrase:open_up", "1");
                    Tell(s, "You know the words for the iron door.");
                    return true;
                case "forget":
                    SetFlag(s, "phrase:open_up", null); SetFlag(s, "magic", null); SetFlag(s, "magic_from", null); SetFlag(s, "ezra_caught", null);
                    foreach (string what in new[] { EstateState.Key, EstateState.Hearth }) SetFlag(s, "estate:" + what, null);
                    foreach (string what in new[] { "ball", "horse", "doll", "moved_up", "moved_down", "told" }) SetFlag(s, "toy:" + what, null);
                    SetFlag(s, "closet", null); SendState(s);
                    Tell(s, "Forgot the house, the door's words, Ezra and the magic choice.");
                    return true;
                case "waves":
                    ClearList(basement.adds);
                    basement.stage = Basement.Waves; basement.wave = BasementWaves; basement.nextWave = 0;
                    return true;
                case "cat":
                    ResetBasement(basement, 0f);
                    basement.stage = Basement.Waves; basement.wave = BasementWaves; basement.nextWave = 0;
                    return true;
                case "phase":
                {
                    Npc e = basement.ezra;
                    if (e == null || basement.stage != Basement.Fight) { Tell(s, "Ezra isn't fighting."); return true; }
                    float target = p.Length > 2 && p[2] == "3" ? 0.30f : p.Length > 2 && p[2] == "4" ? 0.04f : 0.64f;
                    int dmg = e.Vitals.Health.Value - Mathf.CeilToInt(e.Vitals.MaxHealth.Value * target);
                    if (dmg > 0) e.Vitals.TakeDamage(dmg, s.Player.gameObject);
                    return true;
                }
                case "reset":
                    ResetBasement(basement, 0f);
                    Tell(s, "The basement resets.");
                    return true;
            }
            Tell(s, "/dng 0|1|2 (landings), hill, lab, ezra, words, forget, waves, cat, phase 2|3|4, reset");
            return true;
        }
    }
}
