using UnityEngine;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Ruth's tutorial (Bruce 12-20): the first Spark, at the wild boar she points you at, gets a camera.
    /// Client only; it starts itself when this player begins (or releases) a Spark at the tutorial boar.
    ///  1. The readying: the camera swings in low over your shoulder, the boar framed past your hand.
    ///  2. The release: spell effects drop to slow motion and the camera chases the bolt down the line.
    ///  3. The hit: the boar is thrown back, stands locked and shaking while the current runs through it, and only
    ///     then drops (Bruce 12-23); the camera slides round it, slowed too.
    ///  4. Back into the play camera. About 5 s; the HUD hides under letterbox bars meanwhile.
    /// Drives the main camera through <see cref="PlayerMotor.Director"/>, like the arrival flight.
    /// </summary>
    public sealed class SparkCam : MonoBehaviour
    {
        const float SwingIn = 0.7f, Chase = 0.75f, Orbit = 3f, Glide = 0.85f, Slow = 0.14f, NoRelease = 2.6f;

        /// <summary>From the hit until the boar drops (the server ends it: GameServer.Tutorial.cs).</summary>
        public const float ShockSeconds = 1.9f;

        static SparkCam current;
        Transform shaken;            // the boar's body while the current has it
        Vector3 shakenPos;
        Quaternion shakenRot;
        bool dropped;
        public static bool Playing => current != null;

        Transform caster, target;
        Animator boarAnim;
        float boarAnimSpeed = 1f;
        float t, released = -1f;
        Vector3 startPos, chaseFrom, endPos;
        Quaternion startRot, endRot;
        float startFov, endFov;
        bool started, gliding;
        float nextSmoke;
        AudioSource audioSrc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SpellFx.Played -= OnPlayed;
            SpellFx.Played += OnPlayed;
        }

        static void OnPlayed(string id, FxPhase phase, Transform caster, Transform target)
        {
            if (id != "spark") return;
            if (current != null)
            {
                if (caster == current.caster) current.Phase(phase);
                return;
            }
            if (phase != FxPhase.Begin && phase != FxPhase.Release) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null || caster == null || target == null || caster.root != me.transform.root) return;
            var npc = target.GetComponentInParent<Npc>();
            if (npc == null || npc.NameOverride.Value != WaterRoad.Server.GameServer.TutorialBoarName) return;
            if (PlayerMotor.Director != null) return;   // something else has the camera
            var go = new GameObject("SparkCam");
            current = go.AddComponent<SparkCam>();
            current.caster = me.transform;
            current.target = npc.transform;
            Debug.Log("[WaterRoad] spark cam starts");
            if (phase == FxPhase.Release) current.Phase(FxPhase.Release);
        }

        void Phase(FxPhase phase)
        {
            if (phase == FxPhase.Release && released < 0f)
            {
                released = Mathf.Max(t, 0.05f);
                SpellFx.Speed = Slow;
                boarAnim = target != null ? target.GetComponentInChildren<Animator>() : null;
                if (boarAnim != null) { boarAnimSpeed = boarAnim.speed; boarAnim.speed = 0.3f; }
                Play(Crack(), 0.75f);
                Play(Swell(), 0.55f);
            }
            else if (phase == FxPhase.Cancel && released < 0f) Finish();
        }

        private void Awake()
        {
            PlayerMotor.Director = Direct;
            Hud.Hidden = true;
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 0f;
        }

        private void Update()
        {
            t += Time.deltaTime;
            if (target == null || caster == null) { Finish(); return; }
            if (released < 0f && t > NoRelease) { Finish(); return; }
            if (released >= 0f)
            {
                float since = t - released;
                // Ozone and a dark curl of smoke off the boar while it goes down.
                if (since > 0.3f && since < Chase + Orbit && Time.time >= nextSmoke && SpellFx.Instance != null)
                {
                    nextSmoke = Time.time + 0.045f;
                    Bounds b = SpellFx.BodyBounds(target);
                    Vector3 at = b.center + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.1f, 0.3f), Random.Range(-0.3f, 0.3f));
                    SpellFx.Emit(SpellFx.Instance.Smoke, at, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.2f), Random.Range(-0.2f, 0.2f)),
                        Random.Range(0.5f, 0.9f), Random.Range(1.6f, 2.4f), new Color32(70, 74, 80, 190));
                    if (Random.value < 0.35f)
                        SpellFx.Emit(SpellFx.Instance.Embers, at, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.8f, 1.6f), Random.Range(-0.5f, 0.5f)),
                            0.05f, 1.2f, SpellFx.Copper);
                }
                if (since > Chase + Orbit + Glide) Finish();
            }
        }

        /// <summary>After the animator has posed it: jerk the whole body about, hardest at first.</summary>
        private void LateUpdate()
        {
            if (released < 0f || dropped || target == null) return;
            var vit = target.GetComponent<WaterRoad.Combat.Vitals>();
            float since = t - released;
            if (vit != null && vit.Dead.Value || since > ShockSeconds + 1.2f)
            {
                dropped = true;
                if (shaken != null) shaken.SetLocalPositionAndRotation(shakenPos, shakenRot);
                if (boarAnim != null) boarAnim.speed = boarAnimSpeed * 0.6f;   // the fall itself, a little slow
                PlayerMotor.Shake(0.3f);
                return;
            }
            if (since < 0.12f || boarAnim == null) return;
            if (shaken == null)
            {
                shaken = boarAnim.transform;
                if (shaken == target) { shaken = null; return; }
                shakenPos = shaken.localPosition; shakenRot = shaken.localRotation;
                PlayerMotor.Shake(0.45f);
            }
            float k = Mathf.Lerp(1f, 0.55f, since / ShockSeconds);
            // On its toes and leaning back from the blow, trembling much faster than anything alive moves.
            shaken.localPosition = shakenPos + new Vector3(Random.Range(-0.05f, 0.05f), 0.06f + Random.Range(0f, 0.05f), Random.Range(-0.05f, 0.05f)) * k;
            shaken.localRotation = shakenRot * Quaternion.Euler(-9f * k + Random.Range(-3f, 3f), Random.Range(-4f, 4f) * k, Random.Range(-7f, 7f) * k);
            if (Random.value < 0.5f && SpellFx.Instance != null)
            {
                Bounds b = SpellFx.BodyBounds(target);
                Vector3 at = b.center + Vector3.Scale(b.extents, Random.onUnitSphere);
                SpellFx.Emit(SpellFx.Instance.Embers, at, Random.insideUnitSphere * 1.4f, Random.Range(0.04f, 0.09f), 0.5f, new Color32(150, 235, 255, 255));
            }
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        Vector3 BoarMid => target != null ? SpellFx.BodyBounds(target).center : caster.position;

        /// <summary>Called at the end of the player's camera follow: cam already sits where play puts it.</summary>
        void Direct(Transform cam)
        {
            Camera c = cam.GetComponent<Camera>();
            if (!started)
            {
                started = true;
                startPos = cam.position; startRot = cam.rotation; startFov = c != null ? c.fieldOfView : 60f;
            }
            Vector3 hand = caster.position + Vector3.up * 1.45f;
            Vector3 mid = BoarMid;
            Vector3 line = mid - hand; line.y = 0;
            Vector3 fwd = line.sqrMagnitude > 0.01f ? line.normalized : caster.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            // Over the right shoulder, low, the boar past the hand.
            Vector3 shoulder = caster.position + right * 0.85f + Vector3.up * 1.6f - fwd * 1.3f;

            Vector3 pos; Quaternion rot; float fov;
            if (released < 0f || t - released < 0f)
            {
                float u = Ease(t / SwingIn);
                pos = Vector3.Lerp(startPos, shoulder, u);
                rot = Quaternion.Slerp(startRot, Quaternion.LookRotation(mid - pos), u);
                fov = Mathf.Lerp(startFov, 46f, u);
                chaseFrom = pos;
            }
            else
            {
                float since = t - released;
                Vector3 side = mid - fwd * 2.4f + right * 1.1f + Vector3.up * 0.35f;
                if (since < Chase)
                {
                    // Down the line behind the bolt.
                    float u = Ease(since / Chase);
                    pos = Vector3.Lerp(chaseFrom, side, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.4f;
                    rot = Quaternion.LookRotation(mid - pos);
                    fov = Mathf.Lerp(46f, 38f, u);
                }
                else if (since < Chase + Orbit)
                {
                    // Round the boar while it smokes and drops.
                    float u = (since - Chase) / Orbit;
                    Vector3 from = side - mid;
                    pos = mid + Quaternion.Euler(0, -48f * Ease(u), 0) * from * Mathf.Lerp(1f, 1.25f, u) + Vector3.up * 0.2f * u;
                    Vector3 look = Vector3.Lerp(mid, mid - Vector3.up * 0.35f, u);
                    rot = Quaternion.LookRotation(look - pos);
                    fov = Mathf.Lerp(38f, 42f, u);
                    endPos = pos; endRot = rot; endFov = fov;
                }
                else
                {
                    // Back into the play camera.
                    if (!gliding) { gliding = true; SpellFx.Speed = 1f; if (boarAnim != null) boarAnim.speed = boarAnimSpeed; }
                    float u = Ease((since - Chase - Orbit) / Glide);
                    pos = Vector3.Lerp(endPos, cam.position, u);
                    rot = Quaternion.Slerp(endRot, cam.rotation, u);
                    fov = Mathf.Lerp(endFov, startFov, u);
                }
            }
            cam.SetPositionAndRotation(pos, rot);
            if (c != null) c.fieldOfView = fov;
        }

        private void OnGUI()
        {
            GUI.depth = -900;
            float bars;
            if (released < 0f) bars = Ease(t / 0.35f);
            else
            {
                float since = t - released;
                bars = 1f - Ease((since - Chase - Orbit) / (Glide * 0.8f));
            }
            float bh = Screen.height * 0.1f * bars;
            Color was = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, bh), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - bh, Screen.width, bh), Texture2D.whiteTexture);
            GUI.color = was;
        }

        void Finish()
        {
            if (current != this) return;
            current = null;
            SpellFx.Speed = 1f;
            if (!dropped && shaken != null) shaken.SetLocalPositionAndRotation(shakenPos, shakenRot);
            if (boarAnim != null) boarAnim.speed = boarAnimSpeed;
            if (PlayerMotor.Director == (System.Action<Transform>)Direct) PlayerMotor.Director = null;
            Hud.Hidden = false;
            // The player camera's own field of view comes back with its next frame of follow.
            Camera main = Camera.main;
            if (main != null && started) main.fieldOfView = startFov;
            Debug.Log("[WaterRoad] spark cam done");
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (current == this) { current = null; SpellFx.Speed = 1f; Hud.Hidden = false; if (PlayerMotor.Director == (System.Action<Transform>)Direct) PlayerMotor.Director = null; }
        }

        void Play(AudioClip clip, float vol) { if (clip != null) audioSrc.PlayOneShot(clip, vol); }

        // ---- Sounds, from the terminal's synth helpers ----

        static AudioClip crack, swell;

        static AudioClip Crack()
        {
            if (crack != null) return crack;
            const int Rate = TerminalIntro.Synth.Rate;
            float[] d = TerminalIntro.Synth.Buf(1.4f);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float tt = (float)i / Rate;
                float n = TerminalIntro.Synth.N();
                lp += (n - lp) * 0.08f;
                // A sharp snap, then a buzzing crackle that thins out.
                float snap = n * Mathf.Exp(-tt * 40f);
                float buzz = Mathf.Sign(Mathf.Sin(tt * 120f * 6.2832f)) * 0.25f * Mathf.Exp(-tt * 3f) * (Random.value < 0.3f ? 1f : 0.2f);
                d[i] = snap * 1.2f + buzz + lp * 0.8f * Mathf.Exp(-tt * 2f);
            }
            return crack = TerminalIntro.Synth.Make("sparkcam_crack", d);
        }

        static AudioClip Swell()
        {
            if (swell != null) return swell;
            const int Rate = TerminalIntro.Synth.Rate;
            float[] d = TerminalIntro.Synth.Buf(3.2f);
            for (int i = 0; i < d.Length; i++)
            {
                float tt = (float)i / Rate;
                float env = Mathf.Clamp01(tt / 0.15f) * Mathf.Exp(-tt * 0.9f);
                float f = Mathf.Lerp(70f, 38f, tt / 3.2f);
                d[i] = (Mathf.Sin(tt * f * 6.2832f) + 0.4f * Mathf.Sin(tt * f * 2.01f * 6.2832f)) * env;
            }
            return swell = TerminalIntro.Synth.Make("sparkcam_swell", d);
        }
    }
}
