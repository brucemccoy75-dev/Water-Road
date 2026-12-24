using System.Collections;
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
    /// Ruth's welcome and the Inventor's first hour (Bruce 12-20).
    ///
    /// She speaks first, as soon as the arrival flight hands over: "remain calm", where am I or the
    /// computer, what this place is, then "three words" - Strength, Aggression, Loyalty (Warrior) or
    /// Wisdom, Curiosity, Tinkering (Inventor) - and that answer is the class. The stone then gives the
    /// kit without asking. An Inventor goes on through her tutorial, steps of the "Where Are We?" line
    /// marked only = "tut": put the kit on (she won't let you wander off), her battery and Spark on a tame
    /// boar past the stones (a camera follows the spark, SparkCam on the client), then 3 deer and 3 boar
    /// with the Ford out of bounds, then back to her for a wire baton and a level's worth of XP.
    /// The Warrior path keeps the old boar-hide step for now.
    ///
    /// Flags: ruth:w = the welcome has started; tut = on the Inventor tutorial; tut:battery = class skills
    /// held back until she gives the battery; hunt:deer / hunt:boar = kills on the hunt step; where:v =
    /// the line's step layout (2 since the tutorial steps went in).
    /// </summary>
    public sealed partial class GameServer
    {
        const string BatteryWait = "tut:battery", LineVersion = "where:v";
        public const string TutorialBoarName = "a wild boar";
        const int HuntEach = 3;
        /// <summary>Downriver past this, the hunt step turns you back (the Ford is at x 486).</summary>
        const float HuntMaxX = 455f;

        readonly Dictionary<Session, Npc> tutorialBoars = new Dictionary<Session, Npc>();
        readonly Dictionary<Session, float> welcomeAt = new Dictionary<Session, float>();

        // ---- Which steps apply ----

        static bool StepApplies(Session s, QuestStep step)
        {
            if (step.only == null) return true;
            bool tut = Flag(s, "tut") != null;
            return step.only == "tut" ? tut : step.only == "notut" ? !tut : true;
        }

        static int NextStep(Session s, QuestDef q, int from)
        {
            int i = from;
            while (i < q.steps.Length && !StepApplies(s, q.steps[i])) i++;
            return i;
        }

        static QuestStep LineStep(Session s)
        {
            QuestDef q = StoryTables.Quest(StoryTables.Line);
            int i = StepOf(s, StoryTables.Line);
            return q != null && i >= 0 && i < q.steps.Length ? q.steps[i] : null;
        }

        static string TutStep(Session s) => LineStep(s)?.id;

        /// <summary>Saves from before the tutorial steps went in: the hides and the village move up.</summary>
        void MigrateLine(Session s)
        {
            if (Flag(s, LineVersion) != null) return;
            int i = StepOf(s, StoryTables.Line);
            if (i == 2) SetFlag(s, "q:" + StoryTables.Line, "6");
            else if (i == 3) SetFlag(s, "q:" + StoryTables.Line, "7");
            if (QuestKnown(s, StoryTables.Line)) SetFlag(s, LineVersion, "2");
        }

        // ---- The welcome ----

        void RuthWelcomeSoon(Session s, float delay)
        {
            if (!WelcomePending(s)) return;
            welcomeAt[s] = Time.time + delay;
        }

        bool WelcomePending(Session s) => s?.Character != null && !HasClass(s) && StepOf(s, StoryTables.Line) == 0;

        const string WelcomeOpen = "Ruth is already kneeling beside you, one hand up, calm as a nurse.\n\n";

        /// <summary>TalkTo Ruth while the welcome is owed: her opening, or the three words if you've had it.</summary>
        bool RuthWelcomeTalk(Session s, Talker t)
        {
            if (!WelcomePending(s)) return false;
            SetFlag(s, "ruth:met", "1");
            if (Flag(s, "ruth:w") == null)
            {
                Dialog(s, t, WelcomeOpen + $"\"Welcome, {s.Name}. Breathe. Remain calm. You're safe here, and you're not the first.\"",
                    ("ruth:w:where", "\"Where am I?\""),
                    ("ruth:w:pc", "\"The computer... the screen. Was that real?\""));
                Log($"{s.Name} gets Ruth's welcome");
                return true;
            }
            ThreeWords(s, t, "Ruth smiles. \"Still with me? Good.\"\n\n");
            return true;
        }

        const string RuthExplains =
            "\"Welcome to Riverworld. That's what we call it, anyway. You died. So did all of us. And then we woke up here, on this bank, by that stone.\" " +
            "She nods at the tall stone humming at the water's edge. \"Nobody knows who built it or why. Die here and you wake at a stone again, sore but whole. " +
            "Touch one and it remembers you. This one only ever wakes new people, and I'm the one who sits beside it.\"";

        void ThreeWords(Session s, Talker t, string lead)
        {
            Dialog(s, t, lead + "She studies you for a moment, the way you'd size up a new student. \"Tell me about yourself. Three words. Don't think, just answer.\"",
                ("ruth:w:" + Classes.Warrior, "\"Strength. Aggression. Loyalty.\"  (Warrior Class)"),
                ("ruth:w:" + Classes.Inventor, "\"Wisdom. Curiosity. Tinkering.\"  (Inventor Class)"));
        }

        bool RuthWelcomeChoice(Session s, Talker t, string option)
        {
            if (!option.StartsWith("ruth:w:")) return false;
            string what = option.Substring(7);
            if (!WelcomePending(s)) { TalkTo(s, t); return true; }
            if (what == "where" || what == "pc")
            {
                SetFlag(s, "ruth:w", what);
                Log($"{s.Name} asks Ruth at the welcome: {what}");
                string lead = what == "pc" ? "Something flickers across her face. \"Everyone remembers something different about the way in. Hold on to yours.\"\n\n" : "";
                ThreeWords(s, t, lead + RuthExplains + "\n\n");
                return true;
            }
            if (!Classes.IsClass(what)) return true;
            if (what == Classes.Inventor)
            {
                // Her tutorial: the class's skills wait for her battery.
                SetFlag(s, "tut", Classes.Inventor);
                SetFlag(s, BatteryWait, "1");
            }
            ChooseClass(s, what);
            string reply = what == Classes.Warrior
                ? "\"A fighter. Good. We always need people who stand in front.\""
                : "\"A tinkerer. Then you'll hear the stone humming before anyone tells you it does. Your kind always does.\"";
            Dialog(s, t, reply + " She nods at the stone. \"Go and put your hand on it. There's a kit waiting for you.\"", ("bye", "\"All right.\""));
            QuestDef line = StoryTables.Quest(StoryTables.Line);
            if (StepOf(s, StoryTables.Line) == 0) CompleteStep(s, line);
            Save(s, "welcome");
            return true;
        }

        // ---- Ruth calls over (she "comes over": a dialog wherever you are on the bank) ----

        void RuthCalls(Session s, string text, string reply, float delay = 0f)
        {
            StartCoroutine(RuthCallsLater(s, text, reply, delay));
        }

        IEnumerator RuthCallsLater(Session s, string text, string reply, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Talker ruth = Talker.Find(RuthId);
            if (ruth == null || s?.Actions == null || s.Character == null) yield break;
            Dialog(s, ruth, text, ("bye", reply));
        }

        string RuthTutorialGreeting(Session s)
        {
            switch (TutStep(s))
            {
                case "gear": return "Ruth folds her arms. \"Gear first, love. Put on what fits: the clothes, the stick. Then we'll talk.\"\n\n(Press I to open your bag. Right click items and weapons to wear them.)";
                case "spark": return "Ruth points out past the stones. \"Go on. Walk out to the boar, past the stone's calm, focus on it, and let the battery spark.\"\n\n(Tab or click to target the boar. Spark is on your hotbar: key 1.)";
                case "hunt": return $"Ruth looks up from the fire. \"Three deer and three boar. {HuntProgress(s).Trim()} Keep this side of the Ford.\"";
            }
            return null;
        }

        // ---- Steps starting and ending ----

        void OnStepEntered(Session s, QuestDef q, QuestStep step)
        {
            if (q.id != StoryTables.Line) return;
            switch (step.id)
            {
                case "gear":
                    RuthCalls(s, "Ruth has followed you over from the fire. She looks at the bundle in your arms, then at you.\n\n" +
                        "\"Good. Now go through your kit and wear what fits. Out here it's the difference between a bruise and a burial.\"\n\n(Press I to open your bag. Right click items and weapons to wear them.)",
                        "\"I'll put it on.\"", 1.2f);
                    break;
                case "spark":
                    GiveBattery(s);
                    break;
                case "hunt":
                    SetFlag(s, "hunt:deer", "0");
                    SetFlag(s, "hunt:boar", "0");
                    RuthCalls(s, "Ruth hurries over, staring at the smoking boar, then at your hands.\n\n" +
                        $"\"Oh my. I've never seen a newcomer use the power like that. You, {s.Name}, are something.\" She gathers herself. " +
                        "\"There are more folks up the river, but it isn't safe there either. Get some practice surviving here first, with the smaller animals. " +
                        "Bring down three deer and three boar, then come back to me. I'll have a gift for you.\"",
                        "\"Three deer, three boar.\"", 4.2f);
                    break;
            }
        }

        void OnStepDone(Session s, QuestDef q, QuestStep step)
        {
            if (q.id != StoryTables.Line) return;
            if (step.id == "spark" && tutorialBoars.TryGetValue(s, out Npc b))
            {
                tutorialBoars.Remove(s);
                if (b != null && b.Vitals != null && !b.Vitals.Dead.Value) b.Despawn();
            }
            if (step.id == "reward")
            {
                AddItem(s, "copper_baton", 1, keep: true);
                int toLevel = (int)System.Math.Max(1L, Rules.XpToNext(s.Character.Level) - s.Character.Xp);
                Toast(s, "Ruth's gift: a wire baton, and a pack of experience");
                AddXp(s, toLevel, "ruth gift");
                Tell(s, "The wire baton is in your bag. Right click it to hold it.", ChatKind.Loot);
                SetFlag(s, "hunt:deer", null);
                SetFlag(s, "hunt:boar", null);
                Log($"{s.Name} takes Ruth's gift (+{toLevel} xp)");
            }
        }

        // ---- Gear ----

        static readonly string[] KitWear = { "cloth_shirt", "cloth_pants", "cloth_wraps", "sharpened_stick" };

        /// <summary>Every piece of the kit you still have is on (nothing of it left in the bag), and something is.</summary>
        bool KitOn(Session s)
        {
            bool any = false;
            foreach (string id in KitWear)
            {
                if (CountItem(s, id) > 0) return false;
                if (ItemsOf(s).Any(kv => kv.Key.StartsWith("eq:") && kv.Value.item == id)) any = true;
            }
            return any;
        }

        // ---- The battery and the boar ----

        void GiveBattery(Session s)
        {
            SetFlag(s, BatteryWait, null);
            EnsureHotbar(s);
            // Spark on key 1, as Ruth says.
            string[] bar = Hotbar(s);
            int at = System.Array.IndexOf(bar, "spark");
            if (at > 0)
            {
                string first = bar[0];
                bar[0] = "spark";
                bar[at] = first ?? "";
                SetHotbarRaw(s, bar);
            }
            SpawnTutorialBoar(s);
            RuthCalls(s, "Ruth nods at the clothes. \"Better. You look like you live here now.\" Then she digs in her apron and holds something out: a squat cell, warm, ticking faintly.\n\n" +
                "\"Lucky you, knowing so much about improvising with power sources. I only have one of these batteries, but take it. Over time you'll learn to do all kinds of things with this power. " +
                "For now, you can focus its energy to spark at others.\" She points out past the stones. \"Look at that wild boar over there. Walk out to it, past the stone's calm, focus on it, " +
                "then try your new battery out.\"\n\n(Tab or click to target the boar. Spark is on your hotbar: key 1.)",
                "\"Here goes.\"", 0.8f);
            Tell(s, "Ruth's battery hums in your hand. You can use Spark now (hotbar 1).", ChatKind.Xp);
            Log($"{s.Name} gets Ruth's battery");
            SendState(s);
        }

        Vector3 TutorialBoarSpot()
        {
            Vector3 stone = WakingStone();
            // Upriver of the stone and back from the water, out past the stone's calm (30 m: no fighting inside it),
            // away from the wild boars downriver (Boars Near A and B) so it's the one you find.
            float away = WorldLayout.RiverZ(stone.x) < stone.z ? 0f : 180f;
            return NearOnLand(stone, Monolith.SafeRadius + 14f, away + (away == 0f ? -50f : 50f));
        }

        void SpawnTutorialBoar(Session s)
        {
            if (tutorialBoars.TryGetValue(s, out Npc old) && old != null && old.Vitals != null && !old.Vitals.Dead.Value) return;
            EnemyDef def = data.Enemy("feral_boar");
            if (def == null) return;
            Vector3 at = TutorialBoarSpot();
            Npc b = SpawnNpc(def, 1, at, null, null, TutorialBoarName);
            if (b == null) return;
            b.Brain = n => true;   // it grazes where it stands and never fights back
            if (s.Player != null)
            {
                Vector3 look = s.Player.transform.position - at; look.y = 0;
                if (look.sqrMagnitude > 0.01f) b.transform.rotation = Quaternion.LookRotation(-look.normalized);
            }
            tutorialBoars[s] = b;
            Log($"{s.Name}'s tutorial boar at {at}");
        }

        Session TutorialOwner(Npc n)
        {
            foreach (var kv in tutorialBoars) if (kv.Value == n) return kv.Key;
            return null;
        }

        /// <summary>Combatant.Adjust: nothing hurts the tutorial boar but its owner's Spark, and that kills it.</summary>
        int TutorialDamage(Combatant target, Combatant attacker, int amount, DamageType type)
        {
            Npc n = target != null ? target.Npc : null;
            if (n == null || tutorialBoars.Count == 0) return amount;
            Session owner = TutorialOwner(n);
            if (owner == null) return amount;
            if (attacker != null && attacker == CombatantOf(owner) && type == DamageType.Shock)
            {
                if (boarFinish == n) return 99999;
                if (sparkedBoar.Contains(n)) return 0;   // already jerking on the end of the first one
                sparkedBoar.Add(n);
                StartCoroutine(SparkedBoar(owner, n));
                return Mathf.Max(1, Mathf.RoundToInt(n.Vitals.Health.Value * 0.55f));
            }
            Session hitter = attacker != null && attacker.Pc != null ? SessionOfPc(attacker.Pc) : null;
            if (hitter != null) Tell(hitter, hitter == owner ? "The boar barely notices. Ruth said to try the battery.  (Spark: hotbar key 1.)" : "That boar is somebody else's lesson.", ChatKind.Combat);
            return 0;
        }

        readonly HashSet<Npc> sparkedBoar = new HashSet<Npc>();
        Npc boarFinish;

        /// <summary>The first Spark (Bruce 12-23): it lands and throws the boar back, the current holds it up and shaking,
        /// and only then does it drop. The client's camera and the shaking are SparkCam's.</summary>
        IEnumerator SparkedBoar(Session s, Npc b)
        {
            Vector3 away = s.Player != null ? b.transform.position - s.Player.transform.position : b.transform.forward;
            away.y = 0f; away.Normalize();
            const float Knock = 0.3f, Thrown = 1.5f;
            for (float t = 0f; t < Knock && b != null; t += Time.deltaTime)
            {
                b.Shove(away * (Thrown * 2f * (1f - t / Knock) / Knock * Time.deltaTime));
                yield return null;
            }
            yield return new WaitForSeconds(SparkCam.ShockSeconds - Knock);
            sparkedBoar.Remove(b);
            if (b == null || b.Vitals == null || b.Vitals.Dead.Value) yield break;
            Combatant by = s.Player != null ? CombatantOf(s) : null;
            boarFinish = b;
            if (by != null) b.Combatant.ReceiveDamage(by, 99999, DamageType.Shock);
            boarFinish = null;
        }

        Session SessionOfPc(PlayerCharacter pc) => Playing.FirstOrDefault(x => x.Pc == pc);

        void TutorialOnKill(Session owner, Npc npc)
        {
            Session s = TutorialOwner(npc);
            if (s == null) return;
            tutorialBoars.Remove(s);
            if (TutStep(s) != "spark") return;
            AddXp(s, 40, "first spark");
            Log($"{s.Name} sparks the tutorial boar");
            CompleteStep(s, StoryTables.Quest(StoryTables.Line), false);
        }

        // ---- The hunt ----

        void HuntKill(Session s, QuestDef q, string enemy)
        {
            string key = enemy == "deer" ? "hunt:deer" : enemy == "feral_boar" ? "hunt:boar" : null;
            if (key == null) return;
            int.TryParse(Flag(s, key), out int n);
            if (n >= HuntEach) return;
            SetFlag(s, key, (n + 1).ToString());
            int deer = HuntCount(s, "hunt:deer"), boar = HuntCount(s, "hunt:boar");
            if (deer >= HuntEach && boar >= HuntEach) { CompleteStep(s, q, false); return; }
            Tell(s, $"{q.title}: deer {deer}/{HuntEach}, boar {boar}/{HuntEach}.", ChatKind.Story);
            SendState(s);
        }

        static int HuntCount(Session s, string key) => int.TryParse(Flag(s, key), out int n) ? Mathf.Min(n, HuntEach) : 0;

        static string HuntProgress(Session s) => $" (deer {HuntCount(s, "hunt:deer")}/{HuntEach}, boar {HuntCount(s, "hunt:boar")}/{HuntEach})";

        /// <summary>She has caught up with you (the client's Ruth ran over).</summary>
        void RuthCaughtUp(Session s)
        {
            if (TutStep(s) != "gear") return;
            RuthCalls(s, "Ruth has run all the way from the fire. She gets round in front of you with one hand out and the other on her knee, blowing hard.\n\n" +
                "\"Not. Like that. Love.\" She straightens up. \"You've nothing on your feet and nothing in your hands. I've watched people walk off this bank just as they were, and I've watched them come back up out of the water an hour later. Gear first.\"\n\n(Press I to open your bag. Right click items and weapons to wear them.)",
                "\"All right. Gear first.\"");
        }

        // ---- Every second ----

        void TutorialTick()
        {
            if (Combatant.Adjust == null) Combatant.Adjust = TutorialDamage;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null) continue;
                if (welcomeAt.TryGetValue(s, out float at) && Time.time >= at)
                {
                    welcomeAt.Remove(s);
                    Talker ruth = Talker.Find(RuthId);
                    if (ruth != null && WelcomePending(s) && s.Player != null && Flat(ruth.transform.position - s.Player.transform.position) < 12f)
                        RuthWelcomeTalk(s, ruth);
                }
                string step = TutStep(s);
                if (step == "gear" && KitOn(s)) CompleteStep(s, StoryTables.Quest(StoryTables.Line), false);
                else if (step == "spark" && (!tutorialBoars.TryGetValue(s, out Npc b) || b == null)) SpawnTutorialBoar(s);
            }
            foreach (Session gone in tutorialBoars.Keys.Where(k => !Playing.Contains(k)).ToList())
            {
                if (tutorialBoars[gone] != null && tutorialBoars[gone].Vitals != null && !tutorialBoars[gone].Vitals.Dead.Value) tutorialBoars[gone].Despawn();
                tutorialBoars.Remove(gone);
            }
            foreach (Session gone in welcomeAt.Keys.Where(k => !Playing.Contains(k)).ToList()) welcomeAt.Remove(gone);
        }

        /// <summary>Back in the game mid-tutorial: the boar again if it's that step.</summary>
        void TutorialResume(Session s)
        {
            if (TutStep(s) == "spark") SpawnTutorialBoar(s);
        }

        // ---- Where you may go (the client holds you inside) ----

        void FillViewTutorial(Session s, PlayerView v)
        {
            v.leashRadius = 0f; v.leashMaxX = 0f; v.leashText = ""; v.leashRuth = false;
            switch (TutStep(s))
            {
                case "gear":
                    v.leashCenter = WakingStone(); v.leashRadius = 18f;
                    v.leashText = "Footsteps behind you, fast. Ruth is coming after you.";
                    v.leashRuth = true;   // she runs up to you (World/RuthRuns.cs) and says it to your face (Bruce 12-23)
                    break;
                case "spark":
                    v.leashCenter = WakingStone(); v.leashRadius = 75f;
                    v.leashText = "I should try Ruth's battery on that boar first.";
                    break;
                case "hunt":
                case "reward":
                    v.leashMaxX = HuntMaxX;
                    v.leashText = "I need to find out what else Ruth has for me first.";
                    break;
            }
        }
    }
}
