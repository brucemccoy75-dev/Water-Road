using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad.EditorTools
{
    /// <summary>The test scene and the comparison shots for the modular-humans test.</summary>
    public static partial class ModularHumansBuilder
    {
        const string PeopleRes = "Assets/ThirdParty/People/Resources/People/";
        public static string ShotDir = @"C:\Users\bruce\Neighborhood Watch\modular-shots";

        static RuntimeAnimatorController Controller(bool female) =>
            female ? (RuntimeAnimatorController)AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(PeopleRes + "PersonF.overrideController")
                   : AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PeopleRes + "Person.controller");

        static ModularHumanDemo.Piece P(bool female, string outfit, int tex, Slot slot)
        {
            SkinnedMeshRenderer r = Piece(female, outfit, slot);
            return new ModularHumanDemo.Piece { slot = slot, mesh = r.sharedMesh, bones = BoneNames(r), material = OutfitMat(outfit, tex) };
        }

        /// <summary>The armour steps the layering test walks through on the male peasant.</summary>
        static List<ModularHumanDemo.Step> ArmourSteps()
        {
            SkinnedMeshRenderer hair = HairPiece("Hair_SimpleParted");
            var hairPiece = new ModularHumanDemo.Piece { slot = Slot.Hair, mesh = hair.sharedMesh, bones = BoneNames(hair), material = HairMat(1) };
            ModularHumanDemo.Piece Off(Slot s) => new ModularHumanDemo.Piece { slot = s, remove = true };
            var hands = new ModularHumanDemo.Piece { slot = Slot.Hands, mesh = HandsMesh(false), bones = BoneNames(FullBody(false)), material = SkinMat(false) };
            return new List<ModularHumanDemo.Step>
            {
                new ModularHumanDemo.Step { label = "1 peasant", pieces = new List<ModularHumanDemo.Piece> {
                    P(false, "Peasant", 2, Slot.Torso), P(false, "Peasant", 2, Slot.Arms), P(false, "Peasant", 2, Slot.Legs), P(false, "Peasant", 2, Slot.Feet),
                    Off(Slot.Belt), Off(Slot.Bracers), Off(Slot.Shoulders), Off(Slot.Kneepads), Off(Slot.Hood), hairPiece, hands } },
                new ModularHumanDemo.Step { label = "2 +tunic, belt", pieces = new List<ModularHumanDemo.Piece> {
                    P(false, "Ranger", 1, Slot.Torso), P(false, "Ranger", 1, Slot.Belt) } },
                new ModularHumanDemo.Step { label = "3 +bracers, pauldron", pieces = new List<ModularHumanDemo.Piece> {
                    P(false, "Ranger", 1, Slot.Arms), Off(Slot.Hands), P(false, "Ranger", 1, Slot.Bracers), P(false, "Ranger", 1, Slot.Shoulders) } },
                new ModularHumanDemo.Step { label = "4 +hood, boots, pads", pieces = new List<ModularHumanDemo.Piece> {
                    P(false, "Ranger", 1, Slot.Legs), P(false, "Ranger", 1, Slot.Feet), P(false, "Ranger", 1, Slot.Kneepads), P(false, "Ranger", 1, Slot.Hood), Off(Slot.Hair) } },
            };
        }

        static void Apply(ModularHuman mh, ModularHumanDemo.Step step)
        {
            foreach (var p in step.pieces)
                if (p.remove) mh.Unequip(p.slot);
                else mh.Equip(p.slot, p.mesh, p.bones, new[] { p.material });
        }

        static void BuildTestScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(3, 1, 3);
            ground.GetComponent<Renderer>().sharedMaterial = WaterRoad.World.Look.Make(new Color32(0x6E, 0x7A, 0x4E, 255), 0.05f, WaterRoad.World.Look.Kind.Prop);
            var people = new List<ModularHuman>();
            for (int i = 0; i < Variants.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadVariant(Variants[i].name));
                go.transform.position = new Vector3((i - (Variants.Length - 1) / 2f) * 1.2f, 0, 0);
                go.transform.rotation = Quaternion.Euler(0, 180, 0);
                people.Add(go.GetComponent<ModularHuman>());
            }
            var demo = new GameObject("Modular Human Demo").AddComponent<ModularHumanDemo>();
            demo.people = people.ToArray();
            demo.target = people.First(p => p.name.StartsWith("Q_Peasant_M"));
            demo.steps = ArmourSteps();
            Camera cam = Camera.main;
            cam.transform.position = new Vector3(0, 1.3f, -6.5f);
            cam.transform.rotation = Quaternion.Euler(4, 0, 0);
            EditorSceneManager.SaveScene(scene, TestScene);
        }

        // ------------------------------------------------------------------ shots

        class Fig { public GameObject go; public Animator anim; public string label; public bool female; public ModularHuman mh; }

        static Fig Current(bool female)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(PeopleRes + (female ? "HumanF" : "HumanM") + ".prefab");
            if (src == null) return null;
            var go = Object.Instantiate(src);
            return new Fig { go = go, anim = go.GetComponent<Animator>(), label = female ? "Now (F)" : "Now (M)", female = female };
        }

        static Fig Quat(Variant v)
        {
            var go = Object.Instantiate(LoadVariant(v.name));
            var a = go.GetComponent<Animator>();
            a.runtimeAnimatorController = Controller(v.female);
            return new Fig { go = go, anim = a, label = v.label, female = v.female, mh = go.GetComponent<ModularHuman>() };
        }

        static float GroundY(Vector3 p)
        {
            Terrain t = Terrain.activeTerrain;
            if (t != null) return t.SampleHeight(p) + t.transform.position.y;
            return Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out RaycastHit h, 400f) ? h.point.y : 0f;
        }

        static Vector3 origin, facing, side;

        static void PlaceRow(IList<Fig> figs, float spacing, Vector3 centre)
        {
            for (int i = 0; i < figs.Count; i++)
            {
                Vector3 p = centre + side * ((i - (figs.Count - 1) / 2f) * spacing);
                p.y = GroundY(p);
                figs[i].go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(facing));
            }
        }

        static void Pose(IEnumerable<Fig> figs, float speed, string trigger, bool dead, float seconds, float triggerAt = 0.3f)
        {
            var list = figs.Where(f => f.anim != null).ToList();
            foreach (Fig f in list)
            {
                f.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                f.anim.Rebind();
                if (f.anim.layerCount > 1) f.anim.SetLayerWeight(1, 1f);
                f.anim.SetFloat("Speed", speed);
                f.anim.SetFloat("MoveRate", 1f);
                f.anim.SetBool("Grounded", true);
                f.anim.SetBool("Dead", false);
                f.anim.Update(0f);
            }
            // Outside the player loop nothing re-skins the meshes before cam.Render(): force it per render.
            foreach (Fig f in list) foreach (var r in f.go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = true;
            float dt = 1f / 30f;
            bool fired = false;
            for (float t = 0; t < seconds; t += dt)
            {
                if (!fired && t >= triggerAt)
                {
                    fired = true;
                    foreach (Fig f in list)
                    {
                        // The trigger is set the way PersonBody sets it, and the state is also started directly: in an edit-mode Update the Actions layer's triggers were not taken.
                        if (trigger != null) { f.anim.SetInteger("Variant", 0); f.anim.SetTrigger(trigger); f.anim.Play(trigger + "0", 1, 0f); }
                        if (dead) f.anim.SetBool("Dead", true);
                    }
                }
                foreach (Fig f in list) f.anim.Update(dt);
            }
            if (list.Count > 0)
            {
                Animator a = list[list.Count - 1].anim;
                Transform hr = a.GetBoneTransform(HumanBodyBones.RightHand), lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                poseLog.Append($"  hand {(hr ? (hr.position - a.transform.position).ToString("F2") : "-")} foot {(lf ? (lf.position - a.transform.position).ToString("F2") : "-")}\n");
                var s0 = a.GetCurrentAnimatorStateInfo(0); var s1 = a.layerCount > 1 ? a.GetCurrentAnimatorStateInfo(1) : default;
                poseLog.Append($"  pose speed {speed} trigger {trigger} dead {dead}: L0 {s0.shortNameHash} t {s0.normalizedTime:F2} L1 {s1.shortNameHash} t {s1.normalizedTime:F2} w1 {(a.layerCount > 1 ? a.GetLayerWeight(1) : 0):F2} Swing0 {Animator.StringToHash("Swing0")} Move {Animator.StringToHash("Move")}\n");
            }
        }

        static readonly StringBuilder poseLog = new StringBuilder();
        static readonly List<GameObject> labels = new List<GameObject>();

        static void Label(Fig f, Camera cam, float height = -0.12f, float size = 0.026f)
        {
            var go = new GameObject("label " + f.label);
            var tm = go.AddComponent<TextMesh>();
            tm.text = f.label;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.UpperCenter;
            tm.color = Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            go.transform.position = f.go.transform.position + Vector3.up * (height < 0 ? 0.02f : height) + facing * 0.35f;
            go.transform.rotation = cam.transform.rotation;
            labels.Add(go);
        }

        static void ClearLabels() { foreach (var l in labels) Object.DestroyImmediate(l); labels.Clear(); }

        static void Frame(Camera cam, Vector3 centre, float width, float lookHeight, float camHeight, float vfov, int w, int h)
        {
            cam.fieldOfView = vfov;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * w / h);
            float d = (width * 0.5f) / Mathf.Tan(hfov * 0.5f);
            Vector3 c = centre; c.y = centre.y + lookHeight;
            Vector3 p = centre + facing * d; p.y = centre.y + camHeight;
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(c - p));
        }

        static void Snap(Camera cam, string file, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Directory.CreateDirectory(ShotDir);
            File.WriteAllBytes(Path.Combine(ShotDir, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        /// <summary>Hide everything but the terrain between the camera and the figures (trees, rocks, huts).</summary>
        static void ClearView(Vector3 centre, float halfWidth, float depth, IEnumerable<Fig> keep)
        {
            var mine = new HashSet<Renderer>(keep.SelectMany(f => f.go.GetComponentsInChildren<Renderer>(true)));
            var box = new Bounds(centre + facing * (depth * 0.5f - 1.5f) + Vector3.up * 2f, Vector3.zero);
            Vector3 a = side * halfWidth, b = facing * (depth * 0.5f + 1.5f);
            box.Encapsulate(centre + a + b + Vector3.up * 6f); box.Encapsulate(centre - a - b - Vector3.up * 1f);
            box.Encapsulate(centre + a - b); box.Encapsulate(centre - a + b);
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (!mine.Contains(r) && !(r is ParticleSystemRenderer) && r.bounds.Intersects(box) && r.GetComponentInParent<Terrain>() == null) r.enabled = false;
        }

        static int Tris(GameObject go) =>
            go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Sum(r =>
            {
                Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null) return 0;
                int n = 0;
                for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
                return n;
            });

        static GameObject Weapon(string fbx, Color c)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImport.KayKitDir + "Skeletons/" + fbx + ".fbx");
            var w = Object.Instantiate(src);
            w.name = fbx;
            var mat = WaterRoad.World.Look.Make(c, 0.3f, WaterRoad.World.Look.Kind.Person);
            foreach (Renderer r in w.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            return w;
        }

        /// <summary>A weapon model wrapped in a holder at the origin, with its bounds in the holder's frame.</summary>
        static (Transform holder, Bounds b) Held(string fbx, Color c)
        {
            GameObject w = Weapon(fbx, c);
            var holder = new GameObject(fbx + " holder").transform;
            w.transform.SetParent(holder, true);
            Bounds b = default; bool any = false;
            foreach (Renderer r in w.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return (holder, b);
        }

        static int Axis(Vector3 v, bool longest)
        {
            int a = 0;
            for (int i = 1; i < 3; i++) if (longest ? v[i] > v[a] : v[i] < v[a]) a = i;
            return a;
        }

        static Vector3 Unit(int axis, float sign) { Vector3 d = Vector3.zero; d[axis] = sign; return d; }

        /// <summary>Where each weapon sits, per sex, in its bone's local frame: measured once from the idle pose
        /// (MeasureMounts logs it) and kept here so the attach point is fixed, not re-derived from the pose.
        /// Blade: on hand_r, the grip centre in the fist, +Z the tip, +Y the back of the hand.
        /// Shield: on lowerarm_l, mid-forearm on the outside, +Z the face (boss) direction, +Y towards the hand.</summary>
        public struct Mount { public Vector3 pos; public Quaternion rot; }
        public static readonly Dictionary<(bool female, bool shield), Mount> Mounts = new Dictionary<(bool, bool), Mount>();

        /// <summary>Total blade length, the share that is blade, the thinning of the KayKit blade's chunky cross
        /// section, and the shield's diameter.</summary>
        public const float BladeLength = 0.85f, BladeThin = 0.62f, ShieldSize = 0.44f;

        /// <summary>Measure the mounts on `mh` as it stands (idle): the fist from the hand bones, the forearm's
        /// outer surface from the skinned sleeve, so the shield's back touches it.</summary>
        public static (Mount blade, Mount shield, string log) MeasureMounts(ModularHuman mh)
        {
            Transform root = mh.transform;
            Vector3 chest = (mh.Bone("spine_03") ?? root).position;
            // Blade.
            Transform h = mh.Bone("hand_r"), mid = mh.Bone("middle_01_r"), idx = mh.Bone("index_01_r"), pky = mh.Bone("pinky_01_r");
            Vector3 knuckles = (idx.position - pky.position).normalized;
            Vector3 along = mid.position - h.position;
            Vector3 back = Vector3.Cross(along.normalized, knuckles).normalized;
            if (Vector3.Dot(back, h.position - chest) < 0) back = -back;
            // A closed fist: the grip runs across the palm just below the knuckles, tipped 20 degrees down the fingers.
            Vector3 tip = (knuckles * Mathf.Cos(20f * Mathf.Deg2Rad) + along.normalized * Mathf.Sin(20f * Mathf.Deg2Rad)).normalized;
            Vector3 grip = h.position + along * 0.95f - back * 0.03f;
            Vector3 up = Vector3.ProjectOnPlane(back, tip).normalized;
            var blade = new Mount { pos = h.InverseTransformPoint(grip), rot = Quaternion.Inverse(h.rotation) * Quaternion.LookRotation(tip, up) };

            // Shield.
            Transform la = mh.Bone("lowerarm_l"), hl = mh.Bone("hand_l"), idxl = mh.Bone("index_01_l"), pkyl = mh.Bone("pinky_01_l");
            Vector3 fore = (hl.position - la.position).normalized;
            Vector3 kl = (idxl.position - pkyl.position).normalized;
            Vector3 outward = Vector3.Cross(fore, kl).normalized;
            if (Vector3.Dot(outward, hl.position - chest) < 0) outward = -outward;
            outward = Vector3.ProjectOnPlane(outward, fore).normalized;
            Vector3 centre = Vector3.Lerp(la.position, hl.position, 0.5f);
            // The sleeve's outer surface there: the furthest skinned vertex along `outward` within 4 cm of the
            // centre along the forearm (sleeve, bracer and bare forearm alike).
            float surface = 0.04f;
            var baked = new Mesh();
            foreach (var r in mh.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                string n = r.name.Split('@')[0];
                if (n != "Arms" && n != "Bracers" && n != "Hands") continue;
                if (r.name.Contains("@") ? r.name != n + "@1" : mh.Lods != null) continue;   // the game level only
                r.BakeMesh(baked, true);
                foreach (Vector3 lv in baked.vertices)
                {
                    Vector3 v = r.transform.TransformPoint(lv) - centre;
                    if (Mathf.Abs(Vector3.Dot(v, fore)) > 0.04f) continue;
                    Vector3 radial = Vector3.ProjectOnPlane(v, fore);
                    if (radial.magnitude > 0.15f || Vector3.Dot(radial.normalized, outward) < 0.5f) continue;
                    surface = Mathf.Max(surface, Vector3.Dot(v, outward));
                }
            }
            Object.DestroyImmediate(baked);
            var shield = new Mount { pos = la.InverseTransformPoint(centre + outward * surface), rot = Quaternion.Inverse(la.rotation) * Quaternion.LookRotation(outward, fore) };
            string log = $"blade pos {blade.pos.ToString("F3")} rot {blade.rot.eulerAngles.ToString("F1")}; shield pos {shield.pos.ToString("F3")} rot {shield.rot.eulerAngles.ToString("F1")} (sleeve surface {surface:F3} m out)";
            return (blade, shield, log);
        }

        /// <summary>Blade in the right fist and shield on the left forearm, on child mounts of the bones at the
        /// fixed per-sex offsets (Mounts; measured on this figure when a sex has none yet).</summary>
        public static string Arm(ModularHuman mh, bool female)
        {
            string log = "";
            if (!Mounts.ContainsKey((female, false)))
            {
                var m = MeasureMounts(mh);
                Mounts[(female, false)] = m.blade; Mounts[(female, true)] = m.shield;
                log = (female ? "F " : "M ") + m.log;
            }
            Mount bm = Mounts[(female, false)], sm = Mounts[(female, true)];

            // Blade: its long axis (+ towards the tip, which lies away from the file's origin at the guard) on
            // the mount's +Z, the wide axis of the guard across the fist (mount X), scaled to BladeLength with the
            // cross section thinned; the guard sits ahead of the fist by half the handle, so the grip is in the hand.
            Transform hb = mh.Bone("hand_r");
            var bladeMount = new GameObject("Mount Blade").transform;
            bladeMount.SetParent(hb, false);
            bladeMount.localPosition = bm.pos; bladeMount.localRotation = bm.rot;
            var (bh, bb) = Held("Skeleton_Blade", new Color32(0x9A, 0x98, 0x90, 255));
            int la = Axis(bb.extents, true);
            float tipSign = bb.center[la] >= 0 ? 1 : -1;
            int wa = Axis(Vector3.Scale(bb.extents, Vector3.one - Unit(la, 1)) + Unit(la, -1e6f), true);   // widest other axis
            float length = bb.size[la];
            float handle = tipSign > 0 ? -bb.min[la] : bb.max[la];          // origin to the pommel
            float k = BladeLength / length;
            Vector3 sc = Vector3.one * (BladeThin * k); sc[la] = k;          // in the holder's own axes
            bh.localScale = sc;
            bh.SetParent(bladeMount, false);
            bh.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Unit(la, tipSign), Vector3.Cross(Unit(la, tipSign), Unit(wa, 1))));
            bh.localPosition = Vector3.forward * (handle * k * 0.5f);

            // Shield: its thinnest axis is the face normal, the boss on the side the bounds' centre leans to;
            // the face goes on the mount's +Z and the back face on the mount point, touching the sleeve.
            Transform lb = mh.Bone("lowerarm_l");
            var shieldMount = new GameObject("Mount Shield").transform;
            shieldMount.SetParent(lb, false);
            shieldMount.localPosition = sm.pos; shieldMount.localRotation = sm.rot;
            var (sh, sb) = Held("Skeleton_Shield_Small_A", new Color32(0x7A, 0x52, 0x30, 255));
            int fa = Axis(sb.extents, false);
            float faceSign = sb.center[fa] >= 0 ? 1 : -1;
            int ua = (fa + 1) % 3;
            float ks = ShieldSize / Mathf.Max(sb.size[(fa + 1) % 3], sb.size[(fa + 2) % 3]);
            float backDist = faceSign > 0 ? -sb.min[fa] : sb.max[fa];       // origin to the back face
            Vector3 lateral = sb.center; lateral[fa] = 0;                    // centre the disc on the mount
            sh.localScale = Vector3.one * ks;
            sh.SetParent(shieldMount, false);
            sh.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Unit(fa, faceSign), Unit(ua, 1)));
            sh.localPosition = sh.localRotation * (-lateral * ks) + Vector3.forward * (backDist * ks + 0.004f);
            return log;
        }

        static void Arm(Fig f) => Arm(f.mh, f.female);

        /// <summary>Turn `w` so its longest axis (or its thinnest, for a shield's face) points `towards`, and
        /// scale it so its largest extent is `size` metres.</summary>
        static void Fit(GameObject w, bool longest, Vector3 towards, float size, bool handleAtOrigin)
        {
            w.transform.position = Vector3.zero;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in w.GetComponentsInChildren<Renderer>())
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            Vector3 ext = b.extents;
            int axis = 0;
            for (int i = 1; i < 3; i++)
                if (longest ? ext[i] > ext[axis] : ext[i] < ext[axis]) axis = i;
            Vector3 dir = Vector3.zero; dir[axis] = 1f;
            // The tip lies the far side of the bounds' centre from the grip (the file's origin).
            if (handleAtOrigin && Vector3.Dot(b.center, dir) < 0) dir = -dir;
            w.transform.rotation = Quaternion.FromToRotation(dir, towards) * w.transform.rotation;
            float big = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z)) * 2f;
            if (big > 0.001f) w.transform.localScale *= size / big;
        }
        /// <summary>Open the world at the players' start, lit as in play, and make the shot camera.</summary>
        static Camera ShotWorld(StringBuilder log)
        {
            EditorSceneManager.OpenScene(WorldBuilder.ScenePath, OpenSceneMode.Single);
            // Batch mode never runs the environment update or the dungeon's ambient script.
            Shader.SetGlobalVector("_WRAmbientAdd", Vector4.zero);
            DynamicGI.UpdateEnvironment();
            // In batch mode the SRP Batcher's per-material buffers come out as junk (every material without a
            // property block drew one flat hue, a different one each run): draw these shots without it.
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) urp.useSRPBatcher = false;
            log.Append($"ambient {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} eq {RenderSettings.ambientEquatorColor} ground {RenderSettings.ambientGroundColor} fog {RenderSettings.fog} {RenderSettings.fogColor}\n");
            foreach (var vol in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                log.Append($"volume {vol.name} global {vol.isGlobal} weight {vol.weight} profile {(vol.sharedProfile ? string.Join(",", vol.sharedProfile.components.Where(k => k.active).Select(k => k.GetType().Name)) : "-")}\n");
            Light sun = RenderSettings.sun;
            if (sun == null)
                sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
            facing = sun != null ? -sun.transform.forward : Vector3.forward;
            facing.y = 0;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            facing.Normalize();
            // Light from a quarter to the side reads the shapes better than straight on.
            facing = Quaternion.Euler(0, 30f, 0) * facing;
            // Camera right, so the first figure stands on the left of the shot.
            side = Vector3.Cross(facing, Vector3.up).normalized;
            origin = WorldBuilder.StartSpot;
            origin.y = GroundY(origin);
            log.Append($"spot {origin}, sun {(sun != null ? sun.transform.eulerAngles.ToString() : "none")}\n");

            var camGo = new GameObject("Shot Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            return cam;
        }

        public static void Shots()
        {
            int code = 0;
            var log = new StringBuilder("[ModularHumans] shots\n");
            try
            {
                Build();
                Camera cam = ShotWorld(log);
                var figs = new List<Fig>();
                Fig cm = Current(false), cf = Current(true);
                if (cm != null) figs.Add(cm);
                if (cf != null) figs.Add(cf);
                figs.AddRange(Variants.Select(Quat));
                foreach (Fig f in figs) log.Append($"  {f.label}: {Tris(f.go)} triangles\n");

                const int W = 1800, H = 800;
                PlaceRow(figs, 1.0f, origin);
                ClearView(origin, figs.Count * 0.6f + 1f, 12f, figs);
                Frame(cam, origin, figs.Count * 1.0f + 0.6f, 0.9f, 1.1f, 28f, W, H);
                foreach (Fig f in figs) Label(f, cam);
                Pose(figs, 0f, null, false, 1.0f);
                Snap(cam, "a_lineup_idle.png", W, H);
                Pose(figs, 1.4f, null, false, 0.75f);
                Snap(cam, "b_lineup_walk.png", W, H);
                Pose(figs, 4.6f, null, false, 0.5f);
                Snap(cam, "b_lineup_run.png", W, H);
                Pose(figs, 0f, "Swing", false, 0.78f, 0.3f);
                Snap(cam, "b_lineup_attack.png", W, H);
                Pose(figs, 0f, null, true, 1.9f, 0.2f);
                Snap(cam, "b_lineup_death.png", W, H);
                ClearLabels();

                // (e) faces and hair, four to a shot.
                for (int part = 0; part < 2; part++)
                {
                    var four = figs.Skip(part * 4).Take(4).ToList();
                    foreach (Fig f in figs) f.go.SetActive(four.Contains(f));
                    PlaceRow(four, 0.62f, origin);
                    Pose(four, 0f, null, false, 1.0f);
                    float headY = four.Average(f => f.go.transform.position.y) - origin.y;
                    Frame(cam, origin, 4 * 0.62f + 0.1f, headY + 1.6f, headY + 1.64f, 20f, 1600, 900);
                    foreach (Fig f in four) Label(f, cam, 1.36f, 0.009f);
                    Snap(cam, $"e_faces_{part + 1}.png", 1600, 900);
                    ClearLabels();
                }
                foreach (Fig f in figs) f.go.SetActive(true);

                // (c) the layering test: four copies of the male peasant, each one armour step further on.
                foreach (Fig f in figs) f.go.SetActive(false);
                var steps = ArmourSteps();
                var stages = new List<Fig>();
                for (int s = 0; s < steps.Count; s++)
                {
                    Fig f = Quat(Variants.First(v => v.name == "Q_Peasant_M"));
                    for (int k = 0; k <= s; k++) Apply(f.mh, steps[k]);
                    f.label = steps[s].label;
                    stages.Add(f);
                    log.Append($"  armour step {s} '{steps[s].label}': {Tris(f.go)} triangles, parts {string.Join(",", f.mh.Worn.Keys)}\n");
                }
                PlaceRow(stages, 1.15f, origin);
                Frame(cam, origin, stages.Count * 1.15f + 0.5f, 0.95f, 1.15f, 30f, 1600, 900);
                Pose(stages, 0f, null, false, 1.0f);
                foreach (Fig f in stages) Label(f, cam, -1f, 0.017f);
                Snap(cam, "c_armour_swap.png", 1600, 900);
                ClearLabels();
                foreach (Fig f in stages) f.go.SetActive(false);

                // (d) blade and shield in the hands, idle and mid-swing.
                var armed = new List<Fig>
                {
                    Quat(Variants.First(v => v.name == "Q_Ranger_M")), Quat(Variants.First(v => v.name == "Q_Ranger_M")),
                    Quat(Variants.First(v => v.name == "Q_Ranger_F")), Quat(Variants.First(v => v.name == "Q_Ranger_F")),
                };
                PlaceRow(armed, 1.3f, origin);
                Pose(armed, 0f, null, false, 1.0f);
                foreach (Fig f in armed) Arm(f);
                Pose(new[] { armed[1], armed[3] }, 0f, "Swing", false, 0.78f, 0.3f);
                Frame(cam, origin, armed.Count * 1.3f + 0.4f, 1.0f, 1.25f, 30f, 1600, 900);
                armed[0].label = "M idle"; armed[1].label = "M swing"; armed[2].label = "F idle"; armed[3].label = "F swing";
                foreach (Fig f in armed) Label(f, cam, -1f, 0.018f);
                Snap(cam, "d_weapon_shield.png", 1600, 900);
                ClearLabels();
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset u) u.useSRPBatcher = true;
            Debug.Log(log.ToString() + poseLog);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
