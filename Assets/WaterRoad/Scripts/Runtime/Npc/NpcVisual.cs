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
    public sealed class NpcVisual : MonoBehaviour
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

        public static void Build(Npc npc)
        {
            var v = npc.gameObject.AddComponent<NpcVisual>();
            v.npc = npc;
            v.Make();
        }

        static Material Mat(Color c)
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
        static Material RedGlow()
        {
            if (redGlow != null) return redGlow;
            redGlow = WaterRoad.World.Look.Make(EyeRed, 0.4f, WaterRoad.World.Look.Kind.Architect);
            redGlow.EnableKeyword("_EMISSION");
            redGlow.SetColor("_EmissionColor", EyeRed * 6f);
            return redGlow;
        }

        /// <summary>A tapered tube (r0 at the bottom, r1 at the top, 1 m tall): robes and hoods. Cached by shape.</summary>
        static Mesh Frustum(float r0, float r1)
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
            EnemyDef d = npc.Def;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            float s = d != null ? d.size : 1f;
            body.localScale = Vector3.one * s;
            Color c = d != null ? d.color : Color.gray;
            Color dark = Color.Lerp(c, Basalt, 0.45f);
            switch (d != null ? d.shape : EnemyShape.Humanoid)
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
                    else
                        Part(PrimitiveType.Cube, new Vector3(0.4f, 0.85f, 0.38f), new Vector3(0.09f, 0.12f, 0.62f), new Color32(0x3E, 0x3B, 0x40, 255), new Vector3(25, 0, 0));   // iron cleaver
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
                    if (d != null && d.behaviour == Tactic.Ranged)
                        Part(PrimitiveType.Cube, new Vector3(0.35f, 1.1f, 0.15f), new Vector3(0.04f, 1.1f, 0.06f), new Color32(0x6B, 0x4A, 0x32, 255), new Vector3(0, 0, 8));
                    else if (d != null && d.shape == EnemyShape.Humanoid)
                        Part(PrimitiveType.Cube, new Vector3(0.38f, 0.95f, 0.25f), new Vector3(0.06f, 0.06f, 0.75f), new Color32(0x8C, 0x8A, 0x82, 255), new Vector3(30, 0, 0));
                    break;
            }

            var pg = new GameObject("Nameplate");
            pg.transform.SetParent(transform, false);
            pg.transform.localPosition = new Vector3(0, (d != null && d.UprightShape ? 2.2f : d != null && d.shape == EnemyShape.Warden ? 3.3f : 1.45f) * s, 0);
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
            Vitals v = npc.Vitals;
            bool dead = v != null && v.Dead.Value;
            float speed = (transform.position - lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.001f);
            lastPos = transform.position;
            if (!dead && speed > 0.3f) bob += Time.deltaTime * Mathf.Clamp(speed * 2.2f, 4f, 16f);
            float y = dead ? 0f : Mathf.Abs(Mathf.Sin(bob)) * 0.06f;
            body.localPosition = new Vector3(0, y, 0);
            Quaternion want = dead ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            body.localRotation = Quaternion.Slerp(body.localRotation, want, Time.deltaTime * 6f);

            if (flicker != null)
                foreach (Renderer r in flicker) r.enabled = Random.value > 0.06f;

            if (plate != null)
            {
                plate.gameObject.SetActive(!dead);
                PlayerCharacter me = PlayerCharacter.Local;
                Con con = me != null ? CombatRules.Consider(me.Level.Value, npc.Level.Value) : Con.White;
                bool targeted = me != null && Hud.TargetObject == npc.NetworkObject;
                plate.text = (targeted ? "> " : "") + npc.DisplayName + (targeted ? " <" : "") + $"\n<size=32>level {npc.Level.Value}</size>";
                plate.color = npc.Def != null && (npc.Def.disposition == Disposition.Hostile || npc.Def.disposition == Disposition.Wary)
                    ? Color.Lerp(DangerRed, CombatRules.ConColor(con), 0.25f) : FogWhite;
                Camera cam = Camera.main;
                if (cam != null) plate.transform.rotation = Quaternion.LookRotation(plate.transform.position - cam.transform.position);
            }
        }
    }
}
