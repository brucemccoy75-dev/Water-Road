using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The back of the drawing room's fireplace: iron, until this character has the clock warden's key. Then it
    /// stands swung in on the stair behind it.</summary>
    public sealed class HouseHearth : MonoBehaviour
    {
        public Transform leaf;
        public float swing = 78f;
        float open = -1f;
        Quaternion shut;

        private void Update()
        {
            if (NetworkBootstrap.IsHeadless || leaf == null) { enabled = false; return; }
            float want = EstateState.Has(EstateState.Hearth) ? 1f : 0f;
            if (open < 0f) { shut = leaf.localRotation; open = want; }
            else if (Mathf.Approximately(open, want)) return;
            else open = Mathf.MoveTowards(open, want, Time.deltaTime / 1.8f);
            leaf.localRotation = shut * Quaternion.Euler(0f, swing * Mathf.SmoothStep(0f, 1f, open), 0f);
        }
    }
}
