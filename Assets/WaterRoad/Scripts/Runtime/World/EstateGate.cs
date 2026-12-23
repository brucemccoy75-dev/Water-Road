using UnityEngine;

namespace WaterRoad.World
{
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
}
