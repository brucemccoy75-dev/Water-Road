using UnityEngine;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>
    /// Blows given and taken by an NPC's body (12-24), called by Combat/Blows. A person body does its own
    /// (PersonBody.Fight.cs). The skeleton and the animals play their clips; what a pack has no clip for (an animal
    /// taking a blow, anything still blocked out) is a lunge or a recoil of the whole body, worked out here.
    /// </summary>
    public sealed partial class NpcVisual
    {
        // When the clips' blows arrive, seconds in (measured from the fastest moment of the hand or the jaw).
        const float ChopLands = 0.32f, SwipeLands = 0.2f, OverheadLands = 0.85f, BiteLands = 0.45f, LungeLands = 0.28f;

        float lungeAt = -9f, lungeLands, recoilAt = -9f, recoilSize, ownLands = -9f, thawAt = -1f;
        Vector3 recoilWay;

        void Still() { lungeAt = recoilAt = ownLands = -9f; thawAt = -1f; toppled = 0f; aHit = null; }

        /// <summary>Start a blow; returns the seconds until it lands, or until what it shoots leaves.</summary>
        public float Strike(BlowKind kind, BlowHand hand, Combatant at, out Missile missile)
        {
            missile = Missile.None;
            if (kind == BlowKind.Shot)
            {
                bool bow = npc.CarriedWeapon != null && npc.CarriedWeapon.ranged;
                missile = person != null && person.ThrowsIt ? Missile.Spear : bow ? Missile.Arrow : Missile.Ember;
            }
            float wait;
            if (person != null)
            {
                if (kind == BlowKind.Bare && person.Holding != PersonBody.Style.Fists) kind = BlowKind.Weapon;   // (Bare only means it never parries)
                wait = missile == Missile.Ember ? person.Cast() : person.Strike(kind, hand, at != null ? at.transform : null);
                if (zap != null) zap.Swung();
            }
            else if (beast != null)
            {
                ActBeast("attack");
                wait = BiteLands;
                Lunge(wait);
            }
            else if (anim != null) wait = StrikeBones(kind);
            else { wait = LungeLands; if (kind != BlowKind.Shot) Lunge(wait); }
            ownLands = Time.time + wait;
            return wait;
        }

        /// <summary>The skeleton: a chop or a swipe, and the overhead for what it shoots, begun part-way up.</summary>
        float StrikeBones(BlowKind kind)
        {
            bool shoot = kind == BlowKind.Shot, swipe = !shoot && aSwing2 != null && Random.value < 0.4f;
            AnimationState st = shoot ? aShoot : swipe ? aSwing2 : aSwing;
            if (st == null) return 0f;
            bool overhead = shoot && aShoot != aSwing;
            float into = overhead ? OverheadLands - 0.45f : 0f;
            anim.Stop(st.name);
            st.time = into;
            anim.CrossFade(st.name, 0.08f);
            actUntil = Time.time + (st.length - into) * 0.8f;
            return overhead ? 0.45f : swipe ? SwipeLands : ChopLands;
        }

        void Lunge(float lands) { lungeAt = Time.time; lungeLands = lands; }

        /// <summary>It gets out of the way, or takes the blow on what it holds.</summary>
        public void Defend(BlowOutcome outcome, Vector3 from)
        {
            if (Time.time < ownLands) return;
            Vector3 side = Vector3.Cross(Vector3.up, Way(from));
            Recoil(outcome == BlowOutcome.Dodge ? side * (Random.value < 0.5f ? 1f : -1f) : Way(from), outcome == BlowOutcome.Dodge ? 1.6f : 0.5f);
        }

        /// <summary>A blow landed.</summary>
        public void Struck(float share, bool crit, Vector3 from, bool killed)
        {
            if (killed) return;   // it falls (LateUpdate)
            if (anim != null && aHit != null && Time.time > ownLands + 0.1f && Time.time > actUntil - 0.3f)
            {
                anim.Stop(aHit.name);
                anim.CrossFade(aHit.name, 0.06f);
                actUntil = Time.time + aHit.length * 0.5f;
            }
            Recoil(Way(from), crit || share > 0.2f ? 1.7f : 1f);
        }

        Vector3 Way(Vector3 from)
        {
            Vector3 d = transform.position - from; d.y = 0f;
            return d.sqrMagnitude > 0.01f ? d.normalized : -transform.forward;
        }

        void Recoil(Vector3 way, float size) { recoilAt = Time.time; recoilWay = way; recoilSize = size; }

        /// <summary>The lunge and the recoil on top of where the body stands.</summary>
        void Lean(bool dead, Vector3 at, Quaternion turn)
        {
            float s = body.localScale.y, big = Mathf.Clamp(Tall, 0.35f, 1.4f);
            Vector3 move = Vector3.zero;
            Quaternion tip = Quaternion.identity;
            if (!dead)
            {
                float l = (Time.time - lungeAt) / Mathf.Max(0.05f, lungeLands);
                if (l < 2.6f)
                {
                    // Back a little, forward through the blow, and home.
                    float k = l < 0.5f ? -0.35f * Mathf.Sin(l * Mathf.PI) : l < 1f ? Mathf.Lerp(-0.35f, 1f, Mathf.SmoothStep(0f, 1f, (l - 0.5f) * 2f)) : 1f - Mathf.SmoothStep(0f, 1f, (l - 1f) / 1.6f);
                    bool clip = beast != null;
                    move += transform.forward * (k * big * (clip ? 0.14f : 0.3f));
                    if (!clip) tip = Quaternion.AngleAxis(k * 14f, transform.right);
                }
                float r = (Time.time - recoilAt) / 0.38f;
                if (r < 1f)
                {
                    float k = Mathf.Sin(Mathf.Pow(r, 0.45f) * Mathf.PI) * recoilSize;
                    move += recoilWay * (k * 0.1f * big);
                    tip = Quaternion.AngleAxis(k * (anim != null ? 3f : 7f), Vector3.Cross(Vector3.up, recoilWay)) * tip;
                }
            }
            body.localPosition = at + transform.InverseTransformVector(move);
            body.localRotation = Quaternion.Inverse(transform.rotation) * tip * transform.rotation * turn;
        }

        /// <summary>Where a blow lands on it: chest high for its size.</summary>
        public Vector3 Chest => person != null ? person.Chest : transform.position + Vector3.up * ((plateHeight > 0f ? plateHeight : 1.8f) * 0.55f);

        float Tall => plateHeight > 0f ? plateHeight / 1.8f : 1f;

        /// <summary>Hold still for a moment: the weight of a blow.</summary>
        public void Freeze(float seconds)
        {
            if (person != null) { person.Freeze(seconds); return; }
            if (beast == null && anim == null) return;
            thawAt = Mathf.Max(thawAt, Time.time + seconds);
            if (beast != null) beast.speed = 0f;
            else foreach (AnimationState st in anim) st.speed = 0f;
        }

        void Thaw()
        {
            if (thawAt < 0f || Time.time < thawAt) return;
            thawAt = -1f;
            if (beast != null) beast.speed = 1f;
            else if (anim != null) foreach (AnimationState st in anim) st.speed = 1f;
        }
    }
}
