using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The floating crown of a monolith: a slow bob and turn. Visual only, on every client.</summary>
    public sealed class MonolithCrown : MonoBehaviour
    {
        public float bob = 0.12f, bobSpeed = 0.7f, turnSpeed = 14f;
        Vector3 home;
        float phase;

        void Start()
        {
            home = transform.localPosition;
            phase = Mathf.Abs(transform.position.x * 0.37f) % 6.28f;   // monoliths out of step with each other
        }

        void Update()
        {
            transform.localPosition = home + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bob);
            transform.Rotate(0f, turnSpeed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
