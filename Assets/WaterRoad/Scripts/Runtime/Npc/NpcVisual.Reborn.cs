using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;

namespace WaterRoad
{
    /// <summary>
    /// The Reborn on the people's bodies (Bruce 12-23): the suit their rank wears (RebornWear), the weapon and
    /// shield they really carry, the heat an adept keeps by its hand, and the rare cyan slip in their gear
    /// (World.GearZapFx). Without the body parts NpcVisual blocks them out as it did before.
    /// </summary>
    public sealed partial class NpcVisual
    {
        bool suited, floats;
        Transform ember;
        World.GearZapFx zap;

        /// <summary>The cyan slip in what this one holds, or null when it is not one of the Reborn or holds nothing.</summary>
        public World.GearZapFx Zap => zap;

        bool Suit(string suit, Color cloth)
        {
            Vitals v = npc.Vitals;
            person = RebornWear.Make(body, suit, cloth, npc.DefId.Value == "librarian" ? "the Librarian" : "reborn:" + npc.ObjectId);
            if (person == null) return false;
            Live();
            floats = suit == "risen";
            person.Glides = floats;
            GearVisual.Arm(person, npc.CarriedWeapon, npc.CarriedShield);
            zap = World.GearZapFx.Watch(person, () => v != null && v.Dead.Value);
            float s = body.localScale.y;
            if (npc.Def != null && npc.Def.behaviour == Tactic.Ranged && !floats)
            {
                ember = Part(PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.075f, EyeRed, default, RebornWear.Eye()).transform;
                flicker = new[] { ember.GetComponent<Renderer>() };
            }
            if (floats)
            {
                var light = new GameObject("Eyes").AddComponent<Light>();
                light.transform.SetParent(body, false);
                light.transform.localPosition = new Vector3(0, 1.35f, 0.9f);
                light.type = LightType.Point; light.range = 4f; light.intensity = 0.5f; light.color = EyeRed;
            }
            plateHeight = (floats ? 2.75f : 2.2f) * s;
            return true;
        }

        /// <summary>This one's person body lives, fights and falls by its own numbers (PersonBody does the rest).</summary>
        void Live()
        {
            suited = true;
            floats = false;
            person.LiveAs(npc.Vitals, npc.GetComponent<Combatant>());
        }

        void Suited(bool dead)
        {
            // PersonBody walks, fights and falls by itself; only the hovering is ours.
            float up = floats && !dead ? 0.2f + Mathf.Sin(Time.time * 1.1f) * 0.05f : 0f;
            body.localPosition = new Vector3(0, Mathf.MoveTowards(body.localPosition.y, up, Time.deltaTime * 0.8f), 0);
            if (ember != null)
            {
                Transform hand = person != null && person.Human != null ? person.Human.Bone("middle_01_l") : null;
                bool on = !dead && hand != null;
                if (ember.gameObject.activeSelf != on) ember.gameObject.SetActive(on);
                if (on) ember.position = hand.position + transform.forward * (0.11f * body.localScale.x) + Vector3.up * 0.02f;
            }
            if (flicker != null) foreach (Renderer r in flicker) if (r != null) r.enabled = Random.value > 0.04f;
            Plate(dead);
        }
    }
}
