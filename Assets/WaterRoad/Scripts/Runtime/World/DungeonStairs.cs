using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// A stairway in or out of the Reborn dungeon (E): the hill door behind the town, the stairs
    /// between floors, the way back up from the basement. Scenery, the same on server and client;
    /// the server moves you to the marker named in <see cref="to"/>.
    /// </summary>
    public sealed class DungeonStairs : MonoBehaviour, IInteractable
    {
        public string id;
        public string to;            // WorldMarker id to arrive at
        public string prompt = "Go down the stairs";
        public float range = 4.5f;

        public string InteractId => "stairs:" + id;
        public string Prompt => "E  " + prompt;
        public Vector3 Position => transform.position;
        public float Range => range;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() => Interactables.Remove(this);
    }
}
