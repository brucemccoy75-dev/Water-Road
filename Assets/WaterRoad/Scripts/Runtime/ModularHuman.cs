using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// A character assembled from Quaternius' CC0 modular parts on one shared skeleton. Every piece is a
    /// SkinnedMeshRenderer whose bones are rebound by name to this skeleton, so a piece cut for the same rig
    /// can be put on or taken off at runtime (Equip / Unequip), the way armour is. The players' bodies
    /// (HumanBodies) are built on this; Water Road > Build Modular Humans (test) still makes the test prefabs.
    /// </summary>
    [ExecuteAlways]
    public sealed class ModularHuman : MonoBehaviour
    {
        /// <summary>Where a piece goes. One piece per slot; Equip replaces what was there.
        /// Wear is a whole suit over the rest (RebornWear).</summary>
        public enum Slot { Head, Eyes, Brows, Hair, Beard, Hood, Torso, Belt, Arms, Bracers, Shoulders, Legs, Kneepads, Feet, Hands, Wear }

        /// <summary>A slot's colour multiplier and its dye (Stylized _Dye: colour, alpha = amount; clear = none).</summary>
        [System.Serializable] public struct SlotTint { public Slot slot; public Color colour; public Color dye; }

        [SerializeField] Transform skeletonRoot;
        // Reduced meshes per part (test of the slimming pass). With one, every piece is worn at three
        // levels (children "Torso", "Torso@1", "Torso@2") under a LODGroup on this object.
        [SerializeField] ModularHumanLods lods;
        [SerializeField] Transform rootBone;
        // Colour multipliers per slot (skin, hair), kept on the prefab and put back on enable: a property
        // block is not saved with the object.
        [SerializeField] List<SlotTint> tints = new List<SlotTint>();
        // LOD switch points when pieces are equipped with their own level meshes (EquipLevels) and no registry.
        [SerializeField] float[] lodTransitions;
        bool indexed;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Slot, SkinnedMeshRenderer> worn = new Dictionary<Slot, SkinnedMeshRenderer>();
        readonly Dictionary<Slot, SkinnedMeshRenderer[]> levels = new Dictionary<Slot, SkinnedMeshRenderer[]>();
        MaterialPropertyBlock mpb;

        public Animator Anim => GetComponent<Animator>();
        public IReadOnlyDictionary<Slot, SkinnedMeshRenderer> Worn { get { Index(); return worn; } }

        public ModularHumanLods Lods { get => lods; set { lods = value; } }
        public float[] LodTransitions { get => lodTransitions; set { lodTransitions = value; } }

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
            if (!indexed)
            {
                indexed = true;
                levels.Clear();
                foreach (Transform c in transform)
                {
                    if (!c.TryGetComponent(out SkinnedMeshRenderer r)) continue;
                    string n = c.name;
                    int at = n.IndexOf('@'), lv = 0;
                    if (at > 0) { int.TryParse(n.Substring(at + 1), out lv); n = n.Substring(0, at); }
                    if (!System.Enum.TryParse(n, out Slot s)) continue;
                    if (lv == 0) worn[s] = r;
                    if (!levels.TryGetValue(s, out SkinnedMeshRenderer[] arr)) levels[s] = arr = new SkinnedMeshRenderer[Mathf.Max(ModularHumanLods.Levels, lodTransitions?.Length ?? 0)];
                    if (lv < arr.Length) arr[lv] = r;
                }
            }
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
            Mesh[] reduced = lods != null ? lods.Find(mesh) : null;
            return EquipLevels(slot, reduced ?? new[] { mesh }, boneNames, mats, tint);
        }

        /// <summary>Equip a piece given as its level meshes (level 0 nearest), all sharing one bone order.</summary>
        public SkinnedMeshRenderer EquipLevels(Slot slot, Mesh[] reduced, string[] boneNames, Material[] mats, Color? tint = null)
        {
            Index();
            Unequip(slot);
            var set = new SkinnedMeshRenderer[reduced.Length];
            var bs = new Transform[boneNames.Length];
            for (int i = 0; i < bs.Length; i++)
                bs[i] = bones.TryGetValue(boneNames[i], out Transform t) ? t : rootBone;
            for (int l = 0; l < set.Length; l++)
            {
                var go = new GameObject(l == 0 ? slot.ToString() : slot + "@" + l);
                go.transform.SetParent(transform, false);
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = reduced[l];
                r.bones = bs;
                r.rootBone = rootBone;
                r.sharedMaterials = mats;
                r.updateWhenOffscreen = false;
                // Around the root bone (at the feet, in the rig's own axes): big enough for any pose.
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 4.2f);
                set[l] = r;
            }
            worn[slot] = set[0];
            levels[slot] = set;
            if (tint.HasValue) Tint(slot, tint.Value);
            else foreach (SlotTint t in tints) if (t.slot == slot) Paint(t);
            RefreshLods();
            return set[0];
        }

        /// <summary>Rebuild the LODGroup from what is worn: level n of each piece in LOD n, a piece with one
        /// level (no reduced mesh) in every LOD.</summary>
        void RefreshLods()
        {
            float[] tr = lods != null ? lods.transitions : lodTransitions;
            if (tr == null || tr.Length == 0) return;
            if (!TryGetComponent(out LODGroup group)) group = gameObject.AddComponent<LODGroup>();
            var lodList = new LOD[tr.Length];
            for (int l = 0; l < lodList.Length; l++)
            {
                var rs = new List<Renderer>();
                foreach (var kv in levels)
                {
                    if (kv.Value == null) continue;
                    SkinnedMeshRenderer r = kv.Value.Length > l && kv.Value[l] != null ? kv.Value[l] : kv.Value[0];
                    if (r != null) rs.Add(r);
                }
                lodList[l] = new LOD(tr[l], rs.ToArray());
            }
            group.SetLODs(lodList);
            group.RecalculateBounds();
        }

        /// <summary>Hold one level (0 mid, 1 game, 2 far), or -1 for the LODGroup's own choice.</summary>
        public void ForceLevel(int level)
        {
            if (TryGetComponent(out LODGroup g)) g.ForceLOD(level);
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
            var set = levels.TryGetValue(slot, out SkinnedMeshRenderer[] l) ? l : new[] { r };
            levels.Remove(slot);
            foreach (SkinnedMeshRenderer x in set)
            {
                if (x == null) continue;
                if (Application.isPlaying) Destroy(x.gameObject); else DestroyImmediate(x.gameObject);
            }
            RefreshLods();
        }

        public void Show(Slot slot, bool on)
        {
            Index();
            foreach (SkinnedMeshRenderer r in Set(slot)) if (r != null) r.enabled = on;
        }

        void OnEnable()
        {
            foreach (SlotTint t in tints) Paint(t);
        }

        public void Tint(Slot slot, Color c) => Tint(slot, c, Color.clear);

        /// <summary>Multiply `slot` by `c` and dye it `dye` (alpha = how much; clear = no dye).</summary>
        public void Tint(Slot slot, Color c, Color dye)
        {
            tints.RemoveAll(t => t.slot == slot);
            var st = new SlotTint { slot = slot, colour = c, dye = dye };
            tints.Add(st);
            Paint(st);
        }

        void Paint(SlotTint t)
        {
            Index();
            mpb ??= new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer r in Set(t.slot))
            {
                if (r == null) continue;
                if (r.sharedMaterials.Length == 1)
                {
                    // The renderer-wide block, read first: the camera's own-body fade (_DitherFade) lives there too.
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", t.colour);
                    mpb.SetColor("_Dye", t.dye);
                    r.SetPropertyBlock(mpb);
                    continue;
                }
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    r.GetPropertyBlock(mpb, i);
                    mpb.SetColor("_BaseColor", t.colour);
                    mpb.SetColor("_Dye", t.dye);
                    r.SetPropertyBlock(mpb, i);
                }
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

        SkinnedMeshRenderer[] Set(Slot slot)
        {
            Index();
            if (levels.TryGetValue(slot, out SkinnedMeshRenderer[] l)) return l;
            return worn.TryGetValue(slot, out SkinnedMeshRenderer r) ? new[] { r } : System.Array.Empty<SkinnedMeshRenderer>();
        }

        /// <summary>Triangles drawn at one level (0 mid, 1 game, 2 far; the only level without LODs).</summary>
        public int Triangles(int level = 0)
        {
            Index();
            int n = 0;
            foreach (var kv in levels)
            {
                SkinnedMeshRenderer r = kv.Value.Length > level && kv.Value[level] != null ? kv.Value[level] : kv.Value[0];
                if (r != null && r.enabled && r.sharedMesh != null)
                    for (int i = 0; i < r.sharedMesh.subMeshCount; i++) n += (int)r.sharedMesh.GetIndexCount(i) / 3;
            }
            return n;
        }
    }
}
