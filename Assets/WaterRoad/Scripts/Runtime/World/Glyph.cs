using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad.World
{
    /// <summary>
    /// Architect markings: invisible until you look with Sight of the Makers or stand in the light of
    /// a Lamp of Clarity. The renderers under this object fade in and out on the client.
    /// </summary>
    public sealed class Glyph : MonoBehaviour
    {
        public string description = "a spiral cut in light";
        Renderer[] renderers;
        float shown;

        private void Start()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            if (NetworkBootstrap.IsHeadless) { foreach (var r in renderers) r.enabled = false; enabled = false; return; }
            Apply(0f);
        }

        private void Update()
        {
            var me = PlayerCharacter.Local;
            bool see = false;
            if (me != null && (me.transform.position - transform.position).sqrMagnitude < 60f * 60f)
            {
                var fx = me.GetComponent<StatusEffects>();
                see = (fx != null && fx.Has(EffectIds.Sight)) || Placed.InLampLight(transform.position);
            }
            float target = see ? 1f : 0f;
            if (target == 0f && shown == 0f) return;
            Apply(Mathf.MoveTowards(shown, target, Time.deltaTime * 1.5f));
        }

        void Apply(float v)
        {
            shown = v;
            foreach (var r in renderers) r.enabled = v > 0.01f;
            float pulse = v * (0.8f + 0.2f * Mathf.Sin(Time.time * 3f));
            foreach (var r in renderers)
                if (r.enabled && r.material.HasProperty("_EmissionColor"))
                    r.material.SetColor("_EmissionColor", new Color(0.37f, 0.89f, 0.88f) * 0.9f * pulse);
        }
    }
}
