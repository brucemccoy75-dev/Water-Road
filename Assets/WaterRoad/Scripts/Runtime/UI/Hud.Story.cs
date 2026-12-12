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
            Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
            Color wash = c.wash; wash.a = c.wash == Color.white ? Mathf.Min(fadeIn * 3f, 1f) : 1f;
            Fill(new Rect(0, 0, Screen.width, Screen.height), wash);
            if (!string.IsNullOrEmpty(c.text))
            {
                var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 24, wordWrap = true, richText = true };
                style.normal.textColor = new Color(0.87f, 0.89f, 0.86f, Mathf.Min(fadeIn, fadeOut));
                GUI.Label(new Rect(Screen.width * 0.15f, Screen.height * 0.3f, Screen.width * 0.7f, Screen.height * 0.4f), c.text, style);
            }
            var hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontSize = 12 };
            hint.normal.textColor = new Color(1f, 1f, 1f, 0.35f);
            GUI.Label(new Rect(0, 0, Screen.width - 20, Screen.height - 16), "Space to skip", hint);
        }

        // ---- The Discovery Log ----

        Vector2 logScroll;
        string logOpenId;

        partial void KeysStory(Keyboard kb)
        {
            if (kb.lKey.wasPressedThisFrame) Toggle(Window.Log);
        }

        partial void DrawStoryHook(PlayerCharacter me)
        {
            if (IsOpen(Window.Log)) DrawLog();
        }

        void DrawLog()
        {
            PlayerView v = PlayerView.Current;
            Rect r = new Rect(Screen.width / 2f - 300, 70, 600, Mathf.Min(Screen.height - 160, 560));
            Covers(r);
            Fill(r, new Color(0.07f, 0.08f, 0.09f, 0.93f));
            GUILayout.BeginArea(r, GUI.skin.box);
            GUILayout.Label("<b><color=#E2B65A>Discovery Log</color></b>");
            logScroll = GUILayout.BeginScrollView(logScroll);

            var quests = v.log.Where(e => e.kind == "quest").ToList();
            GUILayout.Label("<b>Threads</b>");
            if (quests.Count == 0) GUILayout.Label("<size=11><i>Nothing yet.</i></size>");
            foreach (var e in quests)
            {
                string src = e.source == "Line" ? "<color=#E2B65A>Where Are We?</color>" : e.source;
                if (!e.done)
                {
                    GUILayout.Label($"<b>{e.title}</b>  <size=10>{src}{(string.IsNullOrEmpty(e.text) ? "" : "  -  " + e.text)}</size>");
                    GUILayout.Label($"   {e.step}");
                    if (!string.IsNullOrEmpty(e.hint)) GUILayout.Label($"   <size=11><i><color=#9CC3D9>{e.hint}</color></i></size>");
                }
                else
                {
                    bool openIt = logOpenId == e.id;
                    if (GUILayout.Button($"<color=#B5D08F>Done:</color> {e.title}", Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt && !string.IsNullOrEmpty(e.text)) GUILayout.Label($"   <size=11><i>{e.text}</i></size>");
                }
                GUILayout.Space(3);
            }

            var flashes = v.log.Where(e => e.kind == "flash").ToList();
            if (flashes.Count > 0)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>Dreams</b>");
                foreach (var e in flashes)
                {
                    bool openIt = logOpenId == e.id;
                    if (GUILayout.Button(e.title, Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt) GUILayout.Label($"<size=11><i>{e.text}</i></size>");
                }
            }

            var places = v.log.Where(e => e.kind == "place").ToList();
            if (places.Count > 0)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>Places</b>");
                foreach (var e in places)
                {
                    bool openIt = logOpenId == e.id;
                    if (GUILayout.Button(e.title, Left(null))) logOpenId = openIt ? null : e.id;
                    if (openIt) GUILayout.Label($"<size=11><i>{e.text}</i></size>");
                }
            }

            var slips = v.log.Where(e => e.kind == "slip").ToList();
            GUILayout.Space(6);
            GUILayout.Label($"<b>Things that were wrong</b>  <size=11>({v.suspicion} noticed)</size>");
            if (slips.Count == 0) GUILayout.Label("<size=11><i>Nothing, so far. People here seem ordinary. Mostly.</i></size>");
            foreach (var e in slips)
                GUILayout.Label($"<size=11><b>{e.title}</b>, {e.source}: <i>{e.text}</i></size>");

            GUILayout.EndScrollView();
            if (GUILayout.Button("Close (L)")) Close(Window.Log);
            GUILayout.EndArea();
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
