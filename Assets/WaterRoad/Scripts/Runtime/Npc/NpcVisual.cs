using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Client-side body for an NPC, blocked out from primitives by shape until the art pass:
    /// chunky, readable silhouettes in palette colours. Bobs while it moves, falls over when dead,
    /// and carries a nameplate (hostile names in Danger red).
    /// </summary>
    public sealed partial class NpcVisual : MonoBehaviour
    {
        static readonly Color DangerRed = new Color32(0xB5, 0x43, 0x2F, 255);
        static readonly Color FogWhite = new Color32(0xDD, 0xE3, 0xDC, 255);
        static readonly Color Basalt = new Color32(0x2B, 0x2D, 0x33, 255);
        static readonly Color Cyan = new Color32(0x5F, 0xE3, 0xE0, 255);
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static Material glow, redGlow;
        static readonly Dictionary<int, Mesh> frusta = new Dictionary<int, Mesh>();
        static readonly Color EyeRed = new Color32(0xE0, 0x40, 0x2A, 255);

        Npc npc;
        Transform body;
        TextMesh plate;
        Vector3 lastPos;
        float bob;
        Renderer[] flicker;
        string builtForm, builtCarried;
        float plateHeight = -1f;
        Animation anim;
        AnimationState aIdle, aWalk, aRun, aSwing, aSwing2, aShoot, aDie, aWake;
        float actUntil;
        bool wasDead;

        public static void Build(Npc npc)
        {
            var v = npc.gameObject.AddComponent<NpcVisual>();
            v.npc = npc;
            v.Make();
        }

        internal static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = WaterRoad.World.Look.Make(c, 0.12f, WaterRoad.World.Look.Kind.Person);
            mats[c] = m;
            return m;
        }

        static Material Glow()
        {
            if (glow != null) return glow;
            glow = WaterRoad.World.Look.Make(Cyan, 0.4f, WaterRoad.World.Look.Kind.Architect);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", Cyan * 4.5f);
            return glow;
        }

        /// <summary>The Reborn's eyes: ember red, bright enough for the bloom to catch in the dark.</summary>
        internal static Material RedGlow()
        {
            if (redGlow != null) return redGlow;
            redGlow = WaterRoad.World.Look.Make(EyeRed, 0.4f, WaterRoad.World.Look.Kind.Architect);
            redGlow.EnableKeyword("_EMISSION");
            redGlow.SetColor("_EmissionColor", EyeRed * 6f);
            return redGlow;
        }

        /// <summary>A tapered tube (r0 at the bottom, r1 at the top, 1 m tall): robes and hoods. Cached by shape.</summary>
        internal static Mesh Frustum(float r0, float r1)
        {
            int key = Mathf.RoundToInt(r0 * 1000) * 10000 + Mathf.RoundToInt(r1 * 1000);
            if (frusta.TryGetValue(key, out Mesh m) && m != null) return m;
            const int n = 10;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0));
                v.Add(new Vector3(Mathf.Cos(a) * r1, 1f, Mathf.Sin(a) * r1));
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = ((i + 1) % n) * 2;
                t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }
            int top = v.Count; v.Add(new Vector3(0, 1f, 0));
            for (int i = 0; i < n; i++) t.AddRange(new[] { top, ((i + 1) % n) * 2 + 1, i * 2 + 1 });
            m = new Mesh { name = "Frustum" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            frusta[key] = m;
            return m;
        }

        GameObject Tube(Vector3 pos, float r0, float r1, float h, Color c, Vector3 euler = default)
        {
            var go = new GameObject("Tube", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(body, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = new Vector3(1f, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Frustum(r0, r1);
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(c);
            return go;
        }

        /// <summary>The colour a carried weapon is drawn in: its item's (a rare one shows its colour), else the usual.</summary>
        static Color Steel(ItemDef it, Color usual) => it != null && (it.rare || it.ultra) ? it.color : usual;

        GameObject Part(PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default, Material m = null)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(body, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = m != null ? m : Mat(c);
            return go;
        }

        void Make()
        {
            person = null;
            suited = false;
            ember = null;
            zap = null;
            EnemyDef d = npc.Def;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            float s = d != null ? d.size : 1f;
            body.localScale = Vector3.one * s;
            Color c = d != null ? d.color : Color.gray;
            Color dark = Color.Lerp(c, Basalt, 0.45f);
            builtForm = npc.Form.Value ?? "";
            builtCarried = npc.Carried.Value ?? "";
            ItemDef wpn = npc.CarriedWeapon;   // only what it carries shows (Npc.RollCarried)
            plateHeight = -1f;
            flicker = null;
            anim = null;
            beast = null;
            if (builtForm.Length > 0 && MakeForm(builtForm, c, dark)) { }
            else if (d != null && !string.IsNullOrEmpty(d.model) && MakeModel(d.model, c, dark)) { }
            else if (d != null && d.animal && MakeAnimal(d, c, dark)) { }
            else switch (d != null ? d.shape : EnemyShape.Humanoid)
            {
                case EnemyShape.Boar:
                    Part(PrimitiveType.Capsule, new Vector3(0, 0.55f, 0), new Vector3(0.7f, 0.6f, 0.75f), c, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(0, 0.6f, 0.62f), new Vector3(0.42f, 0.4f, 0.4f), dark);
                    Part(PrimitiveType.Cube, new Vector3(0.14f, 0.5f, 0.86f), new Vector3(0.05f, 0.05f, 0.18f), FogWhite, new Vector3(-30, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(-0.14f, 0.5f, 0.86f), new Vector3(0.05f, 0.05f, 0.18f), FogWhite, new Vector3(-30, 0, 0));
                    Legs(0.22f, 0.32f, 0.3f, dark);
                    Part(PrimitiveType.Cube, new Vector3(0, 0.88f, -0.05f), new Vector3(0.08f, 0.14f, 0.7f), dark); // bristles
                    break;
                case EnemyShape.Wolf:
                case EnemyShape.Stalker:
                    bool cat = d.shape == EnemyShape.Stalker;
                    Part(PrimitiveType.Capsule, new Vector3(0, 0.7f, 0), new Vector3(0.45f, 0.55f, 0.5f), c, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(0, 0.88f, 0.6f), new Vector3(0.3f, 0.3f, 0.38f), c);
                    Part(PrimitiveType.Cube, new Vector3(0, 0.82f, 0.85f), new Vector3(0.16f, 0.14f, 0.22f), dark);
                    if (!cat)
                    {
                        Part(PrimitiveType.Cube, new Vector3(0.09f, 1.08f, 0.55f), new Vector3(0.07f, 0.14f, 0.05f), dark);
                        Part(PrimitiveType.Cube, new Vector3(-0.09f, 1.08f, 0.55f), new Vector3(0.07f, 0.14f, 0.05f), dark);
                    }
                    Part(PrimitiveType.Cube, new Vector3(0, 0.75f, -0.7f), new Vector3(0.1f, 0.1f, cat ? 0.8f : 0.45f), dark, new Vector3(cat ? -10 : 25, 0, 0));
                    Legs(0.17f, 0.45f, 0.36f, dark);
                    break;
                case EnemyShape.Eel:
                    for (int i = 0; i < 5; i++)
                        Part(PrimitiveType.Sphere, new Vector3(Mathf.Sin(i * 0.9f) * 0.15f, 0.25f, 0.9f - i * 0.42f), new Vector3(0.36f - i * 0.04f, 0.3f - i * 0.03f, 0.55f), i == 0 ? dark : c);
                    break;
                case EnemyShape.Husk:
                    Humanoid(c, dark, hunch: 22f);
                    var eye = Part(PrimitiveType.Cube, new Vector3(0.08f, 1.52f, 0.2f), new Vector3(0.05f, 0.05f, 0.05f), Cyan, default, Glow());
                    flicker = new[] { eye.GetComponent<Renderer>() };
                    break;
                case EnemyShape.Robed:
                {
                    // A purple robe to the ground, sleeves, a deep hood with only the eyes lit inside.
                    Color robe = c, shadow = Color.Lerp(c, Basalt, 0.6f);
                    Tube(new Vector3(0, 0.02f, 0), 0.42f, 0.24f, 1.42f, robe);
                    Part(PrimitiveType.Sphere, new Vector3(0, 1.4f, 0), new Vector3(0.56f, 0.3f, 0.42f), robe);
                    Part(PrimitiveType.Cube, new Vector3(0, 0.98f, 0.0f), new Vector3(0.5f, 0.07f, 0.36f), shadow);          // cord belt
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Tube(new Vector3(sx * 0.3f, 1.42f, 0.04f), 0.08f, 0.13f, 0.62f, robe, new Vector3(180f - 12f, 0, sx * 10f));   // sleeve, wider at the cuff
                        Part(PrimitiveType.Sphere, new Vector3(sx * 0.37f, 0.82f, 0.14f), new Vector3(0.1f, 0.1f, 0.1f), new Color32(0xB0, 0x90, 0x78, 255));
                    }
                    Part(PrimitiveType.Sphere, new Vector3(0, 1.66f, 0.02f), new Vector3(0.3f, 0.32f, 0.3f), Basalt);       // the dark in the hood
                    Tube(new Vector3(0, 1.46f, -0.04f), 0.25f, 0.05f, 0.62f, robe, new Vector3(-12f, 0, 0));                 // hood
                    Part(PrimitiveType.Cube, new Vector3(-0.065f, 1.67f, 0.155f), new Vector3(0.055f, 0.03f, 0.03f), EyeRed, default, RedGlow());
                    Part(PrimitiveType.Cube, new Vector3(0.065f, 1.67f, 0.155f), new Vector3(0.055f, 0.03f, 0.03f), EyeRed, default, RedGlow());
                    if (d.behaviour == Tactic.Ranged)
                        Part(PrimitiveType.Sphere, new Vector3(0.38f, 0.95f, 0.32f), new Vector3(0.12f, 0.12f, 0.12f), EyeRed, default, RedGlow());   // the heat over its palm
                    else if (wpn != null)
                        Part(PrimitiveType.Cube, new Vector3(0.4f, 0.85f, 0.38f), new Vector3(0.09f, 0.12f, 0.62f), Steel(wpn, new Color32(0x3E, 0x3B, 0x40, 255)), new Vector3(25, 0, 0));   // its cleaver (or whatever it carries)
                    flicker = null;
                    break;
                }
                case EnemyShape.Skeleton:
                {
                    // Bones and nothing holding them: a skull with red pinpricks, a spine, ribs, thin limbs.
                    Color bone = c, dim = Color.Lerp(c, Basalt, 0.35f);
                    Part(PrimitiveType.Sphere, new Vector3(0, 1.62f, 0.02f), new Vector3(0.24f, 0.27f, 0.27f), bone);
                    Part(PrimitiveType.Cube, new Vector3(0, 1.49f, 0.06f), new Vector3(0.15f, 0.06f, 0.14f), dim);           // jaw
                    Part(PrimitiveType.Cube, new Vector3(-0.055f, 1.64f, 0.13f), new Vector3(0.06f, 0.05f, 0.03f), Basalt);
                    Part(PrimitiveType.Cube, new Vector3(0.055f, 1.64f, 0.13f), new Vector3(0.06f, 0.05f, 0.03f), Basalt);
                    Part(PrimitiveType.Cube, new Vector3(-0.055f, 1.64f, 0.145f), new Vector3(0.022f, 0.022f, 0.01f), EyeRed, default, RedGlow());
                    Part(PrimitiveType.Cube, new Vector3(0.055f, 1.64f, 0.145f), new Vector3(0.022f, 0.022f, 0.01f), EyeRed, default, RedGlow());
                    Part(PrimitiveType.Cylinder, new Vector3(0, 1.1f, -0.02f), new Vector3(0.06f, 0.36f, 0.06f), dim);       // spine
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Cube, new Vector3(0, 1.32f - i * 0.1f, 0.02f), new Vector3(0.42f - i * 0.05f, 0.035f, 0.24f), bone);   // ribs
                    Part(PrimitiveType.Cube, new Vector3(0, 0.78f, 0), new Vector3(0.32f, 0.1f, 0.16f), bone);                // pelvis
                    Part(PrimitiveType.Cube, new Vector3(0, 1.4f, -0.02f), new Vector3(0.48f, 0.05f, 0.08f), bone);           // collar bones
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(PrimitiveType.Cylinder, new Vector3(sx * 0.11f, 0.58f, 0), new Vector3(0.05f, 0.2f, 0.05f), bone);
                        Part(PrimitiveType.Cylinder, new Vector3(sx * 0.11f, 0.2f, 0.02f), new Vector3(0.045f, 0.2f, 0.045f), bone);
                        Part(PrimitiveType.Cube, new Vector3(sx * 0.11f, 0.02f, 0.06f), new Vector3(0.08f, 0.04f, 0.16f), dim);
                        Part(PrimitiveType.Cylinder, new Vector3(sx * 0.27f, 1.2f, 0.04f), new Vector3(0.04f, 0.18f, 0.04f), bone, new Vector3(-15, 0, sx * 8f));
                        Part(PrimitiveType.Cylinder, new Vector3(sx * 0.3f, 0.86f, 0.12f), new Vector3(0.035f, 0.17f, 0.035f), bone, new Vector3(-35, 0, sx * 4f));
                    }
                    break;
                }
                case EnemyShape.Warden:
                    Part(PrimitiveType.Cube, new Vector3(0, 1.6f, 0), new Vector3(1.4f, 1.3f, 1.1f), Basalt);
                    Part(PrimitiveType.Cube, new Vector3(0, 2.45f, 0.15f), new Vector3(0.8f, 0.5f, 0.7f), Basalt);
                    Part(PrimitiveType.Cube, new Vector3(0, 2.5f, 0.52f), new Vector3(0.5f, 0.08f, 0.04f), Cyan, default, Glow());
                    Part(PrimitiveType.Cube, new Vector3(0, 1.6f, 0.56f), new Vector3(0.9f, 0.06f, 0.02f), Cyan, default, Glow());
                    foreach (float x in new[] { -0.55f, 0.55f })
                    {
                        Part(PrimitiveType.Cube, new Vector3(x, 0.5f, 0.3f), new Vector3(0.28f, 1f, 0.28f), Basalt);
                        Part(PrimitiveType.Cube, new Vector3(x, 0.5f, -0.3f), new Vector3(0.28f, 1f, 0.28f), Basalt);
                        Part(PrimitiveType.Cube, new Vector3(x * 1.55f, 1.6f, 0.2f), new Vector3(0.3f, 1.2f, 0.3f), Basalt, new Vector3(-20, 0, 0));
                    }
                    break;
                default:
                    Humanoid(c, dark, 0f);
                    if (d != null && d.group == "raiders" && d.id != "greg")
                    {
                        // Greg's bandits: a red sash knotted on the left, and spears and knives, never bows.
                        Color sash = new Color32(0xA8, 0x32, 0x2A, 255), steel = new Color32(0x8C, 0x8A, 0x82, 255), shaft = new Color32(0x6B, 0x4A, 0x32, 255);
                        Part(PrimitiveType.Cube, new Vector3(0, 0.98f, 0), new Vector3(0.52f, 0.1f, 0.36f), sash);
                        Part(PrimitiveType.Cube, new Vector3(-0.22f, 0.86f, 0.12f), new Vector3(0.08f, 0.24f, 0.04f), sash, new Vector3(0, 0, 12));
                        if (wpn == null) { }   // empty-handed: nothing to show
                        else if (d.behaviour == Tactic.Ranged)
                            for (int k = 0; k < 3; k++)   // a bundle of throwing spears over the shoulder
                                Part(PrimitiveType.Cube, new Vector3(-0.12f + k * 0.06f, 1.25f, -0.2f), new Vector3(0.03f, 1.2f, 0.03f), shaft, new Vector3(0, 0, 25 + k * 4));
                        else if (d.backstab >= 1.5f)
                            foreach (float sx in new[] { -1f, 1f })   // a Commander: a knife in each hand
                                Part(PrimitiveType.Cube, new Vector3(sx * 0.38f, 0.92f, 0.22f), new Vector3(0.04f, 0.04f, 0.42f), steel, new Vector3(20, 0, 0));
                        else
                        {
                            Part(PrimitiveType.Cube, new Vector3(0.38f, 1.05f, 0.25f), new Vector3(0.05f, 0.05f, 2.0f), shaft, new Vector3(20, 0, 0));    // a spear
                            Part(PrimitiveType.Cube, new Vector3(0.38f, 1.4f, 1.18f), new Vector3(0.07f, 0.03f, 0.2f), steel, new Vector3(20, 0, 0));
                            Part(PrimitiveType.Cube, new Vector3(-0.2f, 0.9f, -0.2f), new Vector3(0.04f, 0.04f, 0.3f), steel, new Vector3(-60, 0, 0));  // the knife at the back of the belt
                        }
                    }
                    else if (wpn != null && wpn.ranged)
                        Part(PrimitiveType.Cube, new Vector3(0.35f, 1.1f, 0.15f), new Vector3(0.04f, 1.1f, 0.06f), Steel(wpn, new Color32(0x6B, 0x4A, 0x32, 255)), new Vector3(0, 0, 8));
                    else if (wpn != null && d != null && d.shape == EnemyShape.Humanoid)
                        Part(PrimitiveType.Cube, new Vector3(0.38f, 0.95f, 0.25f), new Vector3(0.06f, 0.06f, Mathf.Clamp(wpn.range * 0.3f, 0.5f, 1.6f)), Steel(wpn, new Color32(0x8C, 0x8A, 0x82, 255)), new Vector3(30, 0, 0));
                    if (npc.CarriedShield is ItemDef sh && d != null && d.shape == EnemyShape.Humanoid)
                        Part(PrimitiveType.Cylinder, new Vector3(-0.42f, 1.0f, 0.18f), new Vector3(0.5f, 0.03f, 0.5f), sh.color, new Vector3(0, 0, 90));
                    break;
            }

            float plateY = plateHeight > 0f ? plateHeight : (d != null && d.UprightShape ? 2.2f : d != null && d.shape == EnemyShape.Warden ? 3.3f : 1.45f) * s;
            if (plate != null) { plate.transform.localPosition = new Vector3(0, plateY, 0); lastPos = transform.position; return; }
            var pg = new GameObject("Nameplate");
            pg.transform.SetParent(transform, false);
            pg.transform.localPosition = new Vector3(0, plateY, 0);
            plate = pg.AddComponent<TextMesh>();
            plate.anchor = TextAnchor.MiddleCenter;
            plate.alignment = TextAlignment.Center;
            plate.characterSize = 0.055f;
            plate.fontSize = 44;
            plate.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            pg.GetComponent<MeshRenderer>().sharedMaterial = plate.font.material;
            bool hostile = d == null || d.disposition == Disposition.Hostile || d.disposition == Disposition.Wary;
            plate.color = hostile ? DangerRed : FogWhite;
            lastPos = transform.position;
        }

        void Humanoid(Color c, Color dark, float hunch)
        {
            var torso = Part(PrimitiveType.Capsule, new Vector3(0, 1.05f, 0), new Vector3(0.55f, 0.55f, 0.4f), c, new Vector3(hunch, 0, 0));
            Part(PrimitiveType.Sphere, new Vector3(0, 1.62f - hunch * 0.004f, hunch * 0.008f), new Vector3(0.32f, 0.34f, 0.32f), Color.Lerp(c, FogWhite, 0.35f));
            Part(PrimitiveType.Cube, new Vector3(0.13f, 0.38f, 0), new Vector3(0.16f, 0.76f, 0.18f), dark);
            Part(PrimitiveType.Cube, new Vector3(-0.13f, 0.38f, 0), new Vector3(0.16f, 0.76f, 0.18f), dark);
            Part(PrimitiveType.Cube, new Vector3(0.36f, 1.05f, 0.05f), new Vector3(0.13f, 0.62f, 0.13f), c, new Vector3(hunch + 10, 0, 0));
            Part(PrimitiveType.Cube, new Vector3(-0.36f, 1.05f, 0.05f), new Vector3(0.13f, 0.62f, 0.13f), c, new Vector3(hunch + 10, 0, 0));
        }

        void Legs(float x, float h, float z, Color c)
        {
            foreach (float sx in new[] { -x, x })
                foreach (float sz in new[] { -z, z })
                    Part(PrimitiveType.Cube, new Vector3(sx, h / 2f, sz), new Vector3(0.12f, h, 0.12f), c);
        }

        private void LateUpdate()
        {
            if (npc == null || body == null) return;
            if ((npc.Form.Value ?? "") != builtForm || (npc.Carried.Value ?? "") != builtCarried) { Reshape(); farShown = true; nextFarCheck = 0f; }
            if (Far()) { lastPos = transform.position; return; }
            Vitals v = npc.Vitals;
            bool dead = v != null && v.Dead.Value;
            if (person != null) person.Sitting = v != null && v.Sitting.Value;
            if (suited) { Suited(dead); return; }
            float speed = (transform.position - lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.001f);
            lastPos = transform.position;
            if (anim != null) { Animate(dead, speed); return; }
            if (beast != null) { AnimateBeast(dead, speed); return; }
            if (!dead && speed > 0.3f) bob += Time.deltaTime * Mathf.Clamp(speed * 2.2f, 4f, 16f);
            float y = dead ? 0f : Mathf.Abs(Mathf.Sin(bob)) * 0.06f;
            body.localPosition = new Vector3(0, y, 0);
            Quaternion want = dead ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            body.localRotation = Quaternion.Slerp(body.localRotation, want, Time.deltaTime * 6f);

            if (flicker != null)
                foreach (Renderer r in flicker) r.enabled = Random.value > 0.06f;
            Plate(dead);
        }

        // Past DrawDistance (in the haze, a few pixels tall) the body is not drawn, skinned or animated:
        // a view down the valley used to skin 170 bodies out to 770 m. Checked a few times a second.
        const float DrawDistance = 300f;
        bool farShown = true;
        float nextFarCheck;

        bool Far()
        {
            if (Time.time >= nextFarCheck)
            {
                nextFarCheck = Time.time + 0.25f + Random.value * 0.1f;
                Camera cam = Camera.main;
                bool far = cam != null && (cam.transform.position - transform.position).sqrMagnitude > DrawDistance * DrawDistance;
                if (far == farShown)
                {
                    farShown = !far;
                    foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = far;
                    if (anim != null) anim.enabled = !far;
                    if (plate != null && far) plate.gameObject.SetActive(false);
                }
            }
            return !farShown;
        }

        void Plate(bool dead)
        {
            if (plate != null)
            {
                plate.gameObject.SetActive(!dead);
                PlayerCharacter me = PlayerCharacter.Local;
                Con con = me != null ? CombatRules.Consider(me.Level.Value, npc.Level.Value) : Con.White;
                bool targeted = me != null && Hud.TargetObject == npc.NetworkObject;
                plate.text = (targeted ? "> " : "") + npc.DisplayName + (targeted ? " <" : "") + $"\n<size=32>level {npc.Level.Value}</size>";
                plate.color = npc.Def != null && !NpcTalk.Talks(npc) && (npc.Def.disposition == Disposition.Hostile || npc.Def.disposition == Disposition.Wary)
                    ? Color.Lerp(DangerRed, CombatRules.ConColor(con), 0.25f) : FogWhite;
                Camera cam = Camera.main;
                if (cam != null) plate.transform.rotation = Quaternion.LookRotation(plate.transform.position - cam.transform.position);
            }
        }
        // ---- The dungeon: models, forms that change mid-fight, animation ----

        static readonly Color RobePurple = new Color32(0x3B, 0x22, 0x4A, 255);
        static readonly Color StoneGrey = new Color32(0x6E, 0x6B, 0x66, 255);
        static readonly Color MossGreen = new Color32(0x3F, 0x5A, 0x2E, 255);
        static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        static Material catEyes, shadeMat;

        static Material Emit(Color c, float k)
        {
            var m = WaterRoad.World.Look.Make(c, 0.4f, WaterRoad.World.Look.Kind.Architect);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * k);
            return m;
        }

        static Material EyeGlow() => RedGlow();   // the same ember red as the town's Reborn
        static Material CatEyes() => catEyes != null ? catEyes : (catEyes = Emit(new Color32(0xC8, 0xE0, 0x5A, 255), 1.6f));

        /// <summary>A pale see-through stuff for the shades (URP Lit, transparent).</summary>
        static Material ShadeMat()
        {
            if (shadeMat != null) return shadeMat;
            // Built by WorldBuilder.Dungeon so the transparent variant survives shader stripping.
            shadeMat = Resources.Load<Material>("Dungeon/Shade");
            if (shadeMat != null) return shadeMat;
            var m = WaterRoad.World.Look.Make(new Color(0.72f, 0.82f, 0.9f, 0.38f), 0.2f, WaterRoad.World.Look.Kind.Person);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.72f, 0.82f, 0.9f, 0.38f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.25f, 0.35f, 0.45f));
            return shadeMat = m;
        }

        /// <summary>The body changed (Ezra): throw the old one away and build the new one in place.</summary>
        void Reshape()
        {
            if (body != null) Destroy(body.gameObject);
            Make();
        }

        bool MakeForm(string form, Color c, Color dark)
        {
            body.localScale = Vector3.one;
            switch (form)
            {
                case "cat":
                {
                    Color fur = new Color32(0x5E, 0x5C, 0x58, 255), deep = new Color32(0x3A, 0x38, 0x36, 255);
                    Part(PrimitiveType.Capsule, new Vector3(0, 0.26f, 0), new Vector3(0.2f, 0.22f, 0.24f), fur, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.42f, 0.24f), new Vector3(0.18f, 0.16f, 0.17f), fur);
                    Part(PrimitiveType.Cube, new Vector3(0.055f, 0.52f, 0.24f), new Vector3(0.04f, 0.07f, 0.03f), deep, new Vector3(0, 0, -12));
                    Part(PrimitiveType.Cube, new Vector3(-0.055f, 0.52f, 0.24f), new Vector3(0.04f, 0.07f, 0.03f), deep, new Vector3(0, 0, 12));
                    Part(PrimitiveType.Sphere, new Vector3(0.04f, 0.44f, 0.32f), new Vector3(0.03f, 0.025f, 0.02f), Color.white, default, CatEyes());
                    Part(PrimitiveType.Sphere, new Vector3(-0.04f, 0.44f, 0.32f), new Vector3(0.03f, 0.025f, 0.02f), Color.white, default, CatEyes());
                    Part(PrimitiveType.Cube, new Vector3(0, 0.36f, -0.3f), new Vector3(0.035f, 0.035f, 0.32f), deep, new Vector3(-55, 0, 0));
                    foreach (float x in new[] { -0.06f, 0.06f })
                        foreach (float z in new[] { -0.12f, 0.13f })
                            Part(PrimitiveType.Cube, new Vector3(x, 0.08f, z), new Vector3(0.04f, 0.16f, 0.04f), deep);
                    plateHeight = 0.85f;
                    return true;
                }
                case "robe":
                    if (Suit("risen", RobePurple)) return true;
                    Robe(RobePurple);
                    plateHeight = 2.75f;
                    return true;
                case "golem":
                {
                    Part(PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(0.55f, 1.1f, 0.55f), StoneGrey);
                    Part(PrimitiveType.Cube, new Vector3(-0.35f, 1.0f, 0), new Vector3(0.5f, 1.1f, 0.55f), StoneGrey);
                    Part(PrimitiveType.Cube, new Vector3(0.35f, 1.0f, 0), new Vector3(0.5f, 1.1f, 0.55f), StoneGrey);
                    var chest = Part(PrimitiveType.Cube, new Vector3(0, 2.15f, 0.05f), new Vector3(1.7f, 1.25f, 1.05f), StoneGrey, new Vector3(6, 0, 2));
                    Part(PrimitiveType.Cube, new Vector3(0.2f, 2.65f, -0.2f), new Vector3(0.9f, 0.35f, 0.7f), MossGreen, new Vector3(0, 20, 4));
                    Part(PrimitiveType.Cube, new Vector3(0, 3.0f, 0.2f), new Vector3(0.62f, 0.5f, 0.55f), Color.Lerp(StoneGrey, Basalt, 0.3f));
                    Part(PrimitiveType.Cube, new Vector3(0.13f, 3.02f, 0.48f), new Vector3(0.14f, 0.05f, 0.02f), EyeRed, default, EyeGlow());
                    Part(PrimitiveType.Cube, new Vector3(-0.13f, 3.02f, 0.48f), new Vector3(0.14f, 0.05f, 0.02f), EyeRed, default, EyeGlow());
                    foreach (float x in new[] { -1.15f, 1.15f })
                    {
                        Part(PrimitiveType.Cube, new Vector3(x, 2.3f, 0.05f), new Vector3(0.6f, 0.7f, 0.6f), StoneGrey, new Vector3(0, 0, x * 8));
                        Part(PrimitiveType.Cube, new Vector3(x * 1.05f, 1.45f, 0.15f), new Vector3(0.5f, 1.0f, 0.5f), StoneGrey, new Vector3(-10, 0, 0));
                        Part(PrimitiveType.Cube, new Vector3(x * 1.08f, 0.75f, 0.3f), new Vector3(0.75f, 0.6f, 0.7f), Color.Lerp(StoneGrey, Basalt, 0.25f));
                        Part(PrimitiveType.Cube, new Vector3(x * 0.9f, 2.55f, -0.1f), new Vector3(0.4f, 0.15f, 0.35f), MossGreen);
                    }
                    Part(PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(1.3f, 0.5f, 0.8f), Color.Lerp(StoneGrey, Basalt, 0.2f));
                    plateHeight = 3.75f;
                    return true;
                }
                case "companion":
                {
                    // A player's companion (GameServer.Companions.cs): a person body like a player's, its look from
                    // its name, dressed in what it has picked up and put on (Carried: every worn item).
                    person = PersonBody.Attach(body, "companion:" + (npc.NameOverride.Value ?? ""), npc.DefId.Value == "companion_w" ? "f2320" : null);
                    if (person != null && !string.IsNullOrEmpty(npc.Carried.Value))
                    {
                        GameData gd = GameData.Get();
                        var worn = new ItemDef[HumanBodies.AppearanceSlots.Length];
                        foreach (string id in npc.Carried.Value.Split('|'))
                        {
                            ItemDef it = gd.Item(id);
                            int k = it != null ? System.Array.IndexOf(HumanBodies.AppearanceSlots, it.slot) : -1;
                            if (k >= 0) worn[k] = it;
                        }
                        person.Dress(person.Look, worn);
                    }
                    if (person == null) Humanoid(new Color32(0x6E, 0x8F, 0xA0, 255), new Color32(0x3A, 0x3A, 0x3A, 255), 0f);
                    plateHeight = 2.15f;
                    return true;
                }
                case "woman":
                {
                    // Someone small and ordinary, in grey, barefoot on the stone. A person body when the
                    // people models are here (the same rig as the players), else blocked out.
                    PersonBody pb = null;
                    for (int i = 0; i < 16 && pb == null; i++)
                        if ((PersonBody.Hash("ezra" + i) & 1) == 1) pb = PersonBody.Attach(body, "ezra" + i);
                    if (pb == null) Humanoid(new Color32(0x9A, 0x96, 0x8E, 255), new Color32(0x4A, 0x40, 0x3A, 255), 0f);
                    plateHeight = 2.15f;
                    return true;
                }
            }
            return false;
        }

        /// <summary>A hooded robe standing up with nobody in it: only the two eyes, low in the dark of the hood.</summary>
        void Robe(Color cloth)
        {
            Color deep = Color.Lerp(cloth, Basalt, 0.5f);
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.35f, 0), new Vector3(0.95f, 0.35f, 0.95f), deep);
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.95f, 0), new Vector3(0.78f, 0.3f, 0.78f), cloth);
            Part(PrimitiveType.Cylinder, new Vector3(0, 1.5f, 0), new Vector3(0.62f, 0.28f, 0.6f), cloth);
            Part(PrimitiveType.Capsule, new Vector3(0, 1.95f, 0), new Vector3(0.74f, 0.35f, 0.55f), deep);
            Part(PrimitiveType.Sphere, new Vector3(0, 2.28f, -0.02f), new Vector3(0.5f, 0.56f, 0.52f), cloth);
            Part(PrimitiveType.Sphere, new Vector3(0, 2.24f, 0.12f), new Vector3(0.36f, 0.42f, 0.34f), new Color(0.02f, 0.02f, 0.03f));
            var l = Part(PrimitiveType.Sphere, new Vector3(0.08f, 2.26f, 0.29f), new Vector3(0.07f, 0.035f, 0.02f), EyeRed, default, EyeGlow());
            var r = Part(PrimitiveType.Sphere, new Vector3(-0.08f, 2.26f, 0.29f), new Vector3(0.07f, 0.035f, 0.02f), EyeRed, default, EyeGlow());
            foreach (float x in new[] { -0.42f, 0.42f })
                Part(PrimitiveType.Cylinder, new Vector3(x, 1.55f, 0.12f), new Vector3(0.2f, 0.42f, 0.2f), cloth, new Vector3(-18, 0, x * 25));
            var light = new GameObject("Eyes").AddComponent<Light>();
            light.transform.SetParent(body, false);
            light.transform.localPosition = new Vector3(0, 2.26f, 0.5f);
            light.type = LightType.Point; light.range = 4f; light.intensity = 1.2f; light.color = EyeRed;
            flicker = new[] { l.GetComponent<Renderer>(), r.GetComponent<Renderer>() };
        }

        /// <summary>A model from Resources/Dungeon (a skeleton with its animations), or one of the
        /// blocked-out dungeon things ("shade", "rat", "reborn_robe").</summary>
        bool MakeModel(string model, Color c, Color dark)
        {
            if (model.StartsWith(RebornWear.Prefix)) return Suit(model.Substring(RebornWear.Prefix.Length), c);
            switch (model)
            {
                case "shade":
                {
                    Humanoid(c, dark, 8f);
                    var parts = new List<Renderer>();
                    foreach (Renderer r in body.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = ShadeMat(); parts.Add(r); }
                    flicker = parts.ToArray();
                    return true;
                }
                case "rat":
                    Part(PrimitiveType.Capsule, new Vector3(0, 0.2f, 0), new Vector3(0.22f, 0.25f, 0.22f), c, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.22f, 0.3f), new Vector3(0.16f, 0.14f, 0.2f), c);
                    Part(PrimitiveType.Sphere, new Vector3(0.05f, 0.27f, 0.38f), new Vector3(0.03f, 0.03f, 0.02f), EyeRed, default, EyeGlow());
                    Part(PrimitiveType.Sphere, new Vector3(-0.05f, 0.27f, 0.38f), new Vector3(0.03f, 0.03f, 0.02f), EyeRed, default, EyeGlow());
                    Part(PrimitiveType.Cube, new Vector3(0, 0.15f, -0.45f), new Vector3(0.03f, 0.03f, 0.45f), dark, new Vector3(-8, 0, 0));
                    Legs(0.08f, 0.12f, 0.12f, dark);
                    plateHeight = 0.8f * body.localScale.y;
                    return true;
                case "reborn_robe":
                    Robe(c);
                    plateHeight = 2.75f * body.localScale.y;
                    return true;
            }
            if (!models.TryGetValue(model, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>("Dungeon/" + model);
                models[model] = prefab;
            }
            if (prefab == null) return false;
            GameObject go = Instantiate(prefab, body, false);
            go.name = model;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (Collider col in go.GetComponentsInChildren<Collider>()) Destroy(col);
            // Only what this one carries stays in its hand (Bruce 12-14: rolled at spawn, and always dropped);
            // KayKit's stand-in axe and crossbow are nobody's.
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                string item = Npc.HeldItem(t.name);
                if (item != null && (npc == null || !npc.Carries(item))) t.gameObject.SetActive(false);
            }
            anim = go.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                foreach (AnimationState st in anim)
                {
                    string n = st.name;
                    // The CGTrader skeleton's clips (ArtImport.SkeletonClips) by name; KayKit's below.
                    switch (n)
                    {
                        case "idle": aIdle = st; continue;
                        case "walk": aWalk = st; continue;
                        case "run": aRun = st; continue;
                        case "attack_chop": aSwing = st; continue;
                        case "attack_swipe": aSwing2 = st; continue;
                        case "attack_overhead": aShoot = st; continue;
                        case "death": aDie = st; continue;
                        case "getup_back": aWake = st; continue;
                    }
                    if (n.EndsWith("Idle_Combat") || (aIdle == null && n.EndsWith("Idle"))) aIdle = st;
                    else if (n.EndsWith("Walking_D_Skeletons")) aWalk = st;
                    else if (n.EndsWith("Running_A")) aRun = st;
                    else if (n.EndsWith("1H_Melee_Attack_Chop") || n.EndsWith("2H_Melee_Attack_Chop")) aSwing = st;
                    else if (n.EndsWith("Ranged_Shoot") || n.EndsWith("Spellcast_Shoot")) aShoot = st;
                    else if (n.EndsWith("Death_C_Skeletons")) aDie = st;
                    else if (n.EndsWith("Skeletons_Awaken_Floor")) aWake = st;
                }
                foreach (AnimationState st in new[] { aIdle, aWalk, aRun })
                    if (st != null) st.wrapMode = WrapMode.Loop;
                foreach (AnimationState st in new[] { aSwing, aSwing2, aShoot, aWake })
                    if (st != null) { st.wrapMode = WrapMode.Once; st.layer = 1; }
                if (aDie != null) { aDie.wrapMode = WrapMode.ClampForever; aDie.layer = 2; }
                if (aShoot == null) aShoot = aSwing;
                // Just risen from the floor (the basement's waves): climb up first.
                if (aWake != null && npc.Form.Value == null && Time.timeSinceLevelLoad > 5f && npc.Def != null && npc.Def.risesFromFloor)
                {
                    anim.Play(aWake.name);
                    actUntil = Time.time + aWake.length;
                }
                else if (aIdle != null) anim.Play(aIdle.name);
            }
            plateHeight = 2.35f * body.localScale.y;
            return true;
        }

        void Animate(bool dead, float speed)
        {
            if (dead)
            {
                if (!wasDead && aDie != null) anim.CrossFade(aDie.name, 0.1f);
                wasDead = true;
                Plate(true);
                return;
            }
            if (wasDead) { wasDead = false; if (aDie != null) anim.Stop(aDie.name); }
            if (Time.time >= actUntil)
            {
                AnimationState loop = speed > 3.2f && aRun != null ? aRun : speed > 0.3f && aWalk != null ? aWalk : aIdle;
                if (loop != null && !anim.IsPlaying(loop.name)) anim.CrossFade(loop.name, 0.2f);
            }
            if (flicker != null)
                foreach (Renderer r in flicker) r.enabled = Random.value > 0.06f;
            Plate(false);
        }

        /// <summary>A swing or a shot from the server (every client): play it once over the walk.</summary>
        PersonBody person;   // a person body (a companion), which plays its own swing

        public void Act(string what)
        {
            if (suited)
            {
                bool casts = what == "shoot" && (npc.CarriedWeapon == null || !npc.CarriedWeapon.ranged);
                person.Act(casts ? "cast" : what == "shoot" ? "shoot" : npc.CarriedWeapon != null ? "swing" : "punch");
                if (zap != null) zap.Swung();
                return;
            }
            if (person != null) { person.Act(what == "shoot" ? "shoot" : "swing"); return; }
            if (ActBeast(what)) return;
            if (anim == null) return;
            AnimationState st = what == "shoot" ? aShoot : aSwing2 != null && Random.value < 0.4f ? aSwing2 : aSwing;
            if (st == null) return;
            anim.Stop(st.name);
            anim.CrossFade(st.name, 0.08f);
            actUntil = Time.time + st.length * 0.8f;
        }
    }
}
