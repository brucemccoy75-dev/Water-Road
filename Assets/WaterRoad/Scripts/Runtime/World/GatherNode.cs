using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.World
{
    /// <summary>
    /// A gather spot: driftwood, flint, reeds, copper, salvage. Each player can take from it once
    /// every 5 minutes, so nobody fights over nodes. Scenery; the server decides what you get.
    /// </summary>
    public sealed class GatherNode : MonoBehaviour, IInteractable
    {
        public string id;
        public string item;
        public string verb = "Gather";
        public int min = 1, max = 2;

        public const float RespawnSeconds = 300f;

        public string InteractId => "node:" + id;
        public string Prompt
        {
            get
            {
                ItemDef d = GameData.Get().Item(item);
                return $"E  {verb} {(d != null ? d.displayName.ToLower() : item)}";
            }
        }
        public Vector3 Position => transform.position;
        public float Range => 3.5f;
        public bool Available => !PlayerView.Current.Depleted(id);

        Renderer[] renderers;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless) return;
            renderers ??= GetComponentsInChildren<Renderer>();
            bool on = Available;
            foreach (Renderer r in renderers) if (r.enabled != on) r.enabled = on;
        }
    }
}
