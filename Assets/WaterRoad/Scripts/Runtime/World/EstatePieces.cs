using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.World
{
    /// <summary>What this character has done on the estate (PlayerView.estate, from their flags).</summary>
    public static class EstateState
    {
        public const string Walk = "walk", Undertaker = "undertaker", Static = "static";
        public static bool Has(string what) => PlayerView.Current.estate != null && PlayerView.Current.estate.Contains(what);
    }

    /// <summary>One of the yew walk's two barred gates. Whoever has solved the maze can lift the bar from the yard's
    /// side, and from then on both stand open for that character only: the bar, the leaf and its collider go away on
    /// their own client (the server's copy stays, so nothing else walks through).</summary>
    public sealed class EstateGate : MonoBehaviour, IInteractable
    {
        public string id;          // "yard" (this side lifts) or "front"
        public Transform leaf;     // what sinks into the ground
        float down;

        public string InteractId => "estate:walk_" + id;
        public string Prompt => id == "yard" ? "E  Lift the bar" : "E  Try the gate";
        public Vector3 Position => transform.position;
        public float Range => 5f;
        public bool Available => !EstateState.Has(EstateState.Walk);

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless || leaf == null) return;
            float want = Available ? 0f : 1f;
            if (Mathf.Approximately(down, want)) return;
            // Already open when you come into the world: no show of it.
            Transform me = PlayerCharacter.Local != null ? PlayerCharacter.Local.transform : null;
            bool near = me != null && (me.position - transform.position).sqrMagnitude < 60f * 60f;
            down = near ? Mathf.MoveTowards(down, want, Time.deltaTime / 2.2f) : want;
            leaf.localPosition = Vector3.down * (down * 5.4f);
            foreach (Collider c in leaf.GetComponentsInChildren<Collider>(true)) c.enabled = down < 0.5f;
        }
    }

    /// <summary>The tombstone with the cyan static on it: the same slip that runs over the dead and the Reborn's iron,
    /// but here it never quite stops. Touching it is GameServer.Estate.cs.</summary>
    public sealed class StaticStone : MonoBehaviour, IInteractable
    {
        public string InteractId => "estate:static";
        public string Prompt => "E  Touch the stone";
        public Vector3 Position => transform.position;
        public float Range => 3f;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() { Interactables.Remove(this); holo?.Dispose(); holo = null; }

        HoloBody holo;
        float next, until, from, to;
        Light glow;

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless || HoloBody.Shader == null) { enabled = !NetworkBootstrap.IsHeadless; return; }
            Camera cam = Camera.main;
            bool near = cam != null && (cam.transform.position - transform.position).sqrMagnitude < 70f * 70f;
            if (glow == null)
            {
                glow = new GameObject("Static Glow").AddComponent<Light>();
                glow.transform.SetParent(transform, false);
                glow.transform.localPosition = new Vector3(0f, 0.9f, 0.9f);
                glow.type = LightType.Point; glow.color = new Color(0.37f, 0.95f, 1f); glow.range = 6f; glow.intensity = 0f; glow.shadows = LightShadows.None;
            }
            if (!near) { if (holo != null && holo.Swapped) holo.Restore(); glow.intensity = 0f; next = Time.time + 0.5f; return; }
            float floor = transform.position.y - 0.1f;
            if (Time.time > until && Time.time > next)
            {
                // A band of it, somewhere on the stone, for a blink; now and then the whole face.
                until = Time.time + Random.Range(0.08f, 0.45f);
                next = until + (Random.value < 0.35f ? Random.Range(0.05f, 0.2f) : Random.Range(0.5f, 2.4f));
                from = Random.value < 0.25f ? -0.1f : Random.Range(0f, 1.3f);
                to = from < 0f ? 3f : from + Random.Range(0.2f, 0.9f);
                holo ??= new HoloBody(transform);
                holo.Swap();
            }
            bool on = Time.time < until;
            if (holo != null)
            {
                if (on) holo.Set(floor, 100f, Mathf.Lerp(from, to, Mathf.PingPong(Time.time * 7f, 1f)), 0.6f);
                else if (holo.Swapped) holo.Restore();
            }
            glow.intensity = on ? 1.5f + Mathf.PingPong(Time.time * 19f, 1.2f) : Mathf.MoveTowards(glow.intensity, 0.35f, Time.deltaTime * 8f);
        }
    }

    /// <summary>The open grave's stone: your own name is already on it.</summary>
    public sealed class NamedStone : MonoBehaviour
    {
        public TextMesh text;
        string shown;

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            PlayerCharacter me = PlayerCharacter.Local;
            string name = me != null ? me.CharacterName.Value : null;
            if (text == null || string.IsNullOrEmpty(name) || name == shown) return;
            shown = name;
            text.text = name.ToUpperInvariant();
            text.characterSize = 0.05f * Mathf.Min(1f, 9f / name.Length);
        }
    }

    /// <summary>The glasshouse's purple flowers: every head turns to whoever is near, a little behind you.</summary>
    public sealed class WatchfulFlowers : MonoBehaviour
    {
        const float Notice = 14f;
        readonly List<Transform> flowers = new List<Transform>();
        readonly List<float> rest = new List<float>();

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            foreach (Transform t in transform) { flowers.Add(t); rest.Add(t.eulerAngles.y); }
        }

        private void Update()
        {
            PlayerCharacter me = PlayerCharacter.Local;
            if (me == null) return;
            Vector3 p = me.transform.position;
            if ((p - transform.position).sqrMagnitude > 45f * 45f) return;
            for (int i = 0; i < flowers.Count; i++)
            {
                Vector3 d = p - flowers[i].position;
                bool sees = d.x * d.x + d.z * d.z < Notice * Notice;
                float want = sees ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : rest[i];
                float speed = (sees ? 55f : 18f) * (0.7f + 0.6f * Mathf.Repeat(i * 0.618f, 1f));
                flowers[i].rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(flowers[i].eulerAngles.y, want, speed * Time.deltaTime), 0f);
            }
        }
    }

    /// <summary>
    /// The undertaker (Bruce 12-23): black robe, nothing to see under the hood, a scythe. A Talker like anyone; once
    /// he has answered you he walks off behind a tombstone, and there is nobody behind it. Each character meets him
    /// once: after that he is gone for them.
    /// </summary>
    public sealed class Undertaker : MonoBehaviour
    {
        public Vector3 leaveTo;          // behind the big stone
        public GameObject scythe;        // the model, a child of this object
        Talker talker;
        PersonBody body;
        Vector3 home;
        bool leaving, gone;

        private void Awake() { talker = GetComponent<Talker>(); home = transform.position; }

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            body = RebornWear.Make(transform, "death", new Color32(0x0C, 0x0B, 0x0E, 255), "undertaker");
            if (body != null) foreach (Transform c in transform) if (c.name == "Stand In") c.gameObject.SetActive(false);
        }

        private void Update()
        {
            bool done = EstateState.Has(EstateState.Undertaker);
            talker.gone = done;
            if (!done)
            {
                if (leaving || gone) { leaving = gone = false; transform.position = home; Show(true); }   // another character
                return;
            }
            if (gone) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (!leaving && (me == null || (me.transform.position - transform.position).sqrMagnitude > 25f * 25f)) { gone = true; Show(false); return; }
            leaving = true;
            Vector3 to = leaveTo - transform.position; to.y = 0f;
            if (to.magnitude < 0.15f) { gone = true; Show(false); return; }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 140f * Time.deltaTime);
            transform.position += to.normalized * Mathf.Min(to.magnitude, 1.15f * Time.deltaTime);
        }

        void Show(bool on)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }
    }
}
