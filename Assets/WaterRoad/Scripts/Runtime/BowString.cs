using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// The string of a held bow (GearVisual.Bow): straight between the tips, or drawn back to the right fist with an
    /// arrow on it while that fist is behind the bow. Runs after PersonBody has posed the hands.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class BowString : MonoBehaviour
    {
        public PersonBody body;
        public Vector3 away;            // the way the arrow goes, in this holder's frame
        public float tip, back;         // the tips: this far along the grip, and this far back of it
        public Transform upper, lower, arrow;

        const float Thick = 0.006f;
        const float Longest = 0.75f;    // as far as it can be drawn

        void LateUpdate()
        {
            Vector3 a = Vector3.up * tip - away * back, b = Vector3.down * tip - away * back, mid = -away * back;
            Transform fist = body != null && body.Human != null ? body.Human.Bone("hand_r") : null;
            bool drawn = false;
            if (fist != null && body.InFight)
            {
                Vector3 p = transform.InverseTransformPoint(fist.position);
                float pulled = -Vector3.Dot(p, away);
                Vector3 off = p + away * pulled;
                drawn = pulled > back + 0.06f && pulled < Longest && off.magnitude < 0.3f;
                if (drawn) mid = p;
            }
            Line(upper, a, mid, Thick);
            Line(lower, b, mid, Thick);
            if (arrow.gameObject.activeSelf != drawn) arrow.gameObject.SetActive(drawn);
            if (drawn) Line(arrow, mid, mid + (-mid).normalized * 0.8f, 0.012f);
        }

        static void Line(Transform t, Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            t.localScale = new Vector3(thick, d.magnitude, thick);
        }
    }
}
