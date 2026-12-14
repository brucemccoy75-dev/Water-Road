using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// TEST ONLY (ModularHumansTest scene): runs each character on the players' animator and, every few
    /// seconds, puts the next "armour" step on the first one (pieces swapped on the live skeleton), so the
    /// layering can be watched in play mode. Not used by the game.
    /// </summary>
    public sealed class ModularHumanDemo : MonoBehaviour
    {
        [System.Serializable]
        public class Piece
        {
            public ModularHuman.Slot slot;
            public Mesh mesh;
            public string[] bones;
            public Material material;
            public bool remove;
        }

        [System.Serializable]
        public class Step { public string label; public List<Piece> pieces = new List<Piece>(); }

        public ModularHuman target;
        public List<Step> steps = new List<Step>();
        public ModularHuman[] people;
        public float every = 3f;
        int at = -1;
        float next;

        void Start()
        {
            var ctrl = Resources.Load<RuntimeAnimatorController>("People/Person");
            if (ctrl != null)
                foreach (ModularHuman p in people)
                    if (p != null && p.Anim != null) p.Anim.runtimeAnimatorController = ctrl;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < people.Length; i++)
            {
                Animator a = people[i] != null ? people[i].Anim : null;
                if (a == null || a.runtimeAnimatorController == null) continue;
                // Idle, walk, run in turn, a swing now and then.
                float phase = Mathf.Repeat(t * 0.15f + i * 0.21f, 1f);
                a.SetFloat("Speed", phase < 0.4f ? 0f : phase < 0.7f ? 1.4f : 3.6f);
                if (Mathf.Repeat(t + i, 4f) < Time.deltaTime) { a.SetInteger("Variant", i % 3); a.SetTrigger("Swing"); }
            }
            if (target == null || steps.Count == 0 || t < next) return;
            next = t + every;
            at = (at + 1) % steps.Count;
            foreach (Piece p in steps[at].pieces)
                if (p.remove) target.Unequip(p.slot);
                else target.Equip(p.slot, p.mesh, p.bones, new[] { p.material });
        }
    }
}
