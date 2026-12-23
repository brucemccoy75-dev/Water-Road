using UnityEngine;

namespace WaterRoad.Cutscenes
{
    /// <summary>
    /// A Reborn for a cutscene: the game's robed shape (NpcVisual) built so that it can kneel, lean, turn its hood
    /// and use its hands, with the storyboard's proportions (previs.py robed). Set the fields, then call Hold.
    /// Hands are (to its left, forward, up) in metres in its own space.
    /// </summary>
    public sealed class RobedActor
    {
        public readonly Transform Root;
        public readonly float Size;
        public float kneel, lean, turnHood, nodHood;
        public Vector3 handL = RestL, handR = RestR;
        public static readonly Vector3 RestL = new Vector3(.37f, .14f, .82f), RestR = new Vector3(-.37f, .14f, .82f);

        readonly Transform hem, lap, belt, torso, shoulders, hood, sleeveL, sleeveR, cuffL, cuffR, palmL, palmR;

        public RobedActor(Transform parent, string name, Color cloth, float size)
        {
            Size = size;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Root.localScale = Vector3.one * size;
            Color shade = Color.Lerp(cloth, new Color32(0x2B, 0x2D, 0x33, 255), 0.6f), dark = new Color32(0x0B, 0x0A, 0x0E, 255), skin = new Color32(0xB0, 0x90, 0x78, 255);
            hem = Tube(Root, .44f, .29f, cloth);
            lap = Tube(Root, .46f, .30f, cloth);
            belt = Tube(Root, .30f, .30f, shade);
            torso = Tube(Root, .29f, .22f, cloth);
            shoulders = Shape(Root, PrimitiveType.Sphere, Vector3.zero, new Vector3(.56f, .30f, .42f), cloth);
            hood = new GameObject("Hood").transform;
            hood.SetParent(Root, false);
            Shape(hood, PrimitiveType.Sphere, new Vector3(0, .02f, -.035f), new Vector3(.40f, .46f, .42f), cloth);
            Set(Tube(hood, .15f, .015f, cloth), new Vector3(0, .12f, -.12f), new Vector3(0, .22f, -.30f));
            Shape(hood, PrimitiveType.Sphere, new Vector3(0, -.005f, .075f), new Vector3(.30f, .35f, .30f), dark);
            foreach (float x in new[] { -.06f, .06f })
                Shape(hood, PrimitiveType.Cube, new Vector3(x, .012f, .222f), new Vector3(.05f, .022f, .02f), dark).GetComponent<Renderer>().sharedMaterial = NpcVisual.RedGlow();
            sleeveL = Tube(Root, .09f, .135f, cloth); sleeveR = Tube(Root, .09f, .135f, cloth);
            cuffL = Tube(Root, .12f, .12f, dark); cuffR = Tube(Root, .12f, .12f, dark);
            palmL = Shape(Root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .1f, skin);
            palmR = Shape(Root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .1f, skin);
            Hold();
        }

        static Transform Tube(Transform parent, float r0, float r1, Color c)
        {
            var go = new GameObject("Tube", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = NpcVisual.Frustum(r0, r1);
            go.GetComponent<MeshRenderer>().sharedMaterial = NpcVisual.Mat(c);
            return go.transform;
        }

        static Transform Shape(Transform parent, PrimitiveType t, Vector3 at, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(t);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = NpcVisual.Mat(c);
            return go.transform;
        }

        static void Set(Transform tube, Vector3 a, Vector3 b)
        {
            tube.localPosition = a;
            tube.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            tube.localScale = new Vector3(1f, (b - a).magnitude, 1f);
        }

        public void Show(bool on) { if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on); }

        public void Place(Vector3 feet, Vector3 facing)
        {
            facing.y = 0f;
            Root.SetPositionAndRotation(feet, Quaternion.LookRotation(facing.sqrMagnitude > 1e-5f ? facing : Vector3.forward));
        }

        /// <summary>A point on the leaning upper body: (left, forward, up) as if it stood straight.</summary>
        Vector3 Top(float l, float f, float h)
        {
            float a = lean * Mathf.Deg2Rad;
            return new Vector3(-l, h * Mathf.Cos(a) - .5f * kneel, f + Mathf.Sin(a) * h);
        }

        /// <summary>Shape the robe to the fields.</summary>
        public void Hold()
        {
            Vector3 waist = Top(0, 0, .98f);
            Set(hem, new Vector3(0, .02f - .16f, .1f * kneel), waist);   // the hem well into the ground, for slopes (it hung clear of the bank against open sky)
            lap.gameObject.SetActive(kneel > 0.3f);
            Set(lap, new Vector3(0, .02f, .28f * kneel), new Vector3(0, .42f, .05f));
            Set(belt, Top(0, 0, .94f), Top(0, 0, 1.02f));
            Set(torso, waist, Top(0, 0, 1.44f));
            Quaternion tilt = Quaternion.Euler(lean, 0, 0);
            shoulders.localPosition = Top(0, 0, 1.4f);
            shoulders.localRotation = tilt;
            hood.localPosition = Top(0, .03f, 1.66f);
            hood.localRotation = tilt * Quaternion.Euler(0, -turnHood, 0) * Quaternion.Euler(nodHood, 0, 0);
            Arm(sleeveL, cuffL, palmL, .24f, handL);
            Arm(sleeveR, cuffR, palmR, -.24f, handR);
        }

        void Arm(Transform sleeve, Transform cuff, Transform palm, float side, Vector3 hand)
        {
            Vector3 s = Top(side, .02f, 1.4f), h = Top(hand.x, hand.y, hand.z);
            Set(sleeve, s, Vector3.Lerp(s, h, .93f));
            Set(cuff, Vector3.Lerp(s, h, .925f), Vector3.Lerp(s, h, .94f));
            palm.localPosition = h;
        }

        /// <summary>Where a hand is in the world.</summary>
        public Vector3 Hand(bool left) => (left ? palmL : palmR).position;
        public Vector3 Eyes => hood.TransformPoint(new Vector3(0, .012f, .24f));

        /// <summary>The hand position (left, forward, up) that puts a hand at this point in the world.</summary>
        public Vector3 HandAt(Vector3 world)
        {
            Vector3 p = Root.InverseTransformPoint(world);
            float a = lean * Mathf.Deg2Rad, h = (p.y + .5f * kneel) / Mathf.Cos(a);
            return new Vector3(-p.x, p.z - Mathf.Sin(a) * h, h);
        }
    }
}
