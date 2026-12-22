using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// A person in a cutscene: the same modular body, clothes and gear a player or villager has (PersonBody), on an
    /// object of its own. Either the game's animations play from how it moves (Animate), or its bones are aimed to
    /// a BodyPose (Pose), the way the storyboard's stills were posed.
    /// </summary>
    public sealed class StandIn
    {
        public readonly Transform Root;
        public readonly PersonBody Body;
        readonly List<(Transform t, Vector3 p, Quaternion r)> rest = new List<(Transform, Vector3, Quaternion)>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        bool shown = true;
        readonly Quaternion turn;   // the rig's rest pose faces away from the way it walks

        StandIn(Transform root, PersonBody body)
        {
            Root = root;
            Body = body;
            // The rig stands in its rest pose at creation: every pose is made from there.
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            {
                rest.Add((t, t.localPosition, t.localRotation));
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            }
            Vector3 toes = Bone("ball_l").position - Bone("foot_l").position;
            turn = Vector3.Dot(toes, root.forward) < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            Animate(false);
        }

        /// <summary>A body with this look (HumanLook, or null for the seed's own) and gear (HumanBodies.AppearanceSlots order). Null when the people models aren't here.</summary>
        public static StandIn Make(Transform parent, string name, string seed, string look, ItemDef[] worn = null)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            PersonBody b = PersonBody.Attach(root, seed, look);
            if (b == null || b.Human == null) { Object.Destroy(root.gameObject); return null; }
            var s = new StandIn(root, b);
            if (worn != null) GearVisual.Dress(b, worn);
            return s;
        }

        /// <summary>True: the game's own animations, from how Root moves. False: only what Pose sets.</summary>
        public void Animate(bool on)
        {
            Body.enabled = on;
            Body.Anim.enabled = on;
        }

        public void Show(bool on)
        {
            if (on == shown) return;
            shown = on;
            foreach (Renderer r in Root.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on;
        }

        public Transform Bone(string name) => bones.TryGetValue(name, out Transform t) ? t : Body.transform;

        /// <summary>Hold the pose with the lowest part of the body on the ground at `feet`, facing `facing`.
        /// `normal` tilts someone lying down to the slope.</summary>
        public void Pose(in BodyPose p, Vector3 feet, Vector3 facing, Vector3? normal = null, float sink = 0f)
        {
            foreach (var (t, lp, lr) in rest) if (t != null) t.SetLocalPositionAndRotation(lp, lr);
            facing.y = 0f;
            Quaternion yaw = Quaternion.LookRotation(facing.sqrMagnitude > 1e-5f ? facing : Vector3.forward);
            if (p.lie > 0f) yaw = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal ?? Vector3.up), p.lie) * yaw * Quaternion.Euler(-90f * p.lie, 0f, 0f);
            Root.SetPositionAndRotation(feet, yaw * turn);
            Vector3 right = yaw * Vector3.right, up = yaw * Vector3.up, fwd = yaw * Vector3.forward;

            foreach (string s in new[] { "spine_01", "spine_02", "spine_03" }) Turn(s, p.lean / 3f, right);
            Turn("spine_02", -p.twist, up);
            foreach (string s in new[] { "neck_01", "Head" }) { Turn(s, p.look / 2f, right); Turn(s, -p.turnHead / 2f, up); }
            void Aim(string bone, string child, Vector3 d)
            {
                Transform b = Bone(bone), c = Bone(child);
                b.rotation = Quaternion.FromToRotation(c.position - b.position, -right * d.x + fwd * d.y + up * d.z) * b.rotation;
            }
            Aim("thigh_l", "calf_l", p.thighL); Aim("calf_l", "foot_l", p.calfL);
            Aim("thigh_r", "calf_r", p.thighR); Aim("calf_r", "foot_r", p.calfR);
            Aim("upperarm_l", "lowerarm_l", p.upperarmL); Aim("lowerarm_l", "hand_l", p.lowerarmL);
            Aim("upperarm_r", "lowerarm_r", p.upperarmR); Aim("lowerarm_r", "hand_r", p.lowerarmR);

            float low = float.MaxValue;
            foreach (var (bone, r) in Touches) if (bones.TryGetValue(bone, out Transform t)) low = Mathf.Min(low, t.position.y - r);
            if (low < float.MaxValue) Root.position += Vector3.up * (feet.y - sink - low);
        }

        // The parts of a body that can be on the ground, and how thick it is round the bone there.
        static readonly (string, float)[] Touches =
        {
            ("foot_l", .07f), ("foot_r", .07f), ("ball_l", .025f), ("ball_r", .025f), ("calf_l", .06f), ("calf_r", .06f),
            ("hand_l", .04f), ("hand_r", .04f), ("pelvis", .12f), ("spine_03", .13f), ("Head", .06f), ("lowerarm_l", .05f), ("lowerarm_r", .05f),
        };

        void Turn(string bone, float degrees, Vector3 axis)
        {
            if (degrees == 0f) return;
            Transform b = Bone(bone);
            b.rotation = Quaternion.AngleAxis(degrees, axis) * b.rotation;
        }

        /// <summary>After Pose: stretch a hand ("l" or "r") this much of the way (0..1) to a point.</summary>
        public void Reach(string side, Vector3 target, float amount = 1f)
        {
            Transform a = Bone("upperarm_" + side), b = Bone("lowerarm_" + side), c = Bone("hand_" + side);
            if (amount <= 0f) return;
            target = Vector3.Lerp(c.position, target, amount);
            float ab = Vector3.Distance(a.position, b.position), bc = Vector3.Distance(b.position, c.position);
            Vector3 to = target - a.position;
            float d = Mathf.Clamp(to.magnitude, 0.05f, ab + bc - 0.005f);
            // The elbow keeps to the side it is on, or hangs.
            Vector3 dir = to.normalized, pole = Vector3.ProjectOnPlane(b.position - a.position, dir);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(Vector3.down, dir);
            float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
            Vector3 elbow = a.position + dir * (ab * cos) + pole.normalized * (ab * Mathf.Sqrt(1f - cos * cos));
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * d - b.position) * b.rotation;
        }

        /// <summary>The middle of a hand.</summary>
        public Vector3 Hand(string side)
        {
            Transform h = Bone("hand_" + side), e = Bone("lowerarm_" + side);
            return h.position + (h.position - e.position).normalized * 0.08f;
        }
    }
}
