using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A body drawn for a moment with the terminal's IntroSubject shader (skin below _Solid, cyan lattice up to
    /// _Holo, nothing above), keeping its own textures and colours, then given its own materials back.
    /// Heights are metres above Base. Used by StoneWakeFx (the download) and CorpseSweepFx (the cyan sweeps).
    /// Also hides and shows a body's renderers (forceRenderingOff) while an effect owns it. Client only.
    /// </summary>
    public sealed class HoloBody
    {
        static Shader shader;
        public static Shader Shader => shader != null ? shader : (shader = Resources.Load<Shader>("Intro/IntroSubject"));

        readonly Transform body;
        Renderer[] swapped;
        Material[][] originals;
        readonly List<Material> mats = new List<Material>();
        readonly List<Renderer> hidden = new List<Renderer>();
        public bool Swapped => swapped != null;

        public HoloBody(Transform body) { this.body = body; }

        /// <summary>This frame's step for the effects' own clocks: real time (pauses and slow motion don't stretch
        /// them), except while a fixed-rate recording runs (the bots' record), where it is the recording's frame.</summary>
        public static float Step => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        /// <summary>Keep every renderer of the body off (call each frame while it should be unseen: bodies add parts over a few frames).</summary>
        public void Hide()
        {
            if (body == null) return;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                hidden.Add(r);
            }
        }

        public void Unhide()
        {
            foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }

        public void Swap()
        {
            if (swapped != null || body == null || Shader == null) return;
            var list = new List<Renderer>();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                if ((r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponent<TextMesh>() == null) list.Add(r);
            swapped = list.ToArray();
            originals = new Material[swapped.Length][];
            for (int i = 0; i < swapped.Length; i++)
            {
                Renderer r = swapped[i];
                originals[i] = r.sharedMaterials;
                var dst = new Material[originals[i].Length];
                for (int j = 0; j < dst.Length; j++)
                {
                    Material src = originals[i][j];
                    var m = new Material(Shader);
                    if (src != null)
                    {
                        Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
                        if (tex != null) m.SetTexture("_BaseMap", tex);
                        if (src.HasProperty("_BaseColor")) m.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                    }
                    mats.Add(m);
                    dst[j] = m;
                }
                r.sharedMaterials = dst;
            }
        }

        public void Set(float floor, float holo, float solid, float glitch)
        {
            foreach (Material m in mats)
            {
                m.SetFloat("_Base", floor);
                m.SetFloat("_Holo", holo);
                m.SetFloat("_Solid", solid);
                m.SetFloat("_Glitch", glitch);
            }
        }

        /// <summary>Top of the body's drawn parts, in metres above floor (at least min).</summary>
        public float Top(float floor, float min)
        {
            float top = min;
            if (body == null) return top;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                if ((r is SkinnedMeshRenderer || r is MeshRenderer) && r.GetComponent<TextMesh>() == null)
                    top = Mathf.Max(top, r.bounds.max.y - floor);
            return Mathf.Min(top, 6f);
        }

        public void Restore()
        {
            if (swapped == null) return;
            for (int i = 0; i < swapped.Length; i++) if (swapped[i] != null) swapped[i].sharedMaterials = originals[i];
            swapped = null;
        }

        /// <summary>Give everything back: own materials, renderers on, the temporary materials destroyed.</summary>
        public void Dispose()
        {
            Restore();
            Unhide();
            foreach (Material m in mats) if (m != null) Object.Destroy(m);
            mats.Clear();
        }
    }
}
