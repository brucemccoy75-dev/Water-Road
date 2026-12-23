using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>The tombstone with the cyan static on it: the same slip that runs over the dead and the Reborn's iron,
    /// but here it never quite stops. Touching it is GameServer.Estate.cs.</summary>
    public sealed class StaticStone : MonoBehaviour, IInteractable
    {
        public string InteractId => "estate:static";
        public string Prompt => "E  Touch the stone";
        public Vector3 Position => transform.position;
        public float Range => 3f;
        public bool Available => true;

        private void OnEnable() => Interactables.Add(this);
        private void OnDisable() { Interactables.Remove(this); holo?.Dispose(); holo = null; }

        HoloBody holo;
        float next, until, from, to;
        Light glow;

        private void Update()
        {
            // Stays enabled on the server: OnDisable takes it out of Interactables, and then nobody could touch it.
            if (NetworkBootstrap.IsHeadless || HoloBody.Shader == null) return;
            Camera cam = Camera.main;
            bool near = cam != null && (cam.transform.position - transform.position).sqrMagnitude < 70f * 70f;
            if (glow == null)
            {
                glow = new GameObject("Static Glow").AddComponent<Light>();
                glow.transform.SetParent(transform, false);
                glow.transform.localPosition = new Vector3(0f, 0.9f, 0.9f);
                glow.type = LightType.Point; glow.color = new Color(0.37f, 0.95f, 1f); glow.range = 6f; glow.intensity = 0f; glow.shadows = LightShadows.None;
            }
            if (!near) { if (holo != null && holo.Swapped) holo.Restore(); glow.intensity = 0f; next = Time.time + 0.5f; return; }
            float floor = transform.position.y - 0.1f;
            if (Time.time > until && Time.time > next)
            {
                // A band of it, somewhere on the stone, for a blink; now and then the whole face.
                until = Time.time + Random.Range(0.08f, 0.45f);
                next = until + (Random.value < 0.35f ? Random.Range(0.05f, 0.2f) : Random.Range(0.5f, 2.4f));
                from = Random.value < 0.25f ? -0.1f : Random.Range(0f, 1.3f);
                to = from < 0f ? 3f : from + Random.Range(0.2f, 0.9f);
                holo ??= new HoloBody(transform);
                holo.Swap();
            }
            bool on = Time.time < until;
            if (holo != null)
            {
                if (on) holo.Set(floor, 100f, Mathf.Lerp(from, to, Mathf.PingPong(Time.time * 7f, 1f)), 0.6f);
                else if (holo.Swapped) holo.Restore();
            }
            glow.intensity = on ? 1.5f + Mathf.PingPong(Time.time * 19f, 1.2f) : Mathf.MoveTowards(glow.intensity, 0.35f, Time.deltaTime * 8f);
        }
    }
}
