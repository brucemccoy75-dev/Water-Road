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
        public string trainsExpertise;    // building / electronics, or empty

        public const float TalkRange = 4f;

        public string InteractId => "talk:" + id;
        public string Prompt => $"E  Talk to {displayName}" + (string.IsNullOrEmpty(role) ? "" : $" ({role})");
        public Vector3 Position => transform.position;
        public float Range => TalkRange;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);

        public static Talker Find(string id) => Interactables.Find("talk:" + id) as Talker;

        TextMesh plate;

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) return;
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

        private void LateUpdate()
        {
            if (plate == null || Camera.main == null) return;
            plate.transform.rotation = Quaternion.LookRotation(plate.transform.position - Camera.main.transform.position);
        }
    }
}
