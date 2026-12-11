using System;
using System.Text;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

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
    public sealed class PlayerMotor : NetworkBehaviour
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
                nextReport = Time.unscaledTime + 3f;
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
            bool run = false, jump = false;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed) input.x -= 1;
                run = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -20f, 70f);
            }

            Vector3 move;
            if (autoWalk)
            {
                float t = Time.time * 0.5f;
                move = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
            }
            else
            {
                Quaternion heading = Quaternion.Euler(0, yaw, 0);
                move = heading * new Vector3(input.x, 0, input.y);
                if (move.sqrMagnitude > 1f) move.Normalize();
            }

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion face = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turnSpeed * Time.deltaTime);
            }

            if (controller.isGrounded)
            {
                verticalVelocity = -1f;
                if (jump) verticalVelocity = jumpSpeed;
            }
            else verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = move * (run ? runSpeed : walkSpeed) + Vector3.up * verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            // Fell off the test plane: back to the middle.
            if (transform.position.y < -20f)
            {
                controller.enabled = false;
                transform.position = new Vector3(0, 2, 0);
                controller.enabled = true;
            }
        }

        private void FollowCamera()
        {
            if (cam == null) return;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = transform.position + Vector3.up * cameraHeight;
            cam.position = pivot - rot * Vector3.forward * cameraDistance;
            cam.rotation = rot;
        }

        /// <summary>-shot path: one screenshot 8 s after spawning, for unattended tests.</summary>
        private System.Collections.IEnumerator Shoot(string path)
        {
            yield return new WaitForSeconds(8f);
            ScreenCapture.CaptureScreenshot(path);
        }

        private int LowestOwner()
        {
            int lowest = int.MaxValue;
            foreach (var p in FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None))
                lowest = Mathf.Min(lowest, p.OwnerId);
            return lowest;
        }

        /// <summary>One log line listing every player this instance can see, for tests.</summary>
        private void Report()
        {
            var sb = new StringBuilder(IsOwner ? $"[WaterRoad] client {OwnerId} sees" : "[WaterRoad] server sees");
            foreach (var p in FindObjectsByType<PlayerMotor>(FindObjectsSortMode.InstanceID))
            {
                Vector3 pos = p.transform.position;
                sb.Append($" | {p.OwnerId}@({pos.x:F1},{pos.z:F1})");
            }
            Debug.Log(sb.ToString());
        }
    }
}
