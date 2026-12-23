using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A person you can talk to (E): trainers, villagers. Scenery placed by the world builder, the
    /// same on server and client; what they say is decided on the server (GameServer dialogs).
    /// </summary>
    public sealed class Talker : MonoBehaviour, IInteractable
    {
        public string id;
        public string displayName;
        public string role;               // "Builder", "Tinkerer", "villager"
        public string trainsExpertise;    // building / electronics, or empty; several as "building,electronics:1" (":1" = up to rank 1 only)

        /// <summary>The crafts this person teaches.</summary>
        public System.Collections.Generic.IEnumerable<string> Trains()
        {
            if (string.IsNullOrEmpty(trainsExpertise)) yield break;
            foreach (string part in trainsExpertise.Split(',')) yield return part.Split(':')[0].Trim();
        }

        public bool Teaches(string expertise)
        {
            foreach (string e in Trains()) if (e == expertise) return true;
            return false;
        }

        /// <summary>The highest rank they can take you to in a craft (99 = all the way).</summary>
        public int TopRank(string expertise)
        {
            if (string.IsNullOrEmpty(trainsExpertise)) return 0;
            foreach (string part in trainsExpertise.Split(','))
            {
                string[] kv = part.Split(':');
                if (kv[0].Trim() == expertise) return kv.Length > 1 && int.TryParse(kv[1], out int n) ? n : 99;
            }
            return 0;
        }

        public const float TalkRange = 4f;

        public string InteractId => "talk:" + id;
        public string Prompt => $"E  Talk to {displayName}" + (string.IsNullOrEmpty(role) ? "" : $" ({role})");
        public Vector3 Position => transform.position;
        public float Range => TalkRange;
        /// <summary>The strangers waking on the bank (role "Waking") run about and can't be talked to: at
        /// the start, Ruth is the only one to talk to (Bruce 12-20).</summary>
        public bool Available => role != "Waking" && !gone;
        /// <summary>Client: this one has walked off for good, for this character (the undertaker).</summary>
        [System.NonSerialized] public bool gone;
        public bool IsWaker => role == "Waking";

        private void OnEnable() => Interactables.Add(this);

        private void Awake()
        {
            // A waker runs about on each client on its own: no collider to trip the player up where the
            // server (or another client) thinks they stand.
            if (!IsWaker) return;
            var cap = GetComponent<Collider>();
            if (cap != null) cap.enabled = false;
        }
        private void OnDisable() => Interactables.Remove(this);

        public static Talker Find(string id) => Interactables.Find("talk:" + id) as Talker;

        TextMesh plate;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) return;
            WearBody();
            if (IsWaker && GetComponent<WakerWander>() == null) gameObject.AddComponent<WakerWander>();
            var go = new GameObject("Nameplate");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 2.2f, 0);
            plate = go.AddComponent<TextMesh>();
            plate.anchor = TextAnchor.MiddleCenter;
            plate.alignment = TextAlignment.Center;
            plate.characterSize = 0.05f;
            plate.fontSize = 44;
            plate.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = plate.font.material;
            plate.color = new Color32(0xE2, 0xB6, 0x5A, 255);
            plate.text = displayName + (string.IsNullOrEmpty(role) ? "" : $"\n<size=32>{role}</size>");
        }

        // Women among the people the world builder places (the rest are men): by name, or by the words
        // the wakers are described with.
        static readonly string[] Women = { "Ruth", "Maud", "Sela", "Dana", "Ilse", "woman", "nurse" };

        /// <summary>Client: swap the blocked-out person (WorldBuilder.Person: a capsule shirt, cube trousers
        /// and arms, a sphere head) for a modular human in the same shirt and trouser colours, idling. A fixed
        /// look per person (from the id), so everyone sees the same face in the same place.</summary>
        void WearBody()
        {
            if (!HumanBodies.Available) return;
            Color? shirt = null, trousers = null;
            var parts = new System.Collections.Generic.List<GameObject>();
            foreach (Transform c in transform)
            {
                if (c.name != "Capsule" && c.name != "Cube" && c.name != "Sphere") continue;
                var r = c.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;
                Color col = r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : r.sharedMaterial.color;
                if (c.name == "Capsule" && shirt == null) shirt = col;
                if (c.name == "Cube" && trousers == null) trousers = col;
                parts.Add(c.gameObject);
            }
            if (shirt == null || trousers == null) return;   // not a blocked-out person
            HumanLook look = HumanLook.Default("talker:" + id);
            look.Female = false;
            foreach (string w in Women) if (displayName != null && displayName.Contains(w)) look.Female = true;
            if (look.Female) { look.Beard = false; if (look.Hair == 1) look.Hair = 4; }
            if (role == "Elder") look.HairColour = 5;
            PersonBody pb = PersonBody.Attach(transform, "talker:" + id, look.Encode());
            if (pb == null || pb.Human == null) { if (pb != null) Destroy(pb.gameObject); return; }
            var outfit = HumanBodies.OutfitFor(look, "talker:" + id, null);
            outfit[ModularHuman.Slot.Torso] = new HumanBodies.Piece { outfit = "Peasant", tex = 1 + (int)(PersonBody.Hash(id) % 3u), colour = shirt };
            outfit[ModularHuman.Slot.Legs] = new HumanBodies.Piece { outfit = "Peasant", tex = 1 + (int)(PersonBody.Hash(id) % 3u), colour = trousers };
            HumanBodies.Dress(pb.Human, look, outfit);
            foreach (GameObject g in parts) g.SetActive(false);
        }

        private void LateUpdate()
        {
            if (plate == null || Camera.main == null) return;
            if (gone && plate.gameObject.activeSelf) plate.gameObject.SetActive(false);
            else if (!gone && !plate.gameObject.activeSelf) plate.gameObject.SetActive(true);
            plate.transform.rotation = Quaternion.LookRotation(plate.transform.position - Camera.main.transform.position);
        }
    }
}
