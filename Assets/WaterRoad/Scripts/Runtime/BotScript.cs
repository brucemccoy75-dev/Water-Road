using System;
using System.Collections;
using System.Globalization;
using System.Linq;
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
            Combat.Blows.Log = script != null;
        }

        private void Update()
        {
            if (started || script == null || PlayerCharacter.Local == null || PlayerActions.Local == null) return;
            started = true;
            StartCoroutine(Run());
        }

        static void Log(string m) => Debug.Log("[WaterRoad] bot: " + m);
        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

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
                        // interact monolith:forest_1 - that one by id (the server still checks range), so a
                        // waker standing nearer than the stone cannot take the press; bare interact - the nearest.
                        if (p.Length > 1) { Log("interact " + p[1]); act.CmdInteract(p[1]); yield return new WaitForSeconds(0.5f); break; }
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
                    case "shot":   // shot a.png [2]: the optional number is the supersize (2 = twice the window's resolution)
                        ScreenCapture.CaptureScreenshot(p[1], Mathf.Max(1, (int)F(p, 2, 1f)));
                        yield return new WaitForSeconds(0.5f);
                        break;
                    case "blow":   // blow in|out <outcome> [damage] [seconds from now] [kind]: show a blow between you and your target that never happened (looks only)
                    {
                        var fighter = me.GetComponent<Combat.Combatant>();
                        Combat.Combatant other = fighter.TargetCombatant;
                        if (other == null) { Log("blow: no target"); break; }
                        bool into = p[1] == "in";
                        Enum.TryParse(p[2], true, out Combat.BlowOutcome how);
                        if (p.Length < 6 || !Enum.TryParse(p[5], true, out Combat.BlowKind with)) with = Combat.BlowKind.Weapon;
                        me.StartCoroutine(BlowIn(F(p, 4, 0f), into ? other : fighter, into ? fighter : other, with, how, (int)F(p, 3, 0f)));
                        break;
                    }
                    case "record":   // record <folder> <seconds> [fps]: a PNG per frame on a fixed clock (ffmpeg joins them)
                    {
                        string dir = p[1];
                        System.IO.Directory.CreateDirectory(dir);
                        int fps = (int)F(p, 3, 30f), frames = Mathf.RoundToInt(F(p, 2, 5f) * fps);
                        Time.captureFramerate = fps;
                        float fx0 = SpellFx.Now, t0 = Time.time;
                        for (int f = 0; f < frames; f++)
                        {
                            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"f{f:D5}.png"));
                            yield return null;
                        }
                        Time.captureFramerate = 0;
                        Log($"recorded {frames} frames to {dir} (game time {Time.time - t0:F2} s, effects {SpellFx.Now - fx0:F2} s)");
                        break;
                    }
                    case "go":   // go 150 470: start walking there and carry on (walk waits until it arrives)
                        me.GetComponent<PlayerMotor>().BotGoal = new Vector3(F(p, 1, 0), 0, F(p, 2, 0));
                        yield return null;
                        break;
                    case "waitchat":   // waitchat cue1 [seconds]: wait for a chat line containing that text (bots in step)
                    {
                        string want = p.Length > 1 ? p[1] : "";
                        bool heard = false;
                        System.Action<WaterRoad.Net.ChatMessage> on = m => { if (m.Text != null && m.Text.Contains(want)) heard = true; };
                        Hud.ChatArrived += on;
                        float until = Time.time + F(p, 2, 600f);
                        while (!heard && Time.time < until) yield return null;
                        Hud.ChatArrived -= on;
                        Log(heard ? "heard " + want : "waitchat " + want + " timed out");
                        break;
                    }
                    case "hud":   // hud off: draw no HUD at all (clean screenshots); hud on: back
                        Hud.Hidden = p.Length > 1 && p[1] == "off";
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case "cam":   // cam 180 4 10: camera at yaw 180 from facing, 4 m, pitch 10; cam off
                        PlayerMotor.BotCam = p.Length > 1 && p[1] == "off" ? (Vector3?)null : new Vector3(F(p, 1, 0f), F(p, 2, 5f), F(p, 3, 12f));
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case "jump":   // jump once and log how high the feet got; jump go: just jump
                    {
                        var motor = me.GetComponent<PlayerMotor>();
                        float y0 = me.transform.position.y, peak = y0;
                        motor.BotJump = true;
                        if (p.Length > 1) break;   // jump go: don't wait (to film it)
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
                    case "fades":   // list what the camera see-through is thinning, distances from the camera
                        Log("fades " + WaterRoad.World.CameraFade.Describe(Camera.main != null ? Camera.main.transform.position : me.transform.position));
                        if (p.Length > 1 && p[1] == "line" && Camera.main != null)
                            Log("on line " + WaterRoad.World.CameraFade.OnLine(Camera.main.transform.position, me.transform.position + Vector3.up));
                        break;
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
                    case "stats":   // stats 2: render counters averaged over that many seconds (batches, triangles, shadow casters)
                    {
                        string[] names = { "SetPass Calls Count", "Draw Calls Count", "Batches Count", "Triangles Count", "Shadow Casters Count", "Visible Skinned Meshes Count" };
                        var recs = names.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n)).ToArray();
                        float secs = F(p, 1, 2f), t0 = Time.realtimeSinceStartup;
                        var sums = new double[names.Length];
                        int frames = 0;
                        yield return null;
                        while (Time.realtimeSinceStartup - t0 < secs) { yield return null; frames++; for (int k = 0; k < recs.Length; k++) sums[k] += recs[k].Valid ? recs[k].LastValue : -1; }
                        var statLine = string.Join(", ", names.Select((n, k) => $"{n.Replace(" Count", "").ToLowerInvariant()} {sums[k] / Mathf.Max(1, frames):F0}"));
                        foreach (var r in recs) r.Dispose();
                        Log($"stats {statLine} (lodBias {QualitySettings.lodBias:F2}, canopy {ForestMood.Canopy:F2}) at ({me.transform.position.x:F0},{me.transform.position.z:F0})");
                        break;
                    }
                    case "lodbias":   // lodbias 0.7: QualitySettings.lodBias (lower culls far trees sooner)
                        QualitySettings.lodBias = F(p, 1, 1f);
                        Log($"lodBias {QualitySettings.lodBias:F2}");
                        break;
                    case "shadows":   // shadows off|on: the sun's shadows, for A/B frame times
                        foreach (var l in FindObjectsByType<Light>())
                            if (l.type == LightType.Directional) l.shadows = p.Length > 1 && p[1] == "off" ? LightShadows.None : LightShadows.Soft;
                        Log($"shadows {(p.Length > 1 ? p[1] : "on")}");
                        break;
                    case "hide":   // hide Far Valley: switch off every scene object of that name (spaces allowed), to find what draws what
                    {
                        string n = string.Join(" ", p.Skip(1));
                        int c = 0;
                        foreach (var t in FindObjectsByType<Transform>()) if (t.name == n) { t.gameObject.SetActive(false); c++; }
                        Log($"hid {c} x {n}");
                        break;
                    }
                    case "visible":   // visible: the skinned meshes on screen, by what they belong to, with distances
                    {
                        var cam = Camera.main;
                        var groups = FindObjectsByType<SkinnedMeshRenderer>().Where(r => r.isVisible)
                            .GroupBy(r => { var t = r.transform; while (t.parent != null && t.parent.parent != null) t = t.parent; return t.name.Split('(')[0].Trim(); })
                            .Select(g => $"{g.Key} x{g.Count()} {g.Min(r => Vector3.Distance(cam.transform.position, r.bounds.center)):F0}-{g.Max(r => Vector3.Distance(cam.transform.position, r.bounds.center)):F0} m");
                        Log("visible skinned: " + string.Join("; ", groups));
                        break;
                    }
                    case "lodcull":   // lodcull 1.6: scale the last (cull) transition of every LODGroup, to try a cull distance without a rebuild
                    {
                        float f = F(p, 1, 1f);
                        int c = 0;
                        foreach (var g in FindObjectsByType<LODGroup>())
                        {
                            var lods = g.GetLODs();
                            if (lods.Length == 0) continue;
                            lods[lods.Length - 1].screenRelativeTransitionHeight = Mathf.Min(0.99f, lods[lods.Length - 1].screenRelativeTransitionHeight * f);
                            if (lods.Length > 1 && lods[lods.Length - 1].screenRelativeTransitionHeight >= lods[lods.Length - 2].screenRelativeTransitionHeight) continue;
                            g.SetLODs(lods); c++;
                        }
                        Log($"lodcull x{f} on {c} groups");
                        break;
                    }
                    case "tris":   // tris: triangles of the visible mesh renderers, by mesh, the heaviest first
                    {
                        var cam = Camera.main;
                        var rows = FindObjectsByType<MeshRenderer>().Where(r => r.isVisible && !r.forceRenderingOff)
                            .Select(r => (r, mf: r.GetComponent<MeshFilter>())).Where(x => x.mf != null && x.mf.sharedMesh != null)
                            .GroupBy(x => x.mf.sharedMesh.name.Split(' ')[0])
                            .Select(g => (name: g.Key, n: g.Count(), tris: g.Sum(x => { long t = 0; var m = x.mf.sharedMesh; for (int k = 0; k < m.subMeshCount; k++) t += (long)m.GetIndexCount(k) / 3; return t; }),
                                far: g.Max(x => Vector3.Distance(cam.transform.position, x.r.bounds.center))))
                            .OrderByDescending(x => x.tris).Take(14);
                        Log("tris: " + string.Join("; ", rows.Select(x => $"{x.name} x{x.n} {x.tris / 1000}k to {x.far:F0} m")));
                        break;
                    }
                    case "meshlod":   // meshlod 4: QualitySettings.meshLodThreshold (higher picks coarser mesh LODs sooner)
                        QualitySettings.meshLodThreshold = F(p, 1, 1f);
                        Log($"meshLodThreshold {QualitySettings.meshLodThreshold:F2}");
                        break;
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
                    case "faceat":   // faceat 150 484: turn the character toward a point on the map
                    {
                        Vector3 d = new Vector3(F(p, 1, 0f), 0f, F(p, 2, 0f)) - me.transform.position; d.y = 0f;
                        if (d.sqrMagnitude > 0.01f) me.transform.rotation = Quaternion.LookRotation(d);
                        yield return new WaitForSeconds(0.2f);
                        break;
                    }
                    case "client":
                        Log($"hp {me.Vitals.Health.Value}/{me.Vitals.MaxHealth.Value} dead {me.Vitals.Dead.Value} pos ({me.transform.position.x:F1},{me.transform.position.y:F1},{me.transform.position.z:F1}) bound {me.BoundMonolith.Value}");
                        break;
                    case "body":     // body [player name]: log the look and every worn body part (yours, or theirs)
                    case "bodyhas":  // bodyhas <slot> [text] [player]: check a part is worn and shown (its key containing text)
                    case "bodylacks":// bodylacks <slot> [player]: check a part is off, or hidden
                    {
                        string who = cmd == "body" ? (p.Length > 1 ? p[1] : null) : cmd == "bodyhas" ? (p.Length > 3 ? p[3] : null) : (p.Length > 2 ? p[2] : null);
                        PlayerCharacter pc = who == null ? me : UnityEngine.Object.FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None).FirstOrDefault(x => x.CharacterName.Value == who);
                        yield return new WaitForSeconds(0.3f);   // a gear change just sent takes a moment to come back
                        if (pc == null || pc.Person == null) { Log($"{cmd}: no body for {who ?? "me"}"); break; }
                        string desc = HumanBodies.Describe(pc.Person.Human);
                        if (cmd == "body") { Log($"body {pc.CharacterName.Value} look {pc.Look.Value} gear [{pc.Appearance.Value}]: {desc}"); break; }
                        string slot = p.Length > 1 ? p[1] : "?";
                        string part = desc.Split(' ').FirstOrDefault(x => x.StartsWith(slot + "="));
                        bool worn = part != null && !part.EndsWith("(hidden)");
                        bool ok = cmd == "bodyhas" ? worn && (p.Length < 3 || part.Contains(p[2])) : !worn;
                        Log($"body check {(ok ? "ok" : "FAILED")}: {cmd} {string.Join(" ", p, 1, p.Length - 1)} -> {part ?? "(none)"}");
                        break;
                    }
                    case "holo":     // holo: stone downloads and corpse sweeps played, how many run now, and anything left behind
                    {                // (renderers still on the IntroSubject shader or forced off, outside a running effect)
                        int running = UnityEngine.Object.FindObjectsByType<StoneWakeFx>(FindObjectsSortMode.None).Length
                                    + UnityEngine.Object.FindObjectsByType<CorpseSweepFx>(FindObjectsSortMode.None).Length;
                        int stuckMat = 0, stuckOff = 0;
                        foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        {
                            if (r.GetComponentInParent<StoneWakeFx>() != null || r.GetComponentInParent<CorpseSweepFx>() != null) continue;
                            if (r.forceRenderingOff) stuckOff++;
                            foreach (Material m in r.sharedMaterials) if (m != null && m.shader == HoloBody.Shader) { stuckMat++; break; }
                        }
                        Log($"holo: wakes {StoneWakeFx.Played}, sweeps {CorpseSweepFx.Played}, running {running}, renderers on the lattice shader {stuckMat}, forced off {stuckOff}");
                        break;
                    }
                    case "reach":    // reach: every interactable whose range covers you (the prompt is the nearest), and the stones' distances
                    {
                        Vector3 at = me.transform.position;
                        IInteractable near = Interactables.Nearest(at);
                        var inRange = Interactables.All.Where(x => x.Available && Flat(x.Position, at) <= x.Range).Select(x => $"{x.InteractId} {Flat(x.Position, at):F1}m");
                        var stones = Interactables.All.Where(x => x.InteractId.StartsWith("monolith:")).Select(x => $"{x.InteractId} {Flat(x.Position, at):F1}m (range {x.Range:F0})").OrderBy(x => x).Take(3);
                        Log($"reach at ({at.x:F1},{at.z:F1}) yaw {me.transform.eulerAngles.y:F0}: prompt '{near?.Prompt}'; in range [{string.Join(", ", inRange)}]; stones [{string.Join(", ", stones)}]");
                        Talker ruth = Talker.Find("greeter_1");
                        if (ruth != null)
                        {
                            Vector3 d = ruth.transform.position - at; d.y = 0;
                            Log($"reach ruth {d.magnitude:F1}m, off my facing by {Vector3.Angle(me.transform.forward, d):F0} deg");
                        }
                        break;
                    }
                    case "wakers":   // wakers [seconds]: sample the strangers on the bank (where, how fast, animator speed, water, height off the ground)
                    {
                        float secs = p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 0f;
                        var ws = UnityEngine.Object.FindObjectsByType<Talker>(FindObjectsSortMode.None).Where(t => t.IsWaker).OrderBy(t => t.name).ToArray();
                        var start = ws.Select(t => t.transform.position).ToArray();
                        var maxGap = new float[ws.Length]; var maxDepth = new float[ws.Length]; var maxAnim = new float[ws.Length]; var path = new float[ws.Length];
                        var last = (Vector3[])start.Clone();
                        float t0 = Time.time;
                        do
                        {
                            for (int k = 0; k < ws.Length; k++)
                            {
                                Vector3 q = ws[k].transform.position;
                                path[k] += Flat(q, last[k]); last[k] = q;
                                float g = Water.GroundY(q);
                                if (!float.IsNegativeInfinity(g)) maxGap[k] = Mathf.Max(maxGap[k], Mathf.Abs(q.y - g));
                                maxDepth[k] = Mathf.Max(maxDepth[k], Water.Depth(q));
                                var pb = ws[k].GetComponentInChildren<PersonBody>();
                                if (pb != null && pb.Anim != null) maxAnim[k] = Mathf.Max(maxAnim[k], pb.Anim.GetFloat("Speed"));
                            }
                            yield return null;
                        } while (Time.time - t0 < secs);
                        for (int k = 0; k < ws.Length; k++)
                        {
                            Vector3 q = ws[k].transform.position;
                            Log($"waker {ws[k].name} ({q.x:F1},{q.z:F1}) moved {path[k]:F1}m in {secs:F0}s, anim speed max {maxAnim[k]:F1}, depth max {maxDepth[k]:F2}, off ground max {maxGap[k]:F2}, wander {(ws[k].GetComponent<WakerWander>() != null ? "yes" : "NO")}, collider {(ws[k].GetComponent<Collider>()?.enabled == true ? "ON" : "off")}");
                        }
                        if (ws.Length == 0) Log("wakers: none");
                        break;
                    }
                    case "unequip":  // unequip <equipment slot>: take it off into the bag
                        if (p.Length > 1) act.CmdItem("unequip", "eq:" + p[1], null);
                        yield return new WaitForSeconds(0.6f);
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

        static IEnumerator BlowIn(float seconds, Combat.Combatant a, Combat.Combatant d, Combat.BlowKind kind, Combat.BlowOutcome how, int damage)
        {
            yield return new WaitForSeconds(seconds);
            if (a != null && d != null) Combat.Blows.Show(a, d, kind, Combat.BlowHand.Main, how, damage);
        }

        static float F(string[] p, int i, float fallback) =>
            i < p.Length && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }
}
