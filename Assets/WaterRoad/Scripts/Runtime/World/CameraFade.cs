using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterRoad.World
{
    /// <summary>
    /// See-through for the third-person camera (Bruce 12-14). Trees, bushes, posts and small props
    /// standing between the camera and you fade out with a screen-door dither (a 4x4 ordered pattern
    /// in Shaders/Stylized.shader, switched per object by a material property block) and fill back in
    /// when they are out of the way. Shadows stay, so the scene still reads. Walls, buildings and the
    /// ground are not faded: they pull the camera in instead (Blocks, PlayerMotor.Camera.cs).
    ///
    /// Which renderers can fade is worked out once per scene: every static mesh on the stylized
    /// shader that isn't a wall or building (no big box or mesh collider of its own), filed in an 8 m
    /// grid. Each frame only the few cells under the camera-to-player line are checked.
    /// </summary>
    public static class CameraFade
    {
        public const float MaxFade = 0.75f;   // a quarter of the pixels stay: you still see it's there
        const float Cell = 8f, FadeIn = 4f, FadeOut = 2.5f;
        /// <summary>Anything this close to the lens (a canopy the camera sits in) goes fully clear instead of
        /// dithering, so a dot pattern never fills the screen.</summary>
        const float NearLens = 1.8f;

        static readonly Dictionary<long, List<Renderer>> grid = new Dictionary<long, List<Renderer>>();
        static readonly Dictionary<Renderer, (float fade, bool hadBlock)> fading = new Dictionary<Renderer, (float, bool)>();
        static readonly Dictionary<Renderer, float> wanted = new Dictionary<Renderer, float>();
        static readonly List<Renderer> scratch = new List<Renderer>();
        static MaterialPropertyBlock block;
        static readonly int FadeId = Shader.PropertyToID("_DitherFade");
        static int builtFor = -1;
        public static int Eligible { get; private set; }
        public static int Faded => fading.Count;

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

            wanted.Clear();
            // Two lines: to the chest and to the head, so a bush at waist height doesn't hide your legs
            // and a branch at head height doesn't hide your face.
            Mark(camPos, pivot);
            Mark(camPos, player.position + Vector3.up * 0.9f);

            float dt = Time.deltaTime;
            foreach (Renderer r in wanted.Keys)
                if (!fading.ContainsKey(r)) fading[r] = (0f, r.HasPropertyBlock());
            scratch.Clear();
            scratch.AddRange(fading.Keys);
            foreach (Renderer r in scratch)
            {
                if (r == null) { fading.Remove(r); continue; }
                var (f, had) = fading[r];
                bool want = wanted.TryGetValue(r, out float target);
                float nf = Mathf.MoveTowards(f, want ? target : 0f, dt * (want ? FadeIn * (target > MaxFade ? 2f : 1f) : FadeOut));
                if (nf <= 0f && !want)
                {
                    r.GetPropertyBlock(block);
                    block.SetFloat(FadeId, 0f);
                    r.SetPropertyBlock(had ? block : null);   // back to the SRP batcher
                    fading.Remove(r);
                    continue;
                }
                if (Mathf.Approximately(nf, f) && f > 0f) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FadeId, nf);
                r.SetPropertyBlock(block);
                fading[r] = (nf, had);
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
            int x0 = Mathf.FloorToInt((Mathf.Min(from.x, to.x) - 1f) / Cell), x1 = Mathf.FloorToInt((Mathf.Max(from.x, to.x) + 1f) / Cell);
            int z0 = Mathf.FloorToInt((Mathf.Min(from.z, to.z) - 1f) / Cell), z1 = Mathf.FloorToInt((Mathf.Max(from.z, to.z) + 1f) / Cell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!grid.TryGetValue(Key(x, z), out var l)) continue;
                    foreach (Renderer r in l)
                    {
                        if (r == null || !r.isVisible || wanted.ContainsKey(r)) continue;
                        Bounds b = r.bounds;
                        bool nearLens = b.SqrDistance(from) < NearLens * NearLens;
                        // Trim the box a little: a canopy's corners are mostly air.
                        b.extents = new Vector3(b.extents.x * 0.8f, b.extents.y * 0.95f, b.extents.z * 0.8f);
                        b.Expand(0.3f);
                        if (nearLens) wanted[r] = 1f;
                        else if (b.IntersectRay(ray, out float hit) && hit < len) wanted[r] = MaxFade;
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
                kv.Key.SetPropertyBlock(kv.Value.hadBlock ? block : null);
            }
            fading.Clear();
        }
    }
}
