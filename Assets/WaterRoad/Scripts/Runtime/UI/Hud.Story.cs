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
        // ---- The intro: the Architect's terminal inserts you (TerminalIntro, 12-19) ----
        // It replaced the Earth-death cards; the cause of death is now a line on the terminal's record.

        bool introPlaying, introSent;

        static bool introShowing;
        /// <summary>The opening or a cutscene has the screen: the keys, the HUD and the camera are its own.</summary>
        public static bool IntroPlaying { get => introShowing || Cutscenes.Cutscene.Playing; private set => introShowing = value; }

        void IntroUpdate(PlayerCharacter me, Keyboard kb)
        {
            if (Companion.Active) return;   // the bot sends its own CmdIntroDone
            if (introPlaying || introSent || me == null || PlayerView.Current.introSeen || PlayerView.Current.receivedAt <= 0f) return;
            introPlaying = IntroPlaying = true;
            Debug.Log("[WaterRoad] intro starts");
            System.Action<bool> done = skipped =>
            {
                introPlaying = IntroPlaying = false;
                introSent = true;
                PlayerActions.Local?.CmdIntroDone();
                Debug.Log("[WaterRoad] intro done" + (skipped ? " (skipped)" : ""));
                ShowToast("You wake on a riverbank, among strangers.");
            };
            // Tests: -arrivalonly plays just the flight (recorded too with -introvideo).
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-arrivalonly") >= 0)
            {
                string vid = IntroRecorder.Requested();
                if (vid != null) IntroRecorder.Begin(vid);
                if (ArrivalFlight.Play(done)) return;
            }
            TerminalIntro.Play(me, done);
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
                case "waitscene":    // waitscene: a cutscene is about to play; wait for it to end
                    e = BotScene(false);
                    return;
                case "skipscene":    // the same, but press Esc three seconds in
                    e = BotScene(true);
                    return;
                case "waitintro":
                    e = WaitIntro();
                    return;
            }
        }

        IEnumerator BotScene(bool skip)
        {
            int before = Cutscenes.Cutscene.Finished;
            float until = Time.unscaledTime + 6f;
            while (Time.unscaledTime < until && !Cutscenes.Cutscene.Playing && Cutscenes.Cutscene.Finished == before) yield return null;
            if (!Cutscenes.Cutscene.Playing) { Debug.Log("[WaterRoad] bot: no cutscene plays"); yield break; }
            until = Time.unscaledTime + 1500f;    // a recording runs far slower than life
            while (Time.unscaledTime < until && Cutscenes.Cutscene.Playing)
            {
                var c = Cutscenes.Cutscene.Current;
                if (skip && c.Seconds > 3f) { skip = false; Cutscenes.Cutscene.Skip(); }
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            var me = PlayerCharacter.Local;
            Vector3 at = me.transform.position;
            Camera cam = Camera.main;
            Debug.Log($"[WaterRoad] bot: scene over: at ({at.x:F1},{at.z:F1}) {(me.Vitals.Sitting.Value ? "crouched" : "standing")}, health {me.Vitals.Health.Value}/{me.Vitals.MaxHealth.Value}, " +
                $"dialog {(IsOpen(Window.Dialog) ? dialogSpeaker : "none")}, hud {(Hidden ? "hidden" : "shown")}, keys {(IntroPlaying ? "off" : "on")}, director {(PlayerMotor.Director == null ? "none" : "still set")}, " +
                $"brain {(cam.GetComponent<Unity.Cinemachine.CinemachineBrain>() == null ? "gone" : "still there")}, fov {cam.fieldOfView:F0}, camera {Vector3.Distance(cam.transform.position, at):F1} m from you, sky {WaterRoad.World.DayNight.HourText}");
        }

        IEnumerator WaitIntro()
        {
            float until = Time.time + 60f;   // the terminal and the arrival flight run about 37 s
            while (Time.time < until && (IntroPlaying || !introSent) && !PlayerView.Current.introSeen) yield return null;
            yield return new WaitForSeconds(0.5f);
        }
    }
}
