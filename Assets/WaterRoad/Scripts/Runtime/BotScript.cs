using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Unattended tests: -script "wait 3; say /status; walk 150 430; interact; shot a.png; quit"
    /// runs once the character is in the world. Commands are separated by ';'. Results are read
    /// from the server log; every line here is logged as "[WaterRoad] bot: ...".
    /// </summary>
    public sealed class BotScript : MonoBehaviour
    {
        string script;
        bool started;

        /// <summary>Extra commands later milestones add (target, attack, use...). Return a wait or null.</summary>
        public static Func<string, string[], IEnumerator> Extra;

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-script");
            if (i >= 0 && i + 1 < args.Length) script = args[i + 1];
        }

        private void Update()
        {
            if (started || script == null || PlayerCharacter.Local == null || PlayerActions.Local == null) return;
            started = true;
            StartCoroutine(Run());
        }

        static void Log(string m) => Debug.Log("[WaterRoad] bot: " + m);

        IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            yield return RunLines(script);
            Log("script done");
        }

        /// <summary>Runs a script of ;-separated commands (also used by the companion bots' setup).
        /// local gets first go at each command and returns null to pass it on.</summary>
        public static IEnumerator RunLines(string script, Func<string, string[], IEnumerator> local = null)
        {
            foreach (string raw in script.Split(';'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                string[] p = line.Split(' ');
                string cmd = p[0].ToLowerInvariant();
                Log(line);
                PlayerCharacter me = PlayerCharacter.Local;
                PlayerActions act = PlayerActions.Local;
                if (me == null || act == null) yield break;
                switch (cmd)
                {
                    case "wait":
                        yield return new WaitForSeconds(F(p, 1, 1f));
                        break;
                    case "say":
                        act.CmdChat(line.Substring(4));
                        yield return new WaitForSeconds(0.3f);
                        break;
                    case "dev":   // dev /fly: a line as if typed in chat (client tools first, then the server)
                        DevCommands.Send(line.Substring(4));
                        yield return new WaitForSeconds(0.3f);
                        break;
                    case "walk":
                    {
                        var motor = me.GetComponent<PlayerMotor>();
                        if (p.Length > 1 && p[1] == "target")   // walk target 3: walk to within 3 m of the current target
                        {
                            var wt = Hud.TargetObject;
                            if (wt == null) { Log("walk: no target"); break; }
                            Vector3 to = wt.transform.position - me.transform.position; to.y = 0f;
                            float stop = F(p, 2, 3f);
                            Vector3 goal = to.magnitude > stop ? me.transform.position + to - to.normalized * stop : me.transform.position;
                            motor.BotGoal = new Vector3(goal.x, 0, goal.z);
                        }
                        else motor.BotGoal = new Vector3(F(p, 1, 0), 0, F(p, 2, 0));
                        float until = Time.time + (p.Length > 1 && p[1] == "target" ? 10f : F(p, 3, 60f));
                        // Log drowning as it starts and stops, and how long it took to kill (swim test).
                        bool wasDrowning = false; float drownT0 = 0f;
                        while (motor.BotGoal.HasValue && Time.time < until)
                        {
                            if (PlayerMotor.Drowning != wasDrowning)
                            {
                                wasDrowning = PlayerMotor.Drowning;
                                if (wasDrowning) drownT0 = Time.time;
                                Log(wasDrowning ? $"DROWNING starts, hp {me.Vitals.Health.Value}" : $"drowning stops after {Time.time - drownT0:F1} s, hp {me.Vitals.Health.Value}{(me.Vitals.Dead.Value ? " dead" : "")}");
                            }
                            yield return null;
                        }
                        Log($"walked to ({me.transform.position.x:F1},{me.transform.position.z:F1})");
                        motor.BotGoal = null;
                        break;
                    }
                    case "interact":
                    {
                        IInteractable i = Interactables.Nearest(me.transform.position);
                        Log(i != null ? "interact " + i.InteractId : "nothing to interact with");
                        if (i != null) act.CmdInteract(i.InteractId);
                        yield return new WaitForSeconds(0.5f);
                        break;
                    }
                    case "sit":
                        act.CmdSit(!me.Vitals.Sitting.Value);
                        yield return new WaitForSeconds(0.3f);
                        break;
                    case "shot":
                        ScreenCapture.CaptureScreenshot(p[1]);
                        yield return new WaitForSeconds(0.5f);
                        break;
                    case "cam":   // cam 180 4 10: camera at yaw 180 from facing, 4 m, pitch 10; cam off
                        PlayerMotor.BotCam = p.Length > 1 && p[1] == "off" ? (Vector3?)null : new Vector3(F(p, 1, 0f), F(p, 2, 5f), F(p, 3, 12f));
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case "jump":   // jump once and log how high the feet got
                    {
                        var motor = me.GetComponent<PlayerMotor>();
                        float y0 = me.transform.position.y, peak = y0;
                        motor.BotJump = true;
                        float until = Time.time + 2f;
                        while (Time.time < until) { peak = Mathf.Max(peak, me.transform.position.y); yield return null; }
                        Log($"jump height {peak - y0:F2} m");
                        break;
                    }
                    case "stamina":   // log stamina, swimming, drowning, water depth and the camera's state
                    {
                        Vector3 sp = me.transform.position;
                        var sm = me.GetComponent<PlayerMotor>();
                        Log($"stamina {PlayerMotor.Stamina:F0}/{PlayerMotor.MaxStamina:F0}{(PlayerMotor.Winded ? " winded" : "")}{(PlayerMotor.Swimming ? " swimming" : "")}{(PlayerMotor.Drowning ? " DROWNING" : "")}" +
                            $" depth {WaterRoad.World.Water.Depth(sp):F1} at ({sp.x:F1},{sp.y:F1},{sp.z:F1}) hp {me.Vitals.Health.Value}/{me.Vitals.MaxHealth.Value}{(me.Vitals.Dead.Value ? " dead" : "")}" +
                            $" camera {sm.CameraDistanceNow:F1} m, fading {WaterRoad.World.CameraFade.Faded} of {WaterRoad.World.CameraFade.Eligible}{(PlayerMotor.CameraUnderwater ? ", underwater" : "")}");
                        break;
                    }
                    case "tire":   // tire on: running on land costs this bot stamina too (off by default for old tests)
                        PlayerMotor.BotTires = p.Length > 1 && p[1] == "on";
                        break;
                    case "dive":   // dive 2: hold Ctrl that many seconds
                    {
                        PlayerMotor.BotDive = true;
                        yield return new WaitForSeconds(F(p, 1, 1f));
                        PlayerMotor.BotDive = false;
                        Log($"dived to y {me.transform.position.y:F2}");
                        break;
                    }
                    case "fps":   // fps 5: average frame time over that many seconds
                    {
                        float secs = F(p, 1, 5f), t0 = Time.realtimeSinceStartup, worst = 0f;
                        int frames = 0;
                        while (Time.realtimeSinceStartup - t0 < secs) { yield return null; frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                        float ms = (Time.realtimeSinceStartup - t0) * 1000f / Mathf.Max(1, frames);
                        Log($"fps {1000f / ms:F0} ({ms:F1} ms, worst {worst * 1000f:F0} ms) at ({me.transform.position.x:F0},{me.transform.position.z:F0})");
                        break;
                    }
                    case "face":   // face 90: turn the character to a compass yaw; face target: turn toward the current target
                        if (p.Length > 1 && p[1] == "target")
                        {
                            var ft = Hud.TargetObject;
                            Vector3 d = ft != null ? ft.transform.position - me.transform.position : me.transform.forward;
                            d.y = 0f;
                            if (d.sqrMagnitude > 0.01f) me.transform.rotation = Quaternion.LookRotation(d);
                            Log(ft != null ? $"facing target at {d.magnitude:F1}m" : "face: no target");
                        }
                        else me.transform.rotation = Quaternion.Euler(0, F(p, 1, 0f), 0);
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case "client":
                        Log($"hp {me.Vitals.Health.Value}/{me.Vitals.MaxHealth.Value} dead {me.Vitals.Dead.Value} pos ({me.transform.position.x:F1},{me.transform.position.y:F1},{me.transform.position.z:F1}) bound {me.BoundMonolith.Value}");
                        break;
                    case "quit":
                        Application.Quit();
                        yield break;
                    default:
                        IEnumerator mine = local?.Invoke(cmd, p);
                        if (mine != null) { yield return mine; break; }
                        IEnumerator extra = Extra?.Invoke(cmd, p);
                        if (extra != null) yield return extra;
                        else Log("unknown command " + cmd);
                        break;
                }
            }
        }

        static float F(string[] p, int i, float fallback) =>
            i < p.Length && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }
}
