using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The undertaker (Bruce 12-23): black robe, nothing to see under the hood, a scythe. A Talker like anyone; once
    /// he has answered you he walks off behind a tombstone, and there is nobody behind it. Each character meets him
    /// once: after that he is gone for them.
    /// </summary>
    public sealed class Undertaker : MonoBehaviour
    {
        public Vector3 leaveTo;          // behind the big stone
        public GameObject scythe;        // the model, a child of this object
        Talker talker;
        PersonBody body;
        Vector3 home;
        bool leaving, gone;

        private void Awake() { talker = GetComponent<Talker>(); home = transform.position; }

        private void Start()
        {
            if (NetworkBootstrap.IsHeadless) { enabled = false; return; }
            body = RebornWear.Make(transform, "death", new Color32(0x0C, 0x0B, 0x0E, 255), "undertaker");
            if (body != null) foreach (Transform c in transform) if (c.name == "Stand In") c.gameObject.SetActive(false);
        }

        private void Update()
        {
            bool done = EstateState.Has(EstateState.Undertaker);
            talker.gone = done;
            if (!done)
            {
                if (leaving || gone) { leaving = gone = false; transform.position = home; Show(true); }   // another character
                return;
            }
            if (gone) return;
            PlayerCharacter me = PlayerCharacter.Local;
            if (!leaving && (me == null || (me.transform.position - transform.position).sqrMagnitude > 25f * 25f)) { gone = true; Show(false); return; }
            leaving = true;
            Vector3 to = leaveTo - transform.position; to.y = 0f;
            if (to.magnitude < 0.15f) { gone = true; Show(false); return; }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 140f * Time.deltaTime);
            transform.position += to.normalized * Mathf.Min(to.magnitude, 1.15f * Time.deltaTime);
        }

        void Show(bool on)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }
    }
}
