using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// "-playthrough story": the playthrough as someone who came for the story (Bruce 12-23). The same bot goes where
    /// the story sends a player, in the order it does, talks to everyone about everything, looks at every curious
    /// place on the way and sees it to the end with Ezra, while StoryRecord writes down what it is told. Hunting is
    /// cut short and after the tutorial nothing can hurt it: this run is about the words, not the fights.
    ///
    ///   Ruth and her tutorial, the town and Oru's hum, a dream, the raid, Wendz, the estate, the house, Ezra.
    /// </summary>
    public sealed partial class Playthrough
    {
        bool story;
        bool stayGod;   // unhurtable until the story says otherwise, whatever a stretch of the route does

        IEnumerator StoryRoute()
        {
            yield return FirstQuest();          // stops at AfterKit on the way
            if (TimeUp) yield break;
            yield return God(true);
            stayGod = true;

            Begin("story_town", "Story: the people of the town");
            foreach (string who in new[] { "builder", "elder", "dana", "tinkerer", "trader", "watch", "fisher" }) yield return AskAll(who);
            yield return Bind("forest_2");
            yield return Follow("hum");
            EndLeg();

            if (!TimeUp) yield return Dream();
            if (!TimeUp) yield return TheRaid();
            if (!TimeUp) yield return TheEstate();
            if (!TimeUp) yield return HouseGround();
            if (!TimeUp) yield return HouseUpstairs();
            if (!TimeUp) yield return HouseTop();
            if (!TimeUp) yield return HouseUnder();
            if (!TimeUp) yield return DeepRoom();
            if (!TimeUp) yield return EzraCaught();
            if (!TimeUp) yield return AfterEzra();
            stayGod = false;
        }

        /// <summary>What comes after: Ruth hears it, and the log still has somewhere to go.</summary>
        IEnumerator AfterEzra()
        {
            Begin("story_after", "Story: after Ezra");
            Motor.Teleport(OnFoot(Grounded(Monolith.Find("forest_1").transform.position + new Vector3(20f, 0f, 0f))), 0f);
            yield return new WaitForSeconds(6f);
            yield return AskAll("greeter_1");
            yield return AskAll("npc:companion_w");
            if (!View.log.Any(l => l.kind == "quest" && !l.done && (l.id == "after_ezra" || l.id == "captain")))
                Note("softlock", "Nothing left to do after Ezra", "The log has neither the way up the river nor the captain open.", true);
            EndLeg();
        }

        // ---- Talking like someone who wants to know ----

        readonly Dictionary<string, HashSet<string>> askedOf = new Dictionary<string, HashSet<string>>();

        /// <summary>Replies that sell, send someone away or can't be taken back: not asked in passing.</summary>
        static bool Askable(string reply) => reply != "bye" && reply != "back" && reply != "sell" && reply != "wz:later" && !reply.StartsWith("trade:") && !reply.StartsWith("buy:")
            && !reply.StartsWith("ezra:take:") && !reply.StartsWith("crawl:") && !reply.StartsWith("class:") && !reply.EndsWith(":kick");

        /// <summary>Questions first; what moves the story on, after them.</summary>
        static int Haste(string reply) => reply == "wz:go" ? 3 : reply == "wz:stop" ? 2 : reply.StartsWith("q:") || reply.StartsWith("job:") || reply.StartsWith("start:") ? 1 : 0;

        /// <summary>Goes to someone and asks everything not asked before. who: a talker's id, or "npc:" and an enemy's.</summary>
        IEnumerator AskAll(string who)
        {
            if (!askedOf.TryGetValue(who, out HashSet<string> asked)) askedOf[who] = asked = new HashSet<string>();
            int opened = 0;
            for (int i = 0; i < 40 && !TimeUp; i++)
            {
                lastStirred = Time.realtimeSinceStartup;
                if (Dead) yield return ComeBack();
                if (Hud.OpenDialogTalker != who)
                {
                    if (opened++ >= 3) break;
                    yield return CloseDialogs();
                    yield return Approach(who);
                    if (Hud.OpenDialogTalker != who) continue;
                }
                yield return new WaitForSeconds(Mathf.Clamp((Hud.OpenDialogText ?? "").Length / 150f, 1.5f, 5f));   // the words write themselves out
                List<string> replies = Hud.OpenDialogTalker == who ? Hud.OpenDialogOptions() : new List<string>();
                if (replies.Count == 0) continue;
                string pick = replies.Where(r => Askable(r) && !asked.Contains(r)).OrderBy(Haste).FirstOrDefault();
                if (pick != null) asked.Add(pick);
                else if (replies.Contains("back")) pick = "back";
                else break;
                Hud.PickReply(pick);
                yield return new WaitForSeconds(1.2f);
            }
            if (opened > 0 && asked.Count == 0) Note("snag", "Nothing to ask: " + who, "The bot found nobody there, or no questions.", true);
            yield return CloseDialogs();
        }

        static Npc Person(string def) => Npcs().Where(n => Living(n) && n.DefId.Value == def).OrderBy(n => Flat(n.transform.position, Here)).FirstOrDefault();

        IEnumerator Approach(string who)
        {
            if (!who.StartsWith("npc:"))
            {
                if (Talker.Find(who) is Talker t && !t.Available) yield break;
                yield return PressE("talk:" + who);
                yield break;
            }
            Npc n = Person(who.Substring(4));
            if (n == null) { yield return new WaitForSeconds(2f); yield break; }
            yield return Go(n.transform.position, 2.5f, 60f);
            if (n == null) yield break;
            PlayerActions.Local.CmdTarget(n.NetworkObject);   // a companion only talks when targeted
            yield return new WaitForSeconds(0.5f);
            PlayerActions.Local.CmdInteract(who);
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>Sees a thread through as far as walking, touching and talking take it.</summary>
        IEnumerator Follow(string id)
        {
            string last = null;
            for (int i = 0; i < 8 && !TimeUp; i++)
            {
                var q = Quest(id);
                if (q.id == null || q.done || q.stepId == last || string.IsNullOrEmpty(q.stepId)) yield break;
                last = q.stepId;
                string[] step = q.stepId.Split(':');
                string target = step.Length > 1 ? step[1] : "";
                if (step[0] == "Talk") yield return AskAll(target);
                else if (step[0] == "Go") yield return Look(target);
                else if (step[0] == "Bind") yield return Bind(target);
                else yield break;
                yield return new WaitForSeconds(1.5f);
            }
        }

        /// <summary>Walks to places, by marker or stone, and stands there long enough to read what they say.</summary>
        IEnumerator Look(params string[] places)
        {
            if (!story) yield break;
            foreach (string id in places)
            {
                if (TimeUp) yield break;
                WorldMarker mk = WorldMarker.Find(id);
                Monolith st = mk == null ? Monolith.Find(id) : null;
                if (mk == null && st == null) { Note("bot", "No such place to look at: " + id); continue; }
                Vector3 at = mk != null ? mk.transform.position : st.transform.position;
                yield return Go(at, mk != null ? Mathf.Clamp(mk.radius * 0.6f, 2f, 8f) : 5f, 240f);
                if (Dead) yield return ComeBack();
                if (!arrived) Note("snag", "Did not get to look at " + id, $"{Flat(Here, at):F0} m short.", true);
                yield return new WaitForSeconds(3f);
            }
        }

        /// <summary>Presses E on something in the house or the grounds, and reads what comes of it.</summary>
        IEnumerator Touch(string id, int times = 1)
        {
            for (int i = 0; i < times && story && !TimeUp; i++) { yield return PressE(id); yield return new WaitForSeconds(2f); }
        }

        // ---- The stops ----

        /// <summary>Between the kit and the hunt: the note, the snack, and everything Ruth can be asked.</summary>
        bool kitSeen;
        IEnumerator AfterKit()
        {
            kitSeen = true;
            yield return new WaitForSeconds(5f);   // Ruth comes hurrying over first
            yield return CloseDialogs();
            PlayerActions.Local.CmdItem("note", "read", null);
            yield return new WaitForSeconds(3f);
            foreach (PlayerView.Slot b in View.bag.ToList())
                if (b.item == "warm_cookie" || b.item == "honey_nut_cake") { PlayerActions.Local.CmdItem("use", b.slot, null); break; }
            yield return new WaitForSeconds(3f);
            yield return AskAll("greeter_1");
        }

        /// <summary>One death in ten dreams. This one is made to, and what it starts is followed.</summary>
        IEnumerator Dream()
        {
            Begin("story_dream", "Story: a death and its dream");
            var before = new HashSet<string>(View.log.Where(l => l.kind == "quest").Select(l => l.id));
            yield return Assist("/flash");
            stayGod = false;
            yield return God(false);
            PlayerActions.Local.CmdChat("/die");
            yield return new WaitForSeconds(1.5f);
            yield return ComeBack();
            yield return new WaitForSeconds(5f);
            yield return God(true);
            stayGod = true;
            foreach (string id in View.log.Where(l => l.kind == "quest" && !before.Contains(l.id)).Select(l => l.id).ToList()) yield return Follow(id);
            EndLeg();
        }

        IEnumerator TheRaid()
        {
            Begin("story_raid", "Story: the screaming, the raid, Wendz");
            if (Level < 4) yield return Assist("/level 4");
            yield return SpendPoints();
            // The screaming starts when you head for the Ford bridge, and the bridge is shut until Wendz takes you over.
            yield return Go(OnFoot(Grounded(new Vector3(Wilds.FordX, 0f, WorldLayout.RiverZ(Wilds.FordX) + 26f))), 5f, 400f);
            float t = Time.time + 20f;
            while (Quest("stop_ezra").id == null && Time.time < t) yield return null;
            if (Quest("stop_ezra").id == null) Note("softlock", "Nobody screamed at the Ford bridge", $"At level {Level}, stood at the north end of the bridge for 20 s.", true);
            Monolith stone = Monolith.Find("forest_1");
            int seen = scenesSeen;
            yield return Go(OnFoot(Grounded(stone.transform.position + new Vector3(12f, 0f, 0f))), 6f, 500f);
            t = Time.time + 10f;
            while (scenesSeen == seen && Time.time < t) yield return null;
            if (scenesSeen == seen) Note("softlock", "The raid's cutscene never played", $"At level {Level}, walked to the Waking Stone. The quest is at \"{Quest("stop_ezra").step}\".", true);
            yield return AskAll("npc:companion_w");
            yield return AskAll("greeter_1");
            // The robes take a minute and a half to be gone; then the water has something to show.
            t = Time.time + 120f;
            while (!View.log.Any(l => l.id == "slip:x:notes") && Time.time < t && !TimeUp)
            {
                lastStirred = Time.realtimeSinceStartup;
                yield return Go(OnFoot(Grounded(stone.transform.position + new Vector3(8f, 0f, 0f))), 4f, 20f);
                yield return new WaitForSeconds(3f);
            }
            EndLeg();
        }

        IEnumerator TheEstate()
        {
            Begin("story_estate", "Story: the Reborn estate");
            // Onto the bridge from its end: cut across from the west, the way there runs into the ramp's rail.
            yield return Go(OnFoot(Grounded(new Vector3(Wilds.FordX, 0f, WorldLayout.RiverZ(Wilds.FordX) + 32f))), 1.5f, 500f);
            yield return Look("curio_reborn_gate");
            yield return AskAll("npc:companion_w");
            yield return Look("curio_reborn_iron", "curio_estate_maze", "curio_quiet_stone", "curio_estate_pond", "curio_estate_graves");
            yield return AskAll("undertaker");
            yield return Look("curio_estate_grave");
            int seen = scenesSeen;
            yield return Touch("estate:static");
            float t = Time.time + 6f;
            while (scenesSeen == seen && Time.time < t) yield return null;
            if (scenesSeen == seen) Note("softlock", "The tombstone's cutscene never played", "Pressed E at the stone with the static on it.", true);
            yield return Look("curio_estate_glass", "curio_reborn_cages", "curio_estate_orchard", "curio_reborn_stair");
            EndLeg();
        }

        /// <summary>Ezra's fight is being redesigned: it is hurried along to where she gives up, and then she is asked everything.</summary>
        IEnumerator EzraCaught()
        {
            Begin("story_ezra", "Story: Ezra caught, and what she says");
            yield return God(true);
            for (int phase = 2; phase <= 4; phase++)
            {
                float until = Time.time + 25f;
                while (Time.time < until && Ezra() is Npc e && e.Form.Value != "woman")
                {
                    if (Mine.Target.Value != e.NetworkObject) PlayerActions.Local.CmdTarget(e.NetworkObject);
                    else if (!Mine.Attacking.Value) PlayerActions.Local.CmdAutoAttack(true);
                    Motor.BotGoal = Flat(e.transform.position, Here) > 2.2f ? e.transform.position : (Vector3?)null;
                    yield return new WaitForSeconds(0.3f);
                }
                Motor.BotGoal = null;
                if (Ezra() is Npc still && still.Form.Value != "woman") yield return Assist("/dng phase " + phase);
            }
            yield return new WaitForSeconds(4f);
            if (!(Ezra() is Npc her) || her.Form.Value != "woman") { Note("softlock", "Ezra was never caught", "Hurried through her phases and she did not give up.", true); EndLeg("failed"); yield break; }
            yield return AskAll("npc:ezra");
            // And the choice she offers, last.
            yield return Approach("npc:ezra");
            foreach (string r in new[] { "ezra:ask:life", "ezra:take:life" })
                if (Hud.OpenDialogOptions().Contains(r)) { yield return new WaitForSeconds(2f); Hud.PickReply(r); yield return new WaitForSeconds(2f); }
            yield return CloseDialogs();
            var q = Quest("stop_ezra");
            if (!q.done) Note("softlock", "Ezra answered and \"Stop Ezra\" did not finish", $"It is still at \"{q.step}\".", true);
            askedOf.Remove("npc:companion_w");
            yield return AskAll("npc:companion_w");
            yield return Touch("stairs:well");
            yield return new WaitForSeconds(4f);
            EndLeg();
        }
    }
}
