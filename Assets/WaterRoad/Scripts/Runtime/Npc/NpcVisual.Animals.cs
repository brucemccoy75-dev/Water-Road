using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// Animal bodies: the pack's wolf, boar, bear, deer and rabbit from Resources/Animals (built by
    /// Water Road > Build Animals under the gitignored ThirdParty folder), animated by state name.
    /// Without them, boars and wolves keep their old blocks and the newcomers get blocked-out ones.
    /// </summary>
    public sealed partial class NpcVisual
    {
        static readonly Dictionary<string, GameObject> beasts = new Dictionary<string, GameObject>();
        Animator beast;
        string beastLoop;
        float beastWalk = 2f, beastRun = 5f;

        /// <summary>The def size each body was built for (its natural length); bigger defs scale up.</summary>
        static float BuiltSize(EnemyShape s) => s switch
        {
            EnemyShape.Wolf => 0.95f,
            EnemyShape.Bear => 1.6f,
            EnemyShape.Deer => 1.15f,
            EnemyShape.Rabbit => 0.4f,
            _ => 1f,
        };

        /// <summary>Nameplate height over the ground (m) for a body at its built size.</summary>
        static float BeastPlate(EnemyShape s) => s switch
        {
            EnemyShape.Wolf => 1.35f,
            EnemyShape.Bear => 2.0f,
            EnemyShape.Deer => 2.15f,
            EnemyShape.Rabbit => 0.65f,
            _ => 1.25f,
        };

        static GameObject Beast(string name)
        {
            if (!beasts.TryGetValue(name, out GameObject p))
            {
                p = Resources.Load<GameObject>("Animals/" + name);
                beasts[name] = p;
            }
            return p;
        }

        /// <summary>An animal's body. False for a boar or wolf without the built models (they keep their blocks).</summary>
        bool MakeAnimal(EnemyDef d, Color c, Color dark)
        {
            beast = null;
            beastLoop = null;
            string name = d.shape switch
            {
                EnemyShape.Wolf => "Wolf",
                EnemyShape.Boar => "Boar",
                EnemyShape.Bear => "Bear",
                // About one deer in three is a stag, the same one for everybody.
                EnemyShape.Deer => npc.NetworkObject != null && npc.NetworkObject.ObjectId % 3 == 0 ? "DeerStag" : "Deer",
                EnemyShape.Rabbit => "Rabbit",
                _ => null,
            };
            if (name == null) return false;
            GameObject prefab = Beast(name);
            if (prefab == null && name == "DeerStag") prefab = Beast("Deer");
            float k = d.size / BuiltSize(d.shape);
            if (d.shape == EnemyShape.Rabbit) k *= 1.4f;   // Bruce 12-14: rabbits were too small to see
            if (prefab == null)
            {
                if (d.shape == EnemyShape.Boar || d.shape == EnemyShape.Wolf) return false;
                BlockedBeast(d.shape, c, dark);
                plateHeight = BeastPlate(d.shape) * k;
                return true;
            }
            body.localScale = Vector3.one * k;
            GameObject go = Instantiate(prefab, body, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            beast = go.GetComponentInChildren<Animator>();
            beastWalk = d.walkSpeed;
            beastRun = d.runSpeed;
            plateHeight = BeastPlate(d.shape) * k;
            return true;
        }

        /// <summary>Stand-ins until the pack is imported: a bear, a deer, a rabbit out of blocks.</summary>
        void BlockedBeast(EnemyShape s, Color c, Color dark)
        {
            switch (s)
            {
                case EnemyShape.Bear:
                    body.localScale = Vector3.one;
                    Part(PrimitiveType.Capsule, new Vector3(0, 0.95f, 0), new Vector3(1.0f, 0.95f, 1.05f), c, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Sphere, new Vector3(0, 1.2f, -0.1f), new Vector3(0.95f, 0.75f, 0.9f), c);                 // the hump
                    Part(PrimitiveType.Sphere, new Vector3(0, 1.05f, 0.95f), new Vector3(0.55f, 0.5f, 0.55f), c);
                    Part(PrimitiveType.Cube, new Vector3(0, 0.95f, 1.22f), new Vector3(0.26f, 0.22f, 0.3f), dark);
                    Part(PrimitiveType.Sphere, new Vector3(0.2f, 1.32f, 0.9f), new Vector3(0.14f, 0.14f, 0.08f), dark);
                    Part(PrimitiveType.Sphere, new Vector3(-0.2f, 1.32f, 0.9f), new Vector3(0.14f, 0.14f, 0.08f), dark);
                    foreach (float sx in new[] { -0.32f, 0.32f })
                        foreach (float sz in new[] { -0.5f, 0.55f })
                            Part(PrimitiveType.Cube, new Vector3(sx, 0.32f, sz), new Vector3(0.26f, 0.64f, 0.28f), dark);
                    break;
                case EnemyShape.Deer:
                    body.localScale = Vector3.one;
                    Part(PrimitiveType.Capsule, new Vector3(0, 1.0f, 0), new Vector3(0.42f, 0.55f, 0.45f), c, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cube, new Vector3(0, 1.35f, 0.55f), new Vector3(0.16f, 0.6f, 0.18f), c, new Vector3(25, 0, 0));   // neck
                    Part(PrimitiveType.Cube, new Vector3(0, 1.62f, 0.75f), new Vector3(0.18f, 0.18f, 0.34f), c);
                    Part(PrimitiveType.Cube, new Vector3(0, 1.0f, -0.55f), new Vector3(0.1f, 0.12f, 0.1f), FogWhite);
                    foreach (float sx in new[] { -0.12f, 0.12f })
                    {
                        Part(PrimitiveType.Cube, new Vector3(sx, 1.78f, 0.66f), new Vector3(0.05f, 0.14f, 0.04f), dark, new Vector3(0, 0, sx * 120f));
                        foreach (float sz in new[] { -0.38f, 0.4f })
                            Part(PrimitiveType.Cube, new Vector3(sx, 0.4f, sz), new Vector3(0.07f, 0.8f, 0.07f), dark);
                    }
                    break;
                case EnemyShape.Rabbit:
                    body.localScale = Vector3.one;
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.17f, -0.03f), new Vector3(0.26f, 0.26f, 0.36f), c);
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.27f, 0.16f), new Vector3(0.16f, 0.15f, 0.17f), c);
                    Part(PrimitiveType.Cube, new Vector3(0.04f, 0.41f, 0.13f), new Vector3(0.04f, 0.16f, 0.025f), c, new Vector3(-12, 0, -8));
                    Part(PrimitiveType.Cube, new Vector3(-0.04f, 0.41f, 0.13f), new Vector3(0.04f, 0.16f, 0.025f), c, new Vector3(-12, 0, 8));
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.19f, -0.22f), new Vector3(0.09f, 0.09f, 0.09f), FogWhite);
                    break;
            }
        }

        void AnimateBeast(bool dead, float speed)
        {
            if (dead)
            {
                if (!wasDead) { Cross("Die", 0.1f); beastLoop = null; }
                wasDead = true;
                Plate(true);
                return;
            }
            if (wasDead) { wasDead = false; beastLoop = null; }
            if (thawAt < 0f && Time.time >= actUntil)
            {
                string loop = speed > (beastWalk + beastRun) * 0.5f ? "Run" : speed > 0.3f ? "Walk" : "Idle";
                if (loop != beastLoop) { Cross(loop, 0.2f); beastLoop = loop; }
                // Feet keep pace with the ground: the walk and run play faster or slower with the real speed.
                beast.speed = loop == "Walk" ? Mathf.Clamp(speed / Mathf.Max(0.5f, beastWalk), 0.6f, 1.8f)
                    : loop == "Run" ? Mathf.Clamp(speed / Mathf.Max(1f, beastRun), 0.6f, 1.6f) : 1f;
            }
            Plate(false);
        }

        void Cross(string state, float fade)
        {
            int hash = Animator.StringToHash(state);
            if (!beast.HasState(0, hash)) return;
            beast.speed = 1f;
            beast.CrossFadeInFixedTime(hash, fade, 0);
        }

        /// <summary>A bite, a swipe or a howl: once, then back to walking.</summary>
        bool ActBeast(string what)
        {
            if (beast == null) return false;
            string state = what == "howl" ? "Howl" : "Attack";
            if (!beast.HasState(0, Animator.StringToHash(state))) return true;
            Cross(state, 0.08f);
            beastLoop = null;
            actUntil = Time.time + (state == "Howl" ? 2.2f : 1.1f);
            return true;
        }
    }
}
