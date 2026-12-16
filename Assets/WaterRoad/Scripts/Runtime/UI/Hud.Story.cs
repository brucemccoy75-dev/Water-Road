using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>The Earth-death intro and the Discovery Log (L).</summary>
    public sealed partial class Hud
    {
        // ---- The intro: how you died on Earth, then the hum ----

        struct Card { public string text; public Color wash; public float seconds; }

        static readonly Card[] ModernIntro =
        {
            new Card { text = "Tuesday, 11:40 at night.\nThe highway home.", wash = new Color(0.03f, 0.05f, 0.12f), seconds = 4f },
            new Card { text = "The screen on the dashboard says RECALCULATING.\nYou haven't changed course.", wash = new Color(0.03f, 0.06f, 0.14f), seconds = 4.5f },
            new Card { text = "Your phone buzzes in the cupholder.\nYou look down. One second.", wash = new Color(0.05f, 0.07f, 0.16f), seconds = 4f },
            new Card { text = "", wash = Color.white, seconds = 1.6f },
            new Card { text = "Then, for a long time, nothing.\nAnd under the nothing, a hum.", wash = Color.black, seconds = 5f },
        };

        static readonly Card[] StoneIntro =
        {
            new Card { text = "The last moon of the cold.\nThe ice on the big river.", wash = new Color(0.08f, 0.1f, 0.13f), seconds = 4f },
            new Card { text = "The deer went out onto the ice,\nso you went out onto the ice.", wash = new Color(0.1f, 0.13f, 0.16f), seconds = 4.5f },
            new Card { text = "The ice spoke: one long crack, like a voice.\nThe water closed over you, and it was not cold.", wash = new Color(0.05f, 0.1f, 0.14f), seconds = 4.5f },
            new Card { text = "", wash = Color.white, seconds = 1.6f },
            new Card { text = "Then, for a long time, nothing.\nAnd under the nothing, a hum.", wash = Color.black, seconds = 5f },
        };

        bool introPlaying, introSent;
        float introStart;

        public static bool IntroPlaying { get; private set; }

        void IntroUpdate(PlayerCharacter me, Keyboard kb)
        {
            if (Companion.Active) return;   // the bot sends its own CmdIntroDone
            if (!introPlaying)
            {
                if (introSent || me == null || PlayerView.Current.introSeen || PlayerView.Current.receivedAt <= 0f) return;
                introPlaying = IntroPlaying = true;
                introStart = Time.unscaledTime;
                Debug.Log("[WaterRoad] intro starts");
                return;
            }
            Card[] cards = IntroCards(me);
            float total = cards.Sum(c => c.seconds);
            bool bot = System.Environment.GetCommandLineArgs().Contains("-script");
            if (bot) total = Mathf.Min(total, 7f);
            bool skip = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (skip || Time.unscaledTime - introStart > total)
            {
                introPlaying = IntroPlaying = false;
                introSent = true;
                PlayerActions.Local?.CmdIntroDone();
                Debug.Log("[WaterRoad] intro done" + (skip ? " (skipped)" : ""));
                ShowToast("You wake on a riverbank, among strangers.");
            }
        }

        static Card[] IntroCards(PlayerCharacter me) => me != null && me.Era.Value == "stone_age" ? StoneIntro : ModernIntro;

        void DrawIntro(PlayerCharacter me)
        {
            if (!introPlaying) return;
            Card[] cards = IntroCards(me);
            float t = Time.unscaledTime - introStart, acc = 0;
            int i = 0;
            for (; i < cards.Length - 1; i++) { if (t < acc + cards[i].seconds) break; acc += cards[i].seconds; }
            Card c = cards[i];
            float local = t - acc, fadeIn = Mathf.Clamp01(local / 0.8f), fadeOut = Mathf.Clamp01((c.seconds - local) / 0.8f);
            Fill(new Rect(0, 0, SW, SH), Color.black);
            Color wash = c.wash; wash.a = c.wash == Color.white ? Mathf.Min(fadeIn * 3f, 1f) : 1f;
            Fill(new Rect(0, 0, SW, SH), wash);
            if (!string.IsNullOrEmpty(c.text))
            {
                var style = new GUIStyle(UI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 24, wordWrap = true, richText = true };
                style.normal.textColor = new Color(0.87f, 0.89f, 0.86f, Mathf.Min(fadeIn, fadeOut));
                UI.Label(new Rect(SW * 0.15f, SH * 0.3f, SW * 0.7f, SH * 0.4f), c.text, style);
            }
            var hint = new GUIStyle(UI.skin.label) { alignment = TextAnchor.LowerRight, fontSize = 13 };
            hint.normal.textColor = new Color(1f, 1f, 1f, 0.35f);
            UI.Label(new Rect(0, 0, SW - 20, SH - 16), "Space to skip", hint);
        }

        // ---- The Discovery Log ----

        Vector2 logScroll;
        string logOpenId;

        partial void KeysStory(Keyboard kb)
        {
            if (kb.lKey.wasPressedThisFrame) Toggle(Window.Log);
            if (kb.jKey.wasPressedThisFrame) TrackerShown = !TrackerShown;
            if (kb.mKey.wasPressedThisFrame) Toggle(Window.Map);
        }

        bool noteShown;   // the log opened itself once for the unread note this session

        partial void DrawStoryHook(PlayerCharacter me)
        {
            PlayerView pv = PlayerView.Current;
            if (!noteShown && pv.noteHeld && !pv.noteRead && !introPlaying && !Companion.Active)
            {
                noteShown = true;
                if (!IsOpen(Window.Log)) Toggle(Window.Log);
            }
            if (IsOpen(Window.Log)) DrawLog();
            if (IsOpen(Window.Map)) DrawMap(me);
        }

        void DrawLog()
        {
            PlayerView v = PlayerView.Current;
            Rect r = Win(Window.Log, new Rect(SW / 2f - 300, 70, 600, Mathf.Min(SH - 160, 560)));
            UL.BeginArea(r, UI.skin.box);
            UL.Label("<b><color=#E2B65A>Discovery Log</color></b>");
            logScroll = UL.BeginScrollView(logScroll);

            DrawLogNote(v);

            var quests = v.log.Where(e => e.kind == "quest").ToList();
            UL.Label("<b>Threads</b>");
            if (quests.Count == 0) UL.Label("<size=13><i>Nothing yet.</i></size>");
            foreach (var e in quests)
            {
                string src = e.source == "Line" ? "<color=#E2B65A>Where Are We?</color>" : e.source;
                if (!e.done)
                {
                    UL.Label($"<b>{e.title}</b>  <size=13>{src}{(string.IsNullOrEmpty(e.text) ? "" : "  -  " + e.text)}</size>");
                    UL.Label($"   {e.step}");
                    if (!string.IsNullOrEmpty(e.hint)) UL.Label($"   <size=13><i><color=#9CC3D9>{e.hint}</color></i></size>");
                }
                else
                {
                    bool openIt = logOpenId == e.id;
                    if (UL.Button($"<color=#B5D08F>Done:</color> {e.title}", Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt && !string.IsNullOrEmpty(e.text)) UL.Label($"   <size=13><i>{e.text}</i></size>");
                }
                UL.Space(3);
            }

            var flashes = v.log.Where(e => e.kind == "flash").ToList();
            if (flashes.Count > 0)
            {
                UL.Space(6);
                UL.Label("<b>Dreams</b>");
                foreach (var e in flashes)
                {
                    bool openIt = logOpenId == e.id;
                    if (UL.Button(e.title, Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt) UL.Label($"<size=13><i>{e.text}</i></size>");
                }
            }

            var places = v.log.Where(e => e.kind == "place").ToList();
            if (places.Count > 0)
            {
                UL.Space(6);
                UL.Label("<b>Places</b>");
                foreach (var e in places)
                {
                    bool openIt = logOpenId == e.id;
                    if (UL.Button(e.title, Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt) UL.Label($"<size=13><i>{e.text}</i></size>");
                }
            }

            var slips = v.log.Where(e => e.kind == "slip").ToList();
            UL.Space(6);
            UL.Label($"<b>Things that were wrong</b>  <size=13>({v.suspicion} noticed)</size>");
            if (slips.Count == 0) UL.Label("<size=13><i>Nothing, so far. People here seem ordinary. Mostly.</i></size>");
            foreach (var e in slips)
                UL.Label($"<size=13><b>{e.title}</b>, {e.source}: <i>{e.text}</i></size>");

            UL.EndScrollView();
            if (UL.Button("Close (L)")) Close(Window.Log);
            UL.EndArea();
        }

        /// <summary>The welcome kit's sealed note lives here, not in the bag: break the seal to read it
        /// (that writes it into the log), and tear it up when you like. The words stay either way.</summary>
        void DrawLogNote(PlayerView v)
        {
            if (!v.noteHeld && !v.noteRead) return;
            UL.Label("<b>Notes</b>");
            if (!v.noteRead)
            {
                UL.Label("<b>A sealed note</b>  <size=13>Folded small, sealed with dark red wax. Your name is on the outside, in a hand you don't know.</size>");
                UL.BeginHorizontal();
                if (UL.Button("Break the seal", UL.Width(140))) PlayerActions.Local?.CmdItem("note", "read", null);
                if (UL.Button("Destroy it unread", UL.Width(150))) PlayerActions.Local?.CmdItem("note", "destroy", null);
                UL.FlexibleSpace();
                UL.EndHorizontal();
            }
            else
            {
                foreach (var e in v.log.Where(x => x.kind == "note"))
                {
                    UL.Label($"<b>{e.title}</b>  <size=13>{(v.noteHeld ? "You still carry it." : "Destroyed. The words stay with you.")}</size>");
                    UL.Label($"<size=13><i>{e.text}</i></size>");
                }
                if (v.noteHeld)
                {
                    UL.BeginHorizontal();
                    if (UL.Button("Destroy the note", UL.Width(150))) PlayerActions.Local?.CmdItem("note", "destroy", null);
                    UL.FlexibleSpace();
                    UL.EndHorizontal();
                }
            }
            UL.Space(6);
        }

        // ---- Bot ----

        partial void BotStoryHook(string cmd, string[] p, ref IEnumerator e)
        {
            switch (cmd)
            {
                case "log":
                    foreach (var x in PlayerView.Current.log)
                        Debug.Log($"[WaterRoad] bot: log {x.kind} {x.id} '{x.title}' {(x.done ? "done" : x.step)}");
                    Debug.Log($"[WaterRoad] bot: suspicion {PlayerView.Current.suspicion}");
                    e = Pause(0.3f);
                    return;
                case "echo":   // echo <id>: use an Echo directly
                    if (p.Length > 1) PlayerActions.Local?.CmdUseAbility(p[1]);
                    e = Pause(0.8f);
                    return;
                case "wake":     // close the flash screen after a death
                    flashShowing = false;
                    e = Pause(0.5f);
                    return;
                case "note":     // note read|destroy: the welcome note in the Discovery Log
                    PlayerActions.Local?.CmdItem("note", p.Length > 1 ? p[1] : "read", null);
                    e = Pause(0.6f);
                    return;
                case "waitintro":
                    e = WaitIntro();
                    return;
            }
        }

        IEnumerator WaitIntro()
        {
            float until = Time.time + 20f;
            while (Time.time < until && (IntroPlaying || !introSent) && !PlayerView.Current.introSeen) yield return null;
            yield return new WaitForSeconds(0.5f);
        }
    }
}
