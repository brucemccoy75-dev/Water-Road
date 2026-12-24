using System;
using System.Linq;
using System.Text;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>
    /// Milestone 1 player: a capsule the owner walks with WASD (Shift runs, Space jumps)
    /// and a third-person camera on the right mouse button.
    /// Movement is owner-authoritative for now: NetworkTransform (client authoritative)
    /// carries the pose to the server and the other clients. Combat and everything else
    /// that matters stays server-side, per the design doc.
    /// -autowalk on the command line walks the owner in a circle (for unattended tests).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class PlayerMotor : NetworkBehaviour
    {
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float runSpeed = 7f;
        [SerializeField] private float jumpSpeed = 5f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float turnSpeed = 720f;

        [Header("Camera")]
        [SerializeField] private float cameraDistance = 6f;
        [SerializeField] private float cameraHeight = 1.6f;
        [SerializeField] private float lookSensitivity = 0.15f;

        private CharacterController controller;
        private Transform cam;
        private float verticalVelocity;
        private float yaw, pitch = 15f;
        private bool autoWalk;
        private float nextReport;
        private float fallSpeed;
        private float nextUnstuck;
        private bool wasGrounded = true;
        private PlayerCharacter character;
        private PlayerActions actions;

        /// <summary>Unattended tests (BotScript): walk to this point, then clear it.</summary>
        public Vector3? BotGoal;
        /// <summary>Bots: walk rather than run to BotGoal; jump once.</summary>
        public bool BotWalk, BotJump;

        /// <summary>Testing (/fly, /speed, the F10 panel). Fly goes through everything:
        /// Space rises, Ctrl sinks, Shift is faster.</summary>
        public static bool DevFly;
        public static float DevSpeed = 1f;
        bool flying, softLanding;
        /// <summary>Set by the client while auto-attacking, so the character turns to its target.</summary>
        public Transform FaceTarget;
        public float Yaw => yaw;
        /// <summary>The camera as the player has it: yaw, pitch, and the distance asked for (walls may hold it closer).</summary>
        public Vector3 View
        {
            get => new Vector3(yaw, pitch, cameraDistance);
            set { yaw = value.x; pitch = Mathf.Clamp(value.y, -20f, 70f); cameraDistance = Mathf.Clamp(value.z, 2.5f, 14f); }
        }

        private static readonly Color[] Palette =
        {
            new Color32(0xE2, 0xB6, 0x5A, 255), // sunlit gold
            new Color32(0x3E, 0x7C, 0x7A, 255), // river teal
            new Color32(0xB0, 0x5A, 0x3C, 255),
            new Color32(0x6B, 0x8F, 0x3A, 255),
            new Color32(0x7A, 0x5C, 0x9E, 255),
        };

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            character = GetComponent<PlayerCharacter>();
            actions = GetComponent<PlayerActions>();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            Tint();
            controller.enabled = IsOwner;
            gameObject.name = $"Player {OwnerId}{(IsOwner ? " (you)" : "")}";
            if (!IsOwner) return;

            string[] args = Environment.GetCommandLineArgs();
            autoWalk = Array.Exists(args, a => a.Equals("-autowalk", StringComparison.OrdinalIgnoreCase));
            int shot = Array.FindIndex(args, a => a.Equals("-shot", StringComparison.OrdinalIgnoreCase));
            if (shot >= 0 && shot + 1 < args.Length) StartCoroutine(Shoot(args[shot + 1]));
            yaw = transform.eulerAngles.y;
            Camera main = Camera.main;
            if (main != null) cam = main.transform;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            // The server only receives the owner's pose; it never simulates the capsule.
            if (!IsClientInitialized) controller.enabled = false;
        }

        private void Tint()
        {
            var r = GetComponentInChildren<Renderer>();
            if (r == null) return;
            var block = new MaterialPropertyBlock();
            Color c = Palette[Mathf.Abs(OwnerId) % Palette.Length];
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextReport && (IsOwner || (IsServerInitialized && !IsClientInitialized && OwnerId == LowestOwner())))
            {
                nextReport = Time.unscaledTime + 10f;
                Report();
            }
            if (!IsOwner) return;
            Move();
        }

        private void LateUpdate()
        {
            if (IsOwner) FollowCamera();
        }

        private void Move()
        {
            Vector2 input = Vector2.zero;
            bool run = false, jump = false, rise = false, dive = false;
            Keyboard kb = Keyboard.current;
            if (kb != null && !Hud.Typing && !Hud.IntroPlaying)
            {
                // The arrow keys move the same way as WASD (Bruce 12-14).
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1;
                run = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
                rise = kb.spaceKey.isPressed;
                dive = kb.ctrlKey.isPressed;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed && !Hud.PointerOverWindow)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -20f, 70f);
            }
            if (mouse != null && !Hud.PointerOverWindow)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) cameraDistance = Mathf.Clamp(cameraDistance - Mathf.Sign(wheel) * 0.8f, 2.5f, 14f);
            }

            Vector3 move;
            if (autoWalk)
            {
                float t = Time.time * 0.5f;
                move = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
            }
            else if (BotGoal.HasValue)
            {
                Vector3 to = BotGoal.Value - transform.position; to.y = 0;
                if (to.magnitude < 1.2f) { BotGoal = null; move = Vector3.zero; }
                else { move = to.normalized; run = !BotWalk; yaw = Quaternion.LookRotation(move).eulerAngles.y; }
            }
            else
            {
                Quaternion heading = Quaternion.Euler(0, yaw, 0);
                move = heading * new Vector3(input.x, 0, input.y);
                if (move.sqrMagnitude > 1f) move.Normalize();
            }

            move = Leash(move);
            if (BotJump) { jump = true; BotJump = false; }
            if (BotDive) dive = true;

            if (DevFly) { swimming = false; Swimming = false; Fly(move, run, kb); return; }
            if (flying) Land();

            // What the server says about us: dead, stunned, rooted, sitting, slowed, faster.
            Vitals vitals = character != null ? character.Vitals : null;
            StatusEffects fx = character != null ? character.Effects : null;
            bool dead = vitals != null && vitals.Dead.Value;
            if (dead || (fx != null && fx.Rooted)) { move = Vector3.zero; jump = false; }
            if (vitals != null && vitals.Sitting.Value)
            {
                if (move.sqrMagnitude > 0.001f || jump) actions.CmdSit(false);
                else move = Vector3.zero;
            }

            // Deep water and stamina (PlayerMotor.Swim.cs): swim past waist deep; running and swimming
            // cost stamina, and with none left you can't run (and in the water you start to drown).
            bool moving = move.sqrMagnitude > 0.001f;
            bool swim = SwimCheck();
            if (swim) jump = false;
            run = Breathe(run, moving, swim, swim && dive && !dead);
            float speed = swim ? SwimSpeed(run) : run ? runSpeed : walkSpeed;
            if (fx != null)
            {
                speed *= 1f + fx.Magnitude(EffectIds.RationSpeed);
                speed *= 1f + fx.Magnitude(EffectIds.FoodSpeed);
                speed *= 1f - Mathf.Clamp01(fx.Magnitude(EffectIds.Slow));
            }
            if (character != null) speed *= 1f + 0.005f * (character.Effective().DEX - 10);
            speed *= DevSpeed;

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion face = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turnSpeed * Time.deltaTime);
            }
            else if (FaceTarget != null && !dead)
            {
                Vector3 to = FaceTarget.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnSpeed * Time.deltaTime);
            }

            if (swim) { SwimMove(move * speed, rise, dive && !dead); return; }

            bool grounded = controller.isGrounded;
            // Sitting on a slope: stay put (the small push that keeps you on the ground walks you downhill, 6 m a minute).
            if (grounded && !moving && !jump && vitals != null && vitals.Sitting.Value &&
                Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.42f, ~0, QueryTriggerInteraction.Ignore))
            {
                verticalVelocity = -1f;
                fallSpeed = 0f;
                wasGrounded = LocalGrounded = true;
                LocalSpeed = 0f;
                return;
            }
            if (grounded)
            {
                if (!wasGrounded && fallSpeed > 14f && !softLanding) actions.CmdLanded(fallSpeed);
                softLanding = false;
                fallSpeed = 0f;
                verticalVelocity = -1f;
                if (jump) verticalVelocity = JumpVelocity();
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
                fallSpeed = Mathf.Max(fallSpeed, -verticalVelocity);
            }
            wasGrounded = grounded;

            Vector3 velocity = move * speed + Vector3.up * verticalVelocity;
            Vector3 before = transform.position;
            controller.Move(velocity * Time.deltaTime);
            Vector3 step = transform.position - before; step.y = 0f;
            WatchStuck(move.magnitude * speed * Time.deltaTime, step.magnitude, vitals != null && vitals.InCombat.Value);
            LocalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            LocalGrounded = controller.isGrounded;

            // Fell out of the world: ask the server for a safe spot.
            if (transform.position.y < -30f && Time.time > nextUnstuck)
            {
                nextUnstuck = Time.time + 3f;
                actions.CmdInteract("unstuck");
            }
        }

        /// <summary>Fly switched off: if we are inside the ground, stand on top of it; no fall damage.</summary>
        void Land()
        {
            flying = false; softLanding = true; verticalVelocity = 0f; fallSpeed = 0f;
            Vector3 p = transform.position;
            foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 300f, Vector3.down, 600f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (!(h.collider is TerrainCollider)) continue;
                if (h.point.y > p.y - 0.5f) Teleport(h.point + Vector3.up * 0.2f, yaw);
                break;
            }
        }

        /// <summary>Testing: free flight through anything, along the camera's heading.</summary>
        void Fly(Vector3 move, bool fast, Keyboard kb)
        {
            flying = true;
            float up = 0f;
            if (kb != null && !Hud.Typing)
            {
                if (kb.spaceKey.isPressed) up += 1f;
                if (kb.leftCtrlKey.isPressed) up -= 1f;
            }
            float speed = runSpeed * 2.5f * DevSpeed * (fast ? 2.5f : 1f);
            if (move.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(move, Vector3.up), turnSpeed * Time.deltaTime);
            controller.enabled = false;
            transform.position += (move + Vector3.up * up) * speed * Time.deltaTime;
            controller.enabled = true;
            verticalVelocity = 0f;
            fallSpeed = 0f;
        }

        /// <summary>Owner: move instantly (respawn, unstuck, test teleports).</summary>
        public void Teleport(Vector3 pos, float newYaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, newYaw, 0));
            controller.enabled = IsOwner;
            yaw = newYaw;
            verticalVelocity = 0f;
            fallSpeed = 0f;
            wasGrounded = true;
            BotGoal = null;
            OnTeleported();
        }

        /// <summary>Test scripts: hold the camera at this yaw from the character's facing (180 = in
        /// front, looking back at them), distance and pitch. Null is the normal mouse camera.</summary>
        public static Vector3? BotCam;

        /// <summary>Jump height from DEX: 1.1 m at 10 DEX, 4 cm more a point, 0.9 to 2.2 m.</summary>
        public static float JumpHeight(int dex) => Mathf.Clamp(1.1f + 0.04f * (dex - 10), 0.9f, 2.2f);

        private float JumpVelocity()
        {
            int dex = 10;
            var pc = GetComponent<PlayerCharacter>();
            try { if (pc != null) dex = pc.Effective().DEX; } catch (System.Exception) { }
            return Mathf.Max(jumpSpeed, Mathf.Sqrt(2f * -gravity * JumpHeight(dex)));
        }

        private void FollowCamera()
        {
            if (cam == null) return;
            Quaternion rot = BotCam.HasValue ? Quaternion.Euler(BotCam.Value.z, transform.eulerAngles.y + BotCam.Value.x, 0) : Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = transform.position + Vector3.up * (BotCam.HasValue ? 1.1f : cameraHeight);
            float cameraDistance = BotCam.HasValue ? BotCam.Value.y : this.cameraDistance;
            // Walls and ground pull the camera in (and it eases back out); trees, bushes and props
            // in the way fade with a dither instead (PlayerMotor.Camera.cs, World/CameraFade.cs).
            // In the maze the camera stays under the hedges' shoulders: looking over the top would solve it.
            if (!BotCam.HasValue && World.EstateLayout.InMaze(pivot)) cameraDistance = Mathf.Min(cameraDistance, 5f);
            float dist = OccludedDistance(pivot, -(rot * Vector3.forward), cameraDistance);
            cam.position = pivot - rot * Vector3.forward * dist;
            cam.rotation = rot;
            AfterCamera(pivot);
            // A short shake on big hits.
            if (shake > 0.001f)
            {
                float t = Time.time * 38f;
                cam.position += rot * new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * shake * 0.5f;
                shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2.2f);
            }
            // A cutscene (UI/ArrivalFlight.cs) takes the camera from here: it reads the pose just set, which is
            // where play will resume, and moves the camera wherever the shot needs it.
            if (Director != null) { Director(cam); Underwater(cam.position); }
        }

        /// <summary>Set by a cutscene to drive the local camera after the follow camera has placed it.</summary>
        public static System.Action<Transform> Director;

        float nextLeashToast;

        /// <summary>Ruth's tutorial bounds (PlayerView.leash*): past them, no step further out and a gentle drift back.</summary>
        Vector3 Leash(Vector3 move)
        {
            WaterRoad.Data.PlayerView v = WaterRoad.Data.PlayerView.Current;
            if (v == null) return move;
            if (!string.IsNullOrEmpty(v.bridgeText)) move = ShutBridges(move, v.bridgeText);
            if (v.leashRadius <= 0f && v.leashMaxX <= 0f) return move;
            Vector3 p = transform.position, n = Vector3.zero;
            float over = 0f;
            if (v.leashRadius > 0f)
            {
                Vector3 off = p - v.leashCenter; off.y = 0;
                if (off.magnitude > v.leashRadius) { over = off.magnitude - v.leashRadius; n = off.normalized; }
            }
            else if (p.x > v.leashMaxX) { over = p.x - v.leashMaxX; n = Vector3.right; }
            if (over <= 0f) return move;
            float outward = Vector3.Dot(move, n);
            if (outward > 0f) move -= n * outward;
            move -= n * Mathf.Clamp01(0.25f + over / 3f) * 0.8f;
            if (move.sqrMagnitude > 1f) move.Normalize();
            LeashToast(v.leashText);
            return move;
        }

        /// <summary>You reached the end of a leash (with the toast, so every 6 s at most).</summary>
        public static event System.Action Leashed;

        void LeashToast(string text)
        {
            if (Time.time < nextLeashToast || string.IsNullOrEmpty(text)) return;
            nextLeashToast = Time.time + 6f;
            Leashed?.Invoke();
            PlayerActions.LocalToast(text);
            Debug.Log("[WaterRoad] leash: " + text);
        }

        /// <summary>No way over the river yet: on the north half of a bridge you get no further, and drift back off it.
        /// Coming home from the far side is always allowed.</summary>
        Vector3 ShutBridges(Vector3 move, string why)
        {
            Vector3 p = transform.position;
            foreach (string id in WaterRoad.World.Wilds.BridgeMarkers)
            {
                WaterRoad.World.WorldMarker m = WaterRoad.World.WorldMarker.Find(id);
                if (m == null) continue;
                Vector3 off = p - m.transform.position;
                if (Mathf.Abs(off.x) > 9f || off.z < 3f || off.z > 13f) continue;
                if (move.z < 0f) { move.z = 0f; LeashToast(why); }
                move.z += 0.3f;
                if (move.sqrMagnitude > 1f) move.Normalize();
                break;
            }
            return move;
        }

        static float shake;
        /// <summary>Shake the local camera (0.2 a knock, 0.6 a heavy blow).</summary>
        public static void Shake(float amount) => shake = Mathf.Max(shake, amount);

        /// <summary>The local player's horizontal speed last frame and whether they were on the ground (for dust).</summary>
        public static float LocalSpeed { get; private set; }
        public static bool LocalGrounded { get; private set; }

        /// <summary>-shot path: one screenshot 8 s after spawning, for unattended tests.</summary>
        private System.Collections.IEnumerator Shoot(string path)
        {
            yield return new WaitForSeconds(8f);
            ScreenCapture.CaptureScreenshot(path);
        }

        private int LowestOwner()
        {
            int lowest = int.MaxValue;
            foreach (var p in FindObjectsByType<PlayerMotor>())
                lowest = Mathf.Min(lowest, p.OwnerId);
            return lowest;
        }

        /// <summary>One log line listing every player this instance can see, for tests.</summary>
        private void Report()
        {
            var sb = new StringBuilder(IsOwner ? $"[WaterRoad] client {OwnerId} sees" : "[WaterRoad] server sees");
            foreach (var p in FindObjectsByType<PlayerMotor>())
            {
                Vector3 pos = p.transform.position;
                sb.Append($" | {p.OwnerId}@({pos.x:F1},{pos.z:F1})");
            }
            Debug.Log(sb.ToString());
        }
    }
}
