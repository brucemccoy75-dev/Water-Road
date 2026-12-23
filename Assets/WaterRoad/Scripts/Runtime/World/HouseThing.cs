using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>Something in the house you can press E at: what happens is GameServer.House.cs, by its id.</summary>
    public sealed class HouseThing : MonoBehaviour, IInteractable
    {
        public string id;
        public string prompt = "Look";
        public float range = 3f;

        public string InteractId => "house:" + id;
        public string Prompt => "E  " + prompt;
        public Vector3 Position => transform.position;
        public float Range => range;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);
    }
}
