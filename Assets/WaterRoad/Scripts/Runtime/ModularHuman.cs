using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// TEST ONLY (branch modular-humans): a character assembled from Quaternius' CC0 modular parts on one
    /// shared skeleton. Every piece is a SkinnedMeshRenderer whose bones are rebound by name to this
    /// skeleton, so a piece cut for the same rig can be put on or taken off at runtime (Equip / Unequip),
    /// the way armour would be. Nothing in the live game uses this yet; the builder is
    /// Water Road > Build Modular Humans.
    /// </summary>
    [ExecuteAlways]
    public sealed class ModularHuman : MonoBehaviour
    {
        /// <summary>Where a piece goes. One piece per slot; Equip replaces what was there.</summary>
        public enum Slot { Head, Eyes, Brows, Hair, Beard, Hood, Torso, Belt, Arms, Bracers, Shoulders, Legs, Kneepads, Feet, Hands }

        [System.Serializable] public struct SlotTint { public Slot slot; public Color colour; }

        [SerializeField] Transform skeletonRoot;
        [SerializeField] Transform rootBone;
        // Colour multipliers per slot (skin, hair), kept on the prefab and put back on enable: a property
        // block is not saved with the object.
        [SerializeField] List<SlotTint> tints = new List<SlotTint>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Slot, SkinnedMeshRenderer> worn = new Dictionary<Slot, SkinnedMeshRenderer>();
        MaterialPropertyBlock mpb;

        public Animator Anim => GetComponent<Animator>();
        public IReadOnlyDictionary<Slot, SkinnedMeshRenderer> Worn { get { Index(); return worn; } }

        public void Init(Transform skeleton, Transform root)
        {
            skeletonRoot = skeleton;
            rootBone = root;
            bones.Clear();
            Index();
        }

        void Index()
        {
            if (bones.Count == 0 && skeletonRoot != null)
                foreach (Transform t in skeletonRoot.GetComponentsInChildren<Transform>(true))
                    if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            if (worn.Count == 0)
                foreach (Transform c in transform)
                    if (System.Enum.TryParse(c.name, out Slot s) && c.TryGetComponent(out SkinnedMeshRenderer r)) worn[s] = r;
        }

        public Transform Bone(string name)
        {
            Index();
            return bones.TryGetValue(name, out Transform t) ? t : null;
        }

        /// <summary>Put `mesh` in `slot`, skinned to this skeleton: `boneNames` are the mesh's own bone order
        /// (its bindposes stay as authored, so a piece cut on a slightly different rig still sits on ours).</summary>
        public SkinnedMeshRenderer Equip(Slot slot, Mesh mesh, string[] boneNames, Material[] mats, Color? tint = null)
        {
            Index();
            Unequip(slot);
            var go = new GameObject(slot.ToString());
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            var bs = new Transform[boneNames.Length];
            for (int i = 0; i < bs.Length; i++)
                bs[i] = bones.TryGetValue(boneNames[i], out Transform t) ? t : rootBone;
            r.bones = bs;
            r.rootBone = rootBone;
            r.sharedMaterials = mats;
            r.updateWhenOffscreen = false;
            // Around the root bone (at the feet, in the rig's own axes): big enough for any pose.
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 4.2f);
            worn[slot] = r;
            if (tint.HasValue) Tint(slot, tint.Value);
            else foreach (SlotTint t in tints) if (t.slot == slot) Paint(slot, t.colour);
            return r;
        }

        /// <summary>The same as Equip, taking the mesh, bone order and materials from a renderer on any copy
        /// of the rig (an imported FBX, a prefab).</summary>
        public SkinnedMeshRenderer Equip(Slot slot, SkinnedMeshRenderer source, Material[] mats = null, Color? tint = null)
        {
            var names = new string[source.bones.Length];
            for (int i = 0; i < names.Length; i++) names[i] = source.bones[i] != null ? source.bones[i].name : "";
            return Equip(slot, source.sharedMesh, names, mats ?? source.sharedMaterials, tint);
        }

        public void Unequip(Slot slot)
        {
            Index();
            if (!worn.TryGetValue(slot, out SkinnedMeshRenderer r)) return;
            worn.Remove(slot);
            if (r == null) return;
            if (Application.isPlaying) Destroy(r.gameObject); else DestroyImmediate(r.gameObject);
        }

        public void Show(Slot slot, bool on)
        {
            Index();
            if (worn.TryGetValue(slot, out SkinnedMeshRenderer r) && r != null) r.enabled = on;
        }

        void OnEnable()
        {
            foreach (SlotTint t in tints) Paint(t.slot, t.colour);
        }

        public void Tint(Slot slot, Color c)
        {
            tints.RemoveAll(t => t.slot == slot);
            tints.Add(new SlotTint { slot = slot, colour = c });
            Paint(slot, c);
        }

        void Paint(Slot slot, Color c)
        {
            Index();
            if (!worn.TryGetValue(slot, out SkinnedMeshRenderer r) || r == null) return;
            mpb ??= new MaterialPropertyBlock();
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                r.GetPropertyBlock(mpb, i);
                mpb.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpb, i);
            }
        }

        /// <summary>A holder on a bone, oriented in the character's frame at the moment of the call.</summary>
        public Transform Socket(string bone, string name)
        {
            Transform b = Bone(bone);
            if (b == null) return null;
            Transform s = b.Find(name);
            if (s != null) return s;
            s = new GameObject(name).transform;
            s.SetParent(b, false);
            return s;
        }

        public int Triangles()
        {
            int n = 0;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.enabled && r.sharedMesh != null)
                    for (int i = 0; i < r.sharedMesh.subMeshCount; i++) n += (int)r.sharedMesh.GetIndexCount(i) / 3;
            return n;
        }
    }
}
