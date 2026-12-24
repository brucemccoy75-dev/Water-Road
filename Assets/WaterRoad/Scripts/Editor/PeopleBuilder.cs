using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Water Road > Build People: puts the low-poly bodies from Art/Blender/people.py on the
    /// Human Mega Animations mannequin rigs and builds the animator that drives them.
    ///
    /// Everything it reads and writes is under Assets/ThirdParty (paid pack, kept out of the public
    /// repo). On a fresh clone: python Tools/import_store_assets.py, run people.py in Blender, then
    /// this menu. Without the output, players keep their capsules (PersonBody.Available is false).
    /// </summary>
    public static class PeopleBuilder
    {
        const string Kevin = "Assets/ThirdParty/HumanAnimations";
        const string Out = "Assets/ThirdParty/People";
        const string Res = Out + "/Resources/People";
        const string Male = Kevin + "/Animations/Male/";
        const string Female = Kevin + "/Animations/Female/";

        [System.Serializable]
        class BodyFile
        {
            public string sex;
            public float[] positions, normals, boneWeight, bonePositions;
            public int[] boneIndex, tris0, tris1, tris2;
            public string[] materials, boneNames;
        }

        [MenuItem("Water Road/Build People")]
        public static void Build()
        {
            Directory.CreateDirectory(Res);
            Directory.CreateDirectory(Out + "/Generated");
            AssetDatabase.Refresh();
            var mats = new[]
            {
                TestPlaneBuilder.Mat("Body Skin", new Color32(0xC0, 0x8A, 0x64, 255)),
                TestPlaneBuilder.Mat("Body Cloth", new Color32(0xDD, 0xE3, 0xDC, 255)),
                TestPlaneBuilder.Mat("Body Wrap", new Color32(0x4F, 0x6B, 0x3A, 255)),
            };
            foreach (Material m in mats) { m.SetFloat("_Smoothness", 0.08f); WaterRoad.World.Look.Apply(m, WaterRoad.World.Look.Kind.Person); EditorUtility.SetDirty(m); }
            AnimatorController ctrl = BuildController();
            var femaleCtrl = new AnimatorOverrideController(ctrl) { name = "PersonF" };
            Override(femaleCtrl, "HumanM@Idle01", Female + "Idles/HumanF@Idle01.fbx");
            Override(femaleCtrl, "HumanM@Walk01_Forward", Female + "Movement/Walk/HumanF@Walk01_Forward.fbx");
            Override(femaleCtrl, "HumanM@Run01_Forward", Female + "Movement/Run/HumanF@Run01_Forward.fbx");
            string fpath = Res + "/PersonF.overrideController";
            AssetDatabase.DeleteAsset(fpath);
            AssetDatabase.CreateAsset(femaleCtrl, fpath);

            foreach (var (name, fbx) in Actions) if (Clip(Male + fbx + ".fbx") == null) Debug.LogWarning($"[WaterRoad] people: no clip for {name} ({fbx}); run Tools/import_store_assets.py people");
            string log = BuildBody("M", mats, ctrl) + "\n" + BuildBody("F", mats, femaleCtrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] people built\n" + log);
        }

        static AnimationClip Clip(string fbx)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        static void Override(AnimatorOverrideController o, string original, string fbx)
        {
            AnimationClip c = Clip(fbx);
            if (c == null) return;
            var list = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            o.GetOverrides(list);
            for (int i = 0; i < list.Count; i++)
                if (list[i].Key != null && list[i].Key.name == original) list[i] = new KeyValuePair<AnimationClip, AnimationClip>(list[i].Key, c);
            o.ApplyOverrides(list);
        }

        // ---------------------------------------------------------------- the animator

        static AnimatorController BuildController()
        {
            string path = Res + "/Person.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (string f in new[] { "Speed", "MoveRate", "VSpeed", "Fight", "Stance" }) ctrl.AddParameter(f, AnimatorControllerParameterType.Float);
            foreach (string b in new[] { "Grounded", "Sit", "Dead", "Gathering", "Swimming", "HardLand" }) ctrl.AddParameter(b, AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Variant", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("DeathKind", AnimatorControllerParameterType.Int);
            foreach (string t in new[] { "Swing", "Punch", "Shoot", "Cast", "CastAll", "Hit", "Sheathe", "Unsheathe" }) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);
            var ps = ctrl.parameters;
            foreach (var p in ps) if (p.name == "Grounded") p.defaultBool = true;
            foreach (var p in ps) if (p.name == "MoveRate") p.defaultFloat = 1f;
            ctrl.parameters = ps;

            AnimationClip idle = Clip(Male + "Idles/HumanM@Idle01.fbx");
            AnimationClip walk = Clip(Male + "Movement/Walk/HumanM@Walk01_Forward.fbx");
            AnimationClip run = Clip(Male + "Movement/Run/HumanM@Run01_Forward.fbx");
            AnimationClip sprint = Clip(Male + "Movement/Sprint/HumanM@Sprint01_Forward.fbx");

            // Base layer: locomotion blended on real ground speed (PersonBody feeds it in m/s).
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            var tree = Tree(ctrl, "Move", "Speed");
            // Standing: the plain idle, or (Fight 1) the stance for what is in the hands (Stance = PersonBody.Style).
            var stance = Tree(ctrl, "Stances", "Stance");
            string[] stances = { "Combat/HumanM@CombatIdle01", "Combat/1H/HumanM@CombatIdle1H01", "Combat/1H/HumanM@CombatIdle1H01",
                "Combat/2H/HumanM@CombatIdle2H01", "Combat/Polearm/HumanM@CombatIdlePolearm01", "Combat/Bow/HumanM@BowIdle01" };
            for (int i = 0; i < stances.Length; i++) stance.AddChild(Clip(Male + stances[i] + ".fbx"), i);
            var stand = Tree(ctrl, "Stand", "Fight");
            stand.AddChild(idle, 0f);
            stand.AddChild(stance, 1f);
            tree.AddChild(stand, 0f);
            tree.AddChild(walk, Speed(walk, 1.4f));
            tree.AddChild(run, Speed(run, 3.6f));
            tree.AddChild(sprint, Speed(sprint, 6f));
            AnimatorState move = sm.AddState("Move", new Vector3(300, 0));
            move.motion = tree;
            move.speedParameter = "MoveRate";
            move.speedParameterActive = true;
            sm.defaultState = move;

            AnimatorState jump = State(sm, "Jump", Male + "Movement/Jump/HumanM@Jump01.fbx", 300, 120);
            AnimatorState fall = State(sm, "Fall", Male + "Movement/Jump/HumanM@Fall01.fbx", 550, 120);
            // Rising off the ground is a jump (entered a little way into the clip, past its wind-up, since
            // the body is already in the air); stepping off a ledge is a fall. The jump hands over to the
            // fall at the top of the arc, by vertical speed, so there is no hitch waiting for the clip to end.
            var up = To(move, jump, 0.08f);
            up.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            up.AddCondition(AnimatorConditionMode.Greater, 1f, "VSpeed");
            up.offset = 0.2f;
            var off = To(move, fall, 0.2f);
            off.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            off.AddCondition(AnimatorConditionMode.Less, 1.01f, "VSpeed");
            To(jump, fall, 0.25f).AddCondition(AnimatorConditionMode.Less, 0.5f, "VSpeed");
            To(jump, move, 0.12f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            // A real drop onto standing feet bends the knees; landing at a run carries straight on.
            AnimatorState land = State(sm, "Land", Male + "Movement/Jump/HumanM@Jump01 - Land.fbx", 800, 120);
            var knees = To(fall, land, 0.06f);
            knees.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            knees.AddCondition(AnimatorConditionMode.If, 0, "HardLand");
            To(fall, move, 0.12f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            To(land, move, 0.2f).AddCondition(AnimatorConditionMode.Greater, 1f, "Speed");
            To(land, move, 0.2f, 0.7f);

            // Swimming: treading water, or the stroke, by speed.
            var strokes = Tree(ctrl, "Strokes", "Speed");
            strokes.AddChild(Clip(Male + "Movement/Swim/HumanM@SwimIdle01.fbx"), 0.2f);
            strokes.AddChild(Clip(Male + "Movement/Swim/SwimMovement/HumanM@Swim01_Forward.fbx"), 1.2f);
            AnimatorState swim = sm.AddState("Swim", new Vector3(800, 0));
            swim.motion = strokes;
            foreach (AnimatorState from in new[] { move, jump, fall, land }) To(from, swim, 0.3f).AddCondition(AnimatorConditionMode.If, 0, "Swimming");
            To(swim, move, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0, "Swimming");

            AnimatorState sitDown = State(sm, "SitDown", Male + "Misc/Sit/HumanM@SitGround01 - Begin.fbx", 50, 200);
            AnimatorState sit = State(sm, "Sitting", Male + "Misc/Sit/HumanM@SitGround01 - Loop.fbx", 50, 300);
            To(move, sitDown, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Sit");
            To(sitDown, sit, 0.1f, 0.95f);
            To(sitDown, move, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, "Sit");
            To(sit, move, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0, "Sit");

            AnimatorState gather = State(sm, "Gather", Male + "Work/Gathering/HumanM@Gathering01.fbx", 550, 0);
            // A loop held while the server's gathering timer runs (PersonBody sets Gathering).
            To(move, gather, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Gathering");
            To(gather, move, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, "Gathering");
            To(gather, move, 0.15f).AddCondition(AnimatorConditionMode.Greater, 1f, "Speed");

            // Ways to die, picked by DeathKind (PersonBody.Fall): 0, 4, 5 go down forwards, 1-3 backwards, 6 and 7 to a side.
            string[] deaths = { "Death01", "CombatDeath02", "CombatDeath03", "Death02", "CombatDeath04", "Death03", "CombatDeath01", "CombatDeath06" };
            for (int i = 0; i < deaths.Length; i++)
            {
                AnimatorState death = State(sm, i == 0 ? "Death" : "Death" + i, Male + "Combat/HumanM@" + deaths[i] + ".fbx", 550 + 200 * (i % 4), 250 + 60 * (i / 4));
                AnimatorStateTransition die = AnyTo(sm, death, 0.15f);
                die.AddCondition(AnimatorConditionMode.If, 0, "Dead");
                die.AddCondition(AnimatorConditionMode.Equals, i, "DeathKind");
                To(death, move, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
            }

            // Two layers hold the same actions: "Actions" from the waist up, so a swing or a cast plays while the legs
            // keep walking, and "FullBody" over it, which PersonBody brings in when the feet are still (12-24: hips
            // and feet go into the blow). PersonBody plays the states by name on both; the triggers on the first
            // are for the editor's pictures and the terminal's mannequin.
            ctrl.AddLayer("Actions");
            ctrl.AddLayer("FullBody");
            var layers = ctrl.layers;
            layers[1].defaultWeight = 1f;
            layers[1].avatarMask = UpperBody();
            layers[2].defaultWeight = 0f;
            ctrl.layers = layers;
            for (int l = 1; l <= 2; l++)
            {
                AnimatorStateMachine am = ctrl.layers[l].stateMachine;
                AnimatorState empty = am.AddState("Empty", new Vector3(300, 0));
                am.defaultState = empty;
                bool triggers = l == 1;
                foreach (var (name, fbx) in Actions)
                {
                    AnimatorState st = State(am, name, Male + fbx + ".fbx", 600 + 220 * (am.states.Length / 12), 60 * (am.states.Length % 12));
                    if (name == "Stun" || name == "CastLoop") continue;   // held until PersonBody lets go
                    if (name == "KnockFall" || name == "KnockGround") continue;   // each goes on to the next, below
                    To(st, empty, 0.25f, 0.82f);
                    if (triggers) Trigger(am, st, name);
                }
                AnimatorState S(string n) => am.states.First(x => x.state.name == n).state;
                To(S("KnockFall"), S("KnockGround"), 0.05f, 0.97f);
                To(S("KnockGround"), S("KnockUp"), 0.1f, 0.25f);
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>The clip's own ground speed (humanoid root motion), so feet match the ground.</summary>
        static float Speed(AnimationClip c, float fallback)
        {
            float v = c != null ? new Vector3(c.averageSpeed.x, 0, c.averageSpeed.z).magnitude : 0f;
            return v > 0.3f ? v : fallback;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, string fbx, float x, float y)
        {
            AnimatorState s = sm.AddState(name, new Vector3(x, y));
            s.motion = Clip(fbx);
            return s;
        }

        static AnimatorStateTransition To(AnimatorState a, AnimatorState b, float dur, float exit = -1f)
        {
            AnimatorStateTransition t = a.AddTransition(b);
            t.duration = dur;
            t.hasExitTime = exit >= 0f;
            if (exit >= 0f) t.exitTime = exit;
            return t;
        }

        static AnimatorStateTransition AnyTo(AnimatorStateMachine sm, AnimatorState b, float dur)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(b);
            t.duration = dur;
            t.hasExitTime = false;
            t.canTransitionToSelf = false;
            return t;
        }

        static BlendTree Tree(AnimatorController ctrl, string name, string by)
        {
            var t = new BlendTree { name = name, blendParameter = by, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(t, ctrl);
            return t;
        }

        /// <summary>The action states and their clips. PersonBody.Moves has when each blow lands.</summary>
        static readonly (string name, string fbx)[] Actions =
        {
            ("Swing0", "Combat/1H/HumanM@Attack1H01_R"), ("Swing1", "Combat/1H/HumanM@Attack1H02_R"), ("Swing2", "Combat/1H/HumanM@Attack1H03_R"),
            ("Swing3", "Combat/1H/HumanM@Attack1H04_R"), ("Swing4", "Combat/1H/HumanM@Attack1H05_R"),
            ("Off0", "Combat/1H/HumanM@Attack1H01_L"), ("Off1", "Combat/1H/HumanM@Attack1H03_L"),
            ("Dual0", "Combat/1H/HumanM@AttackDW01"), ("Dual1", "Combat/1H/HumanM@AttackDW02"),
            ("Two0", "Combat/2H/HumanM@Attack2H01"), ("Two1", "Combat/2H/HumanM@Attack2H02"), ("Two2", "Combat/2H/HumanM@Attack2H04"),
            ("Pole0", "Combat/Polearm/HumanM@AttackPolearm01"), ("Pole1", "Combat/Polearm/HumanM@AttackPolearm03"),
            ("Punch0", "Combat/Unarmed/HumanM@AttackPunch01_R"), ("Punch1", "Combat/Unarmed/HumanM@AttackPunch02_L"), ("Punch2", "Combat/Unarmed/HumanM@AttackPunch03_R"),
            ("Kick", "Combat/Unarmed/HumanM@AttackKick01_R"),
            ("Shoot", "Combat/Bow/HumanM@BowShot01 - Release"), ("Throw", "Combat/Thrown/Weapon/Spear/HumanM@ThrowSpear01_R"),
            ("Cast", "Combat/Spellcasting/MagicAttacks/Directional/HumanM@MagicAttackDirect1H01_R"),
            ("Cast1", "Combat/Spellcasting/MagicAttacks/Directional/HumanM@MagicAttackDirect2H01"),
            ("CastAll", "Combat/Spellcasting/MagicAttacks/Omnidirectional/HumanM@MagicAttackOmni01"),
            ("CastLoop", "Combat/Spellcasting/HumanM@CastingIdle01"),
            ("Hit", "Combat/HumanM@Damage01"), ("Hit1", "Combat/HumanM@CombatDamage01"), ("Hit2", "Combat/HumanM@Damage03"), ("HitBig", "Combat/HumanM@CombatDamage02"),
            ("Block", "Combat/Shield/HumanM@BlockShield01 - Hit"), ("Parry1", "Combat/1H/HumanM@Parry1H01_R - Hit"), ("Parry2", "Combat/1H/HumanM@ParryDW01 - Hit"),
            ("Parry3", "Combat/2H/HumanM@Parry2H01 - Hit"), ("Parry4", "Combat/Polearm/HumanM@ParryPolearm01 - Hit"), ("Dodge", "Combat/HumanM@Dodge01"),
            ("Stun", "Combat/HumanM@Stun01"),
            ("KnockFall", "Combat/HumanM@Knockdown01 - Fall"), ("KnockGround", "Combat/HumanM@Knockdown01 - Ground"), ("KnockUp", "Combat/HumanM@Knockdown01 - StandUp"),
            // Putting the weapon away at the hip and drawing it (PersonBody moves the weapon part-way through).
            ("Sheathe", "Misc/Unsheathe/HumanM@SheatheHips01_R"), ("Unsheathe", "Misc/Unsheathe/HumanM@UnsheatheHips01_R"),
        };

        /// <summary>The old triggers: Swing and Punch take a Variant, the rest have one state each.</summary>
        static void Trigger(AnimatorStateMachine am, AnimatorState s, string name)
        {
            string trigger = name.TrimEnd('0', '1', '2');
            bool counted = (trigger == "Swing" || trigger == "Punch") && trigger != name;
            if (!counted && !new[] { "Shoot", "Cast", "CastAll", "Hit", "Sheathe", "Unsheathe" }.Contains(name)) return;
            AnimatorStateTransition t = am.AddAnyStateTransition(s);
            t.duration = 0.08f;
            t.hasExitTime = false;
            t.canTransitionToSelf = true;
            t.AddCondition(AnimatorConditionMode.If, 0, trigger);
            if (counted) t.AddCondition(AnimatorConditionMode.Equals, name[name.Length - 1] - '0', "Variant");
        }

        static AvatarMask UpperBody()
        {
            string path = Res + "/UpperBody.mask";
            AssetDatabase.DeleteAsset(path);
            var m = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var p = (AvatarMaskBodyPart)i;
                m.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head || p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm
                    || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------- the bodies

        static string BuildBody(string sex, Material[] mats, RuntimeAnimatorController ctrl)
        {
            string json = $"{Out}/Human{sex}.json";
            if (!File.Exists(json)) return $"{sex}: no {json} (run Art/Blender/people.py)";
            var file = JsonUtility.FromJson<BodyFile>(File.ReadAllText(json));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kevin}/Models/Human{sex}_Model.fbx");
            if (model == null) return $"{sex}: no mannequin (run Tools/import_store_assets.py)";

            GameObject inst = Object.Instantiate(model);
            inst.name = $"Human{sex}";
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            try
            {
                SkinnedMeshRenderer smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                var byName = inst.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

                // Blender world -> Unity world: the signed axis swap and scale that best lays the Blender
                // bone heads over the rig's bones (both files are in T-pose).
                var pairs = new List<(Vector3 b, Vector3 u)>();
                for (int i = 0; i < file.boneNames.Length; i++)
                    if (byName.TryGetValue(file.boneNames[i], out Transform t))
                        pairs.Add((new Vector3(file.bonePositions[i * 3], file.bonePositions[i * 3 + 1], file.bonePositions[i * 3 + 2]), t.position));
                Matrix4x4 fit = Fit(pairs, out float err, out bool flips);

                int n = file.positions.Length / 3;
                var verts = new Vector3[n];
                var norms = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = fit.MultiplyPoint3x4(new Vector3(file.positions[i * 3], file.positions[i * 3 + 1], file.positions[i * 3 + 2]));
                    Vector3 q = fit.MultiplyVector(new Vector3(file.normals[i * 3], file.normals[i * 3 + 1], file.normals[i * 3 + 2]));
                    verts[i] = smr.transform.InverseTransformPoint(p);
                    norms[i] = smr.transform.InverseTransformDirection(q).normalized;
                }

                // Bones the mesh uses, in the order of the file's names; bind poses from the rig's rest pose.
                var used = new List<Transform>();
                var remap = new int[file.boneNames.Length];
                for (int i = 0; i < file.boneNames.Length; i++)
                {
                    remap[i] = -1;
                    if (byName.TryGetValue(file.boneNames[i], out Transform t)) { remap[i] = used.Count; used.Add(t); }
                }
                var weights = new BoneWeight[n];
                int lost = 0;
                for (int i = 0; i < n; i++)
                {
                    var w = new BoneWeight();
                    float total = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int bi = file.boneIndex[i * 4 + k];
                        int ui = bi >= 0 ? remap[bi] : -1;
                        float wt = ui >= 0 ? file.boneWeight[i * 4 + k] : 0f;
                        if (bi >= 0 && ui < 0) lost++;
                        total += wt;
                        switch (k)
                        {
                            case 0: w.boneIndex0 = Mathf.Max(0, ui); w.weight0 = wt; break;
                            case 1: w.boneIndex1 = Mathf.Max(0, ui); w.weight1 = wt; break;
                            case 2: w.boneIndex2 = Mathf.Max(0, ui); w.weight2 = wt; break;
                            case 3: w.boneIndex3 = Mathf.Max(0, ui); w.weight3 = wt; break;
                        }
                    }
                    if (total > 0f) { w.weight0 /= total; w.weight1 /= total; w.weight2 /= total; w.weight3 /= total; }
                    else { w.boneIndex0 = used.IndexOf(byName["B-hips"]); w.weight0 = 1f; }
                    weights[i] = w;
                }
                var bind = used.Select(t => t.worldToLocalMatrix * smr.transform.localToWorldMatrix).ToArray();

                var mesh = new Mesh { name = $"Human{sex}_Low" };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = verts;
                mesh.normals = norms;
                mesh.boneWeights = weights;
                mesh.bindposes = bind;
                mesh.subMeshCount = 3;
                int[][] tris = { file.tris0, file.tris1, file.tris2 };
                for (int s = 0; s < 3; s++)
                {
                    int[] tr = (int[])tris[s].Clone();
                    if (flips)
                        for (int i = 0; i < tr.Length; i += 3) (tr[i + 1], tr[i + 2]) = (tr[i + 2], tr[i + 1]);
                    mesh.SetTriangles(tr, s);
                }
                mesh.RecalculateBounds();
                // Update the mesh asset in place, so the prefab and anything else keep their reference.
                string meshPath = $"{Out}/Generated/Human{sex}_Low.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(mesh, existing);
                    existing.name = mesh.name;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(mesh);
                    mesh = existing;
                }
                else AssetDatabase.CreateAsset(mesh, meshPath);

                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                    if (r != smr) Object.DestroyImmediate(r.gameObject);
                smr.sharedMesh = mesh;
                smr.bones = used.ToArray();
                smr.rootBone = byName["B-hips"];
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = false;
                smr.localBounds = new Bounds(smr.rootBone.InverseTransformPoint(new Vector3(0, 0.9f, 0)), Vector3.one * 2.4f);

                Animator anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                anim.avatar = AssetDatabase.LoadAllAssetsAtPath($"{Kevin}/Models/Human{sex}_Model.fbx").OfType<Avatar>().FirstOrDefault() ?? anim.avatar;

                float height = verts.Length > 0 ? n > 0 ? mesh.bounds.size.y : 0 : 0;
                string prefab = $"{Res}/Human{sex}.prefab";
                PrefabUtility.SaveAsPrefabAsset(inst, prefab);
                return $"{sex}: {n / 3} triangles, {used.Count} bones, fit error {err:0.000} m, mirrored {flips}, lost weights {lost}, height {height:0.00}";
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        /// <summary>Best signed axis permutation and uniform scale from Blender to Unity, by least squares.</summary>
        static Matrix4x4 Fit(List<(Vector3 b, Vector3 u)> pairs, out float err, out bool flips)
        {
            int[][] perms = { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
            Matrix4x4 best = Matrix4x4.identity;
            err = float.MaxValue;
            flips = false;
            foreach (int[] p in perms)
                for (int sgn = 0; sgn < 8; sgn++)
                {
                    var m = Matrix4x4.zero;
                    for (int r = 0; r < 3; r++) m[r, p[r]] = ((sgn >> r) & 1) == 1 ? -1f : 1f;
                    m[3, 3] = 1f;
                    float num = 0, den = 0;
                    foreach (var (b, u) in pairs) { Vector3 mb = m.MultiplyVector(b); num += Vector3.Dot(mb, u); den += mb.sqrMagnitude; }
                    float k = den > 0 ? num / den : 1f;
                    if (k <= 0) continue;
                    float e = 0;
                    foreach (var (b, u) in pairs) e += (m.MultiplyVector(b) * k - u).sqrMagnitude;
                    e = Mathf.Sqrt(e / Mathf.Max(1, pairs.Count));
                    if (e < err)
                    {
                        err = e;
                        best = Matrix4x4.Scale(Vector3.one * k) * m;
                        flips = m.determinant < 0;
                    }
                }
            return best;
        }
    }
}
