using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// Traces a body in light (Recharge, 12-20): every frame it is on, the body's skinned meshes are baked in their
    /// current pose and drawn once more with the WRFxRim shader (additive fresnel rim, pushed out a hair), only below
    /// a sweep height so the outline can run up from the feet. Just the body (PersonBody's own renderers), never the
    /// nameplate. Meshes are reused; nothing allocates after the first use.
    /// </summary>
    public sealed class FxOutline
    {
        static Material mat;
        static bool missing;
        static readonly int ColorId = Shader.PropertyToID("_Color"), AlphaId = Shader.PropertyToID("_Alpha"), SweepId = Shader.PropertyToID("_SweepY");
        static readonly List<Renderer> found = new List<Renderer>(32);
        static readonly HashSet<Renderer> lodSkip = new HashSet<Renderer>();

        readonly List<Renderer> parts = new List<Renderer>(16);
        readonly List<Mesh> meshes = new List<Mesh>(16);   // baked pose for skinned parts, the shared mesh for rigid ones
        readonly List<Mesh> bakes = new List<Mesh>(16);
        readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        Transform body;

        public void Begin(Transform caster)
        {
            End();
            if (caster == null) return;
            PlayerCharacter pc = caster.GetComponent<PlayerCharacter>();
            body = pc != null && pc.Person != null ? pc.Person.transform : caster;
            body.GetComponentsInChildren(false, found);
            // Only the nearest LOD: the bodies carry Head/Head@1 pairs that are all enabled (the LODGroup picks),
            // and drawing both doubled the light into a solid gold figure.
            lodSkip.Clear();
            foreach (LODGroup g in body.GetComponentsInChildren<LODGroup>())
            {
                LOD[] lods = g.GetLODs();
                for (int l = 1; l < lods.Length; l++) foreach (Renderer lr in lods[l].renderers) if (lr != null) lodSkip.Add(lr);
            }
            foreach (Renderer r in found)
            {
                if (lodSkip.Contains(r) || (lodSkip.Count == 0 && r.name.EndsWith("@1"))) continue;
                Mesh m = null;
                if (r is SkinnedMeshRenderer smr) m = smr.sharedMesh;
                else if (r is MeshRenderer && r.GetComponent<TextMesh>() == null) m = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null || (!(r is SkinnedMeshRenderer) && r.bounds.size.y > 4f))   // skinned bounds are padded to ~4 m
                    continue;
                parts.Add(r);
                meshes.Add(r is SkinnedMeshRenderer ? null : m);
            }
            while (bakes.Count < parts.Count) { var b = new Mesh { name = "FxOutlineBake" }; b.MarkDynamic(); bakes.Add(b); }
        }

        public void End() { body = null; parts.Clear(); meshes.Clear(); }

        /// <summary>Draw it this frame. sweepY: world height the outline has reached (everything below shows).</summary>
        public void Draw(Color hdr, float strength, float sweepY)
        {
            if (body == null || strength <= 0.003f || missing) return;
            if (mat == null)
            {
                Shader sh = Resources.Load<Shader>("Fx/WRFxRim");
                if (sh == null) { missing = true; Debug.LogWarning("[WaterRoad] fx: outline shader missing"); return; }
                mat = new Material(sh) { name = "FxOutline" };
            }
            props.SetColor(ColorId, hdr);
            props.SetFloat(AlphaId, strength);
            props.SetFloat(SweepId, sweepY);
            var rp = new RenderParams(mat)
            {
                matProps = props,
                layer = body.gameObject.layer,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
            };
            for (int i = 0; i < parts.Count; i++)
            {
                Renderer r = parts[i];
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                Mesh m;
                Matrix4x4 at;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.BakeMesh(bakes[i], true);
                    m = bakes[i];
                    at = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else
                {
                    m = meshes[i];
                    at = r.transform.localToWorldMatrix;
                }
                for (int sub = 0; sub < m.subMeshCount; sub++) Graphics.RenderMesh(rp, m, sub, at);
            }
        }
    }
}
