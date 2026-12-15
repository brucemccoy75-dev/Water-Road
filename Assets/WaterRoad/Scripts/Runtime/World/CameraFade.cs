using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterRoad.World
{
    /// <summary>
    /// See-through for the third-person camera (Bruce 12-14, circle 12-15). Trees, bushes, posts and
    /// small props standing between the camera and you get a soft see-through circle round you on
    /// screen: only the part in front of you and near you thins out (a screen-door dither in
    /// Shaders/Stylized.shader, _SeeCircle, with a feathered edge), the rest of the tree stays solid,
    /// and the circle eases open and shut instead of the whole object blinking out. Shadows stay.
    /// Walls, buildings and the ground are not faded: they pull the camera in instead (Blocks,
    /// PlayerMotor.Camera.cs). Something right at the lens (a canopy the camera sits in) still goes
    /// clear as a whole (_DitherFade), so a dot pattern never fills the screen.
    ///
    /// Which renderers can fade is worked out once per scene: every static mesh on the stylized
    /// shader that isn't a wall or building (no big box or mesh collider of its own), filed in an 8 m
    /// grid. Each frame only the few cells under the camera-to-player line are checked.
    /// </summary>
    public static class CameraFade
    {
        const float Cell = 8f;
        /// <summary>Seconds for the circle to open, and to close again once the object is out of the way.</summary>
        const float OpenTime = 0.35f, CloseTime = 0.6f;
        /// <summary>How far (m) round the camera-to-chest line an object can be and still need the circle:
        /// the circle's soft edge in Stylized.shader reaches 1.7 m.</summary>
        const float Reach = 1.7f;
        /// <summary>Anything this close to the lens (a canopy the camera sits in) goes fully clear instead of
        /// dithering, so a dot pattern never fills the screen.</summary>
        const float NearLens = 1.8f;

        class State { public float circle, lens; public bool hadBlock; }
        static readonly Dictionary<long, List<Renderer>> grid = new Dictionary<long, List<Renderer>>();
        static readonly Dictionary<Renderer, State> fading = new Dictionary<Renderer, State>();
        static readonly Dictionary<Renderer, bool> wanted = new Dictionary<Renderer, bool>();   // value: at the lens
        static readonly List<Renderer> scratch = new List<Renderer>();
        static MaterialPropertyBlock block;
        static readonly int FadeId = Shader.PropertyToID("_DitherFade");
        static readonly int CircleId = Shader.PropertyToID("_SeeCircle");
        static readonly int SeeAtId = Shader.PropertyToID("_WRSeeAt");
        static int builtFor = -1;
        public static int Eligible { get; private set; }
        public static int Faded => fading.Count;

        /// <summary>Dev: what is see-through right now, with its circle and lens amounts and distance from a point.</summary>
        public static string Describe(Vector3 from)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in fading)
                if (kv.Key != null)
                    sb.Append($"{kv.Key.name} c{kv.Value.circle:F2} l{kv.Value.lens:F2} {Vector3.Distance(from, kv.Key.bounds.center):F1}m; ");
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        /// <summary>Dev: every renderer whose box the line from..to crosses, and whether CameraFade knows it.</summary>
        public static string OnLine(Vector3 from, Vector3 to)
        {
            var known = new HashSet<Renderer>();
            foreach (var l in grid.Values) foreach (var r in l) known.Add(r);
            Vector3 d = to - from;
            var ray = new Ray(from, d.normalized);
            var sb = new System.Text.StringBuilder();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!r.bounds.IntersectRay(ray, out float hit) || hit > d.magnitude) continue;
                Material m = r.sharedMaterial;
                sb.Append($"{r.name}[{r.GetType().Name},{(m != null ? m.shader.name : "-")},{(known.Contains(r) ? "known" : "NOT")},vis {r.isVisible}] at {hit:F1}m size {r.bounds.size.x:F0}x{r.bounds.size.y:F0}x{r.bounds.size.z:F0}; ");
            }
            return sb.ToString();
        }

        /// <summary>Does this collider stop the camera (pull it in) rather than fade?</summary>
        public static bool Blocks(Collider c)
        {
            if (c is TerrainCollider) return true;
            if (c.isTrigger) return false;
            if (c.GetComponentInParent<NetworkObject>() != null) return false;   // people and animals
            return !SmallOrTrunk(c);
        }

        /// <summary>Trunks, posts and pillars (capsules) and anything with a small footprint.</summary>
        static bool SmallOrTrunk(Collider c)
        {
            if (c is CapsuleCollider || c is SphereCollider) return true;
            Bounds b = c.bounds;
            return Mathf.Max(b.size.x, b.size.z) < 3.2f;
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        static void Build()
        {
            builtFor = SceneManager.GetActiveScene().handle;
            grid.Clear();
            Eligible = 0;
            Shader stylized = Shader.Find(Look.ShaderName);
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>())
            {
                Material m = r.sharedMaterial;
                if (m == null || m.shader != stylized || !m.HasProperty(FadeId)) continue;
                Bounds b = r.bounds;
                if (b.size.y < 0.7f || Mathf.Max(b.size.x, b.size.z) > 16f) continue;   // ground clutter; big buildings
                if (r.GetComponentInParent<NetworkObject>() != null) continue;           // people, animals, carried things
                Collider own = r.GetComponent<Collider>();
                if (own != null && !own.isTrigger && !SmallOrTrunk(own)) continue;       // a wall: it blocks instead
                int x0 = Mathf.FloorToInt(b.min.x / Cell), x1 = Mathf.FloorToInt(b.max.x / Cell);
                int z0 = Mathf.FloorToInt(b.min.z / Cell), z1 = Mathf.FloorToInt(b.max.z / Cell);
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        long k = Key(x, z);
                        if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Renderer>();
                        l.Add(r);
                    }
                Eligible++;
            }
            Debug.Log($"[WaterRoad] camera fade: {Eligible} objects can fade");
        }

        /// <summary>Owner, after the camera moves: fade what stands between the camera and the player.</summary>
        public static void Tick(Vector3 camPos, Vector3 pivot, Transform player)
        {
            if (builtFor != SceneManager.GetActiveScene().handle) { Clear(); Build(); }
            if (block == null) block = new MaterialPropertyBlock();

            // The circle's middle: your chest.
            Vector3 chest = player.position + Vector3.up * 1.0f;
            Shader.SetGlobalVector(SeeAtId, new Vector4(chest.x, chest.y, chest.z, 1f));

            wanted.Clear();
            // Two lines: to the chest and to the head, so a bush at waist height doesn't hide your legs
            // and a branch at head height doesn't hide your face.
            Mark(camPos, pivot);
            Mark(camPos, chest);

            float dt = Time.deltaTime;
            foreach (Renderer r in wanted.Keys)
                if (!fading.ContainsKey(r)) fading[r] = new State { hadBlock = r.HasPropertyBlock() };
            scratch.Clear();
            scratch.AddRange(fading.Keys);
            foreach (Renderer r in scratch)
            {
                State st = fading[r];
                if (r == null) { fading.Remove(r); continue; }
                bool want = wanted.TryGetValue(r, out bool atLens);
                float c = Mathf.MoveTowards(st.circle, want ? 1f : 0f, dt / (want ? OpenTime : CloseTime));
                float l = Mathf.MoveTowards(st.lens, want && atLens ? 1f : 0f, dt * (want && atLens ? 6f : 3f));
                if (c <= 0f && l <= 0f && !want)
                {
                    r.GetPropertyBlock(block);
                    block.SetFloat(FadeId, 0f);
                    block.SetFloat(CircleId, 0f);
                    r.SetPropertyBlock(st.hadBlock ? block : null);   // back to the SRP batcher
                    fading.Remove(r);
                    continue;
                }
                if (Mathf.Approximately(c, st.circle) && Mathf.Approximately(l, st.lens) && (c > 0f || l > 0f)) continue;
                st.circle = c; st.lens = l;
                r.GetPropertyBlock(block);
                block.SetFloat(CircleId, Mathf.SmoothStep(0f, 1f, c));   // eased in and out, no snap at either end
                block.SetFloat(FadeId, Mathf.SmoothStep(0f, 1f, l));
                r.SetPropertyBlock(block);
            }
        }

        static void Mark(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.3f) return;
            // Stop a little short of the player, so what you stand in (a bush round your knees) stays.
            len -= 0.6f;
            var ray = new Ray(from, d / d.magnitude);
            float pad = Reach + 1f;
            int x0 = Mathf.FloorToInt((Mathf.Min(from.x, to.x) - pad) / Cell), x1 = Mathf.FloorToInt((Mathf.Max(from.x, to.x) + pad) / Cell);
            int z0 = Mathf.FloorToInt((Mathf.Min(from.z, to.z) - pad) / Cell), z1 = Mathf.FloorToInt((Mathf.Max(from.z, to.z) + pad) / Cell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!grid.TryGetValue(Key(x, z), out var l)) continue;
                    foreach (Renderer r in l)
                    {
                        if (r == null || !r.isVisible) continue;
                        Bounds b = r.bounds;
                        bool nearLens = b.SqrDistance(from) < NearLens * NearLens;
                        if (wanted.TryGetValue(r, out bool had)) { if (nearLens && !had) wanted[r] = true; continue; }
                        // Grow the box by the circle's reach: anything whose leaves could fall inside the circle
                        // gets it. The shader decides pixel by pixel what actually thins out.
                        b.Expand(Reach * 2f);
                        if (nearLens) wanted[r] = true;
                        else if (b.IntersectRay(ray, out float hit) && hit < len) wanted[r] = false;
                    }
                }
        }

        static void Clear()
        {
            foreach (var kv in fading)
            {
                if (kv.Key == null) continue;
                if (block == null) block = new MaterialPropertyBlock();
                kv.Key.GetPropertyBlock(block);
                block.SetFloat(FadeId, 0f);
                block.SetFloat(CircleId, 0f);
                kv.Key.SetPropertyBlock(kv.Value.hadBlock ? block : null);
            }
            fading.Clear();
            Shader.SetGlobalVector(SeeAtId, Vector4.zero);
        }
    }
}
