using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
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
}
