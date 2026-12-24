using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// How a person fights (12-24): the stance and swings of what is in their hands, guards, flinches, falls, stuns and
    /// the blade's trail. The clips are states of Person.controller (Editor/PeopleBuilder.cs, Actions), held twice: on
    /// "Actions", from the waist up, and on "FullBody", which comes in as the feet stop, so a standing swing has the
    /// hips and legs in it and a running one does not trip them. Blows (Combat/Blows.cs) says when.
    /// </summary>
    public sealed partial class PersonBody
    {
        /// <summary>What is in the hands: picks the stance (Person.controller's Stance), the swings and the parry.</summary>
        public enum Style { Fists, One, Dual, Two, Pole, Bow }

        /// <summary>One way to strike: its state, when the blow lands in the clip (seconds, measured from the fastest
        /// moment of the weapon's end), and how far ahead of the feet it lands then (metres; the clips lunge).</summary>
        readonly struct Move
        {
            public readonly string state;
            public readonly float lands, reach;
            public Move(string state, float lands, float reach = 1.95f) { this.state = state; this.lands = lands; this.reach = reach; }
        }

        static readonly Move[]
            OneHand = { new Move("Swing0", 0.36f), new Move("Swing1", 0.42f, 1.45f), new Move("Swing2", 0.31f), new Move("Swing3", 0.40f), new Move("Swing4", 0.28f) },
            OffHand = { new Move("Off0", 0.34f), new Move("Off1", 0.24f) },
            BothHands = { new Move("Dual0", 0.30f), new Move("Dual1", 0.28f) },
            TwoHands = { new Move("Two0", 0.57f), new Move("Two1", 0.73f), new Move("Two2", 0.48f) },
            Polearm = { new Move("Pole0", 0.50f, 2.4f), new Move("Pole1", 0.52f, 2.4f) },
            Punches = { new Move("Punch0", 0.27f, 1.6f), new Move("Punch1", 0.11f, 1.6f), new Move("Punch2", 0.24f, 1.6f) },
            Kicks = { new Move("Kick", 0.34f, 1.7f) },
            Shots = { new Move("Shoot", 0.04f) },
            Throws = { new Move("Throw", 1.0f) },
            Casts = { new Move("Cast", 0.35f), new Move("Cast1", 0.75f) };

        /// <summary>No blow waits longer than this for its weapon: a clip with a longer wind-up starts part-way in.</summary>
        const float LongestWait = 0.5f;
        const float DrawBow = 0.35f;
        /// <summary>A spell leaves the hand as the server lets it go, so the hands are nearly there already.</summary>
        const float CastWait = 0.12f;

        public Style Holding { get; private set; }
        /// <summary>It throws what it holds (Greg's skirmishers), rather than drawing a bow.</summary>
        public bool ThrowsIt;
        /// <summary>Degrees the back is bent (husks).</summary>
        public float Hunch;

        bool shielded;
        float fight, still = 1f;             // 0..1: in the stance; the feet are planted
        float ownLands = -9f, lastKnock = -99f, frozenUntil = -1f, lastCast = -9f;
        string looping;
        Move lastMove;
        BladeTrail trailR, trailL;
        (float low, float tip) bladeR, bladeL;
        static readonly int EmptyHash = Animator.StringToHash("Empty");
        static bool warned;

        /// <summary>GearVisual: what the hands hold now.</summary>
        public void Armed(ItemDef main, ItemDef off)
        {
            bool blade = off != null && off.IsWeapon;
            shielded = off != null && !blade;
            Holding = main == null ? blade ? Style.One : Style.Fists
                : main.ranged ? Style.Bow
                : WeaponModels.IsLong(WeaponModels.KindOf(main)) ? Style.Two
                : main.range > 3f ? Style.Pole
                : blade ? Style.Dual : Style.One;
            bladeR = Blade(handR, "Gear Main");
            bladeL = blade ? Blade(OffWeaponHand, "Gear Off Weapon") : default;
        }

        /// <summary>The stretch of a held weapon that cuts the air, along the holder's +Y from the grip.</summary>
        static (float, float) Blade(Transform hand, string holder)
        {
            // Old gear is only destroyed at the end of the frame: the newest holder is the last.
            Transform h = null;
            foreach (Transform t in hand) if (t.name == holder) h = t;
            if (h == null) return default;
            float tip = 0f;
            foreach (MeshFilter f in h.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    tip = Mathf.Max(tip, h.InverseTransformPoint(f.transform.TransformPoint(c)).y);
                }
            }
            return tip < 0.2f ? default : (tip > 1.1f ? tip - 0.45f : tip * 0.4f, tip);
        }

        // ------------------------------------------------------------------ playing

        /// <summary>Play an action on both layers, `into` seconds along. held: it loops until Release.</summary>
        bool Play(string state, float fade = 0.08f, float into = 0f, bool held = false)
        {
            if (Anim == null || !Anim.isActiveAndEnabled) return false;
            int hash = Animator.StringToHash(state);
            if (Anim.layerCount < 3 || !Anim.HasState(1, hash))
            {
                if (!warned) Debug.LogWarning($"[WaterRoad] the people's animator has no {state}: run Water Road > Build People");
                warned = true;
                return false;
            }
            Anim.CrossFadeInFixedTime(hash, fade, 1, into);
            Anim.CrossFadeInFixedTime(hash, fade, 2, into);
            looping = held ? state : null;
            return true;
        }

        void Release(float fade = 0.25f)
        {
            looping = null;
            if (Anim == null || Anim.layerCount < 3) return;
            Anim.CrossFadeInFixedTime(EmptyHash, fade, 1);
            Anim.CrossFadeInFixedTime(EmptyHash, fade, 2);
        }

        bool Playing(string state) => Anim.layerCount > 2 && (Anim.GetCurrentAnimatorStateInfo(2).IsName(state) || Anim.IsInTransition(2) && Anim.GetNextAnimatorStateInfo(2).IsName(state));

        Move Pick(Move[] from)
        {
            Move m = from[Random.Range(0, from.Length)];
            if (from.Length > 1 && m.state == lastMove.state) m = from[(System.Array.IndexOf(from, m) + 1) % from.Length];
            return lastMove = m;
        }

        // ------------------------------------------------------------------ giving

        /// <summary>Start a blow; returns the seconds until it lands (or, for a shot, leaves the hand). at: who it is for.</summary>
        public float Strike(BlowKind kind, BlowHand hand, Transform at = null)
        {
            if (Anim == null || vitals != null && vitals.ShownDead) return 0f;
            Fought(true);
            bool left = hand == BlowHand.Off, both = hand == BlowHand.Both || Holding == Style.Dual && combatant != null && !combatant.IsPlayer;
            Move[] moves =
                kind == BlowKind.Kick ? Kicks :
                kind == BlowKind.Shot ? ThrowsIt ? Throws : Shots :
                kind == BlowKind.Bare || Holding == Style.Fists || Holding == Style.Bow ? Punches :
                left ? OffHand :
                Holding == Style.Two ? TwoHands :
                Holding == Style.Pole ? Polearm :
                both ? BothHands : OneHand;
            Move m = Pick(moves);
            float wait = Mathf.Min(m.lands, LongestWait), fade = 0.08f;
            if (moves == Shots) { wait = DrawBow; fade = DrawBow * 0.8f; }   // (the clip starts at full draw: the arm takes this long to get there, and holds)
            if (!Play(m.state, fade, m.lands - wait)) return 0f;
            ownLands = Time.time + wait;
            if (moves == Shots) loosed = ownLands;
            if (kind != BlowKind.Shot && at != null) StepIn(at, m.reach, wait);
            if (moves == Throws) { goneFrom = ownLands; goneUntil = ownLands + 0.9f; }
            if (kind == BlowKind.Weapon)
            {
                if (!left && bladeR.tip > 0f) (trailR ??= new BladeTrail()).Swing(ownLands - 0.16f, ownLands + 0.1f);
                if ((left || both) && bladeL.tip > 0f) (trailL ??= new BladeTrail()).Swing(ownLands - 0.16f, ownLands + 0.1f);
            }
            return wait;
        }

        float goneFrom = -9f, goneUntil = -9f;   // what it threw is out of its hand, until it takes the next from its bundle
        bool gone;
        Vector3 handRScale;
        float loosed = -9f;
        /// <summary>The right hand has the bow's string.</summary>
        public bool Drawing => Time.time < loosed;
        Vector3 step;
        float stepFrom = -9f, stepLands;

        /// <summary>The rules let a blow reach further than an arm does: the body goes the last of the way with it, and back.</summary>
        void StepIn(Transform at, float reach, float wait)
        {
            Vector3 to = at.position - owner.position; to.y = 0f;
            PersonBody other = at.GetComponentInChildren<PersonBody>();
            if (other != null && Time.time < other.stepFrom + other.stepLands + 0.55f) to += other.step;   // it is coming the other way
            float far = to.magnitude, s = Mathf.Max(0.5f, transform.lossyScale.y);
            float gap = Mathf.Clamp(far - reach * s, -0.6f, 1.1f);   // (too close: it gives ground, and the lunge fills it)
            step = far > 0.1f ? to / far * gap : Vector3.zero;
            stepFrom = Time.time;
            stepLands = Mathf.Max(0.1f, wait);
        }

        Transform[] lows;

        /// <summary>How far the pose holds the lowest part of the body off the ground. Some clips leap (a knockdown, a
        /// flying punch, an overhead slam): on a body that stays where it is, that reads as floating.</summary>
        float Air()
        {
            if (Human == null) return 0f;
            lows ??= new[] { Human.Bone("foot_l"), Human.Bone("foot_r"), Human.Bone("calf_l"), Human.Bone("calf_r"), Human.Bone("pelvis"), Human.Bone("Head"), Human.Bone("hand_l"), Human.Bone("hand_r") };
            float low = float.MaxValue;
            foreach (Transform t in lows) if (t != null) low = Mathf.Min(low, t.position.y);
            if (low == float.MaxValue) return 0f;
            float size = transform.lossyScale.y, given = transform.parent != null ? transform.parent.TransformVector(offset).y : offset.y;
            return Mathf.Clamp(low - given - owner.position.y - 0.16f * size, 0f, 1.5f * size);
        }

        /// <summary>Where the body stands off its owner this frame, in the world: the step into a blow, the lift of a swimming stroke, and down out of most of a clip's leap.</summary>
        Vector3 Offset()
        {
            Vector3 o = Vector3.up * swimLift + StepNow;
            if (still > 0f && Anim.layerCount > 2 && !Anim.GetBool("Swimming")) o += Vector3.down * (0.8f * still * Air());
            return o;
        }

        /// <summary>The step into a blow, as far as it has got.</summary>
        Vector3 StepNow
        {
            get
            {
                float t = Time.time - stepFrom;
                if (t >= stepLands + 0.55f) return Vector3.zero;
                return step * (still * (t < stepLands ? Mathf.SmoothStep(0f, 1f, t / stepLands) : 1f - Mathf.SmoothStep(0f, 1f, (t - stepLands - 0.12f) / 0.43f)));
            }
        }

        /// <summary>The middle of the chest, where a blow lands.</summary>
        public Vector3 Chest => chestBone != null ? chestBone.position : transform.position + Vector3.up * 1.25f;

        /// <summary>The way an arrow leaves the left fist, in the frame of what that fist holds (across its grip).</summary>
        public Vector3 BowAway()
        {
            Transform fist = Human != null ? Human.Bone("hand_l") : null, elbow = Human != null ? Human.Bone("lowerarm_l") : null;
            if (fist == null || elbow == null || handOffHome == null) return Vector3.right;
            Vector3 v = Quaternion.Inverse(handOffHome.rotation * handOffRot) * (fist.position - elbow.position);
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.right;
        }

        float gripped;

        /// <summary>A staff or a spear lies along both fists: turned in the right one to pass through the left, whenever the pose has the left hand near it.</summary>
        void Grip(float dt, bool dead)
        {
            if (Holding != Style.Two && Holding != Style.Pole || handOffHome == null || handRHome == null) return;
            if (sheathed || handR.parent != handRHome) { gripped = 0f; return; }
            handR.localRotation = handRRot;
            Vector3 to = handOffHome.TransformPoint(handOffPos) - handR.position, along = handR.up;
            float far = to.magnitude;
            if (Vector3.Dot(to, along) < 0f) to = -to;
            float want = dead || far < 0.12f || far > 1.1f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (Vector3.Angle(to, along) - 35f) / 25f);
            gripped = Mathf.MoveTowards(gripped, want, dt * 8f);
            if (gripped > 0f) handR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(along, to), gripped) * handR.rotation;
        }

        /// <summary>Someone who fights from a distance with nothing in hand: an adept's coal. Returns when it leaves.</summary>
        public float Cast()
        {
            if (Anim == null || vitals != null && vitals.ShownDead) return 0f;
            Fought(false);
            const float wait = 0.3f;
            return Play("Cast", 0.1f, Casts[0].lands - wait) ? wait : 0f;
        }

        // ------------------------------------------------------------------ taking

        /// <summary>A guard goes up, a moment before the blow arrives.</summary>
        public void Defend(BlowOutcome outcome)
        {
            Fought(true);
            if (Busy) return;
            if (outcome == BlowOutcome.Dodge) Play("Dodge", 0.08f);
            else if (outcome == BlowOutcome.Block && shielded) Play("Block", 0.1f);
            else Play(Holding switch { Style.Dual => "Parry2", Style.Two => "Parry3", Style.Pole => "Parry4", _ => "Parry1" }, 0.1f);
        }

        /// <summary>Its own blow has not landed yet, or it is on the ground: nothing small may interrupt that.</summary>
        bool Busy => vitals != null && vitals.ShownDead || Time.time < ownLands + 0.12f || looping == "Stun" || Down;

        bool Down => Playing("KnockFall") || Playing("KnockGround") || Playing("KnockUp");

        /// <summary>A blow landed: share of its full health, from where.</summary>
        public void Struck(float share, bool crit, Vector3 from, bool killed)
        {
            lastHit = Time.time;
            lastHealth = vitals != null ? vitals.ShownHealth : -1;
            if (killed) { Fall(from); return; }
            // The biggest take the feet away, if they were standing still. Only for the look: they still act and are hit as before.
            if (crit && share > 0.3f && !CombatRules.IsBehind(from, owner) && still > 0.9f && Time.time - lastKnock > 12f && looping != "Stun" && !Anim.GetBool("Swimming") && Playing(0, "Move"))
            {
                lastKnock = Time.time;
                Fought(true);
                Play("KnockFall", 0.06f);
                return;
            }
            Flinch(crit || share > 0.2f);
        }

        void Flinch(bool big)
        {
            Fought(false);
            if (Busy || !big && Time.time - lastFlinch < 0.9f) return;
            lastFlinch = Time.time;
            Play(big ? "HitBig" : Random.value < 0.5f ? "Hit1" : "Hit2", 0.06f);
        }

        float lastFlinch = -9f;

        bool Playing(int layer, string state) => Anim.GetCurrentAnimatorStateInfo(layer).IsName(state);

        /// <summary>Go down away from the blow: backwards from the front, forwards from behind, now and then to a side.</summary>
        void Fall(Vector3? from)
        {
            int kind;
            if (from.HasValue && CombatRules.IsBehind(from.Value, owner)) kind = new[] { 0, 4, 5 }[Random.Range(0, 3)];
            else kind = from.HasValue ? new[] { 1, 2, 3, 6, 7 }[Random.Range(0, 5)] : 0;
            Anim.SetInteger("DeathKind", kind);
            fell = true;
            Release(0.12f);
        }

        bool fell;

        /// <summary>Hold everything still for a moment (a blow with weight behind it).</summary>
        public void Freeze(float seconds)
        {
            if (Anim == null) return;
            frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
            Anim.speed = 0f;
        }

        // ------------------------------------------------------------------ every frame

        void Fighting(float dt, bool dead, bool swimming)
        {
            if (frozenUntil > 0f && Time.time >= frozenUntil) { frozenUntil = -1f; Anim.speed = 1f; }
            if (Anim.layerCount < 3) return;

            if (dead) { if (!fell) Fall(null); }
            else fell = false;

            // Feet planted: the whole body acts. Moving: from the waist up.
            bool walking = speed > 0.5f && !Glides || swimming || airTime > 0.18f || Anim.GetBool("Sit");
            still = Mathf.MoveTowards(still, walking || dead ? 0f : 1f, dt * 7f);
            Anim.SetLayerWeight(2, still);
            if (walking && Down) Release(0.2f);
            // A husk doesn't spring up: it unfolds.
            else if (Hunch > 0f && !Anim.IsInTransition(2) && Playing(2, "KnockGround") && Anim.GetCurrentAnimatorStateInfo(2).normalizedTime > 0.15f) Release(0.9f);

            // The stance: in once the weapon is out, off again as it goes away. Another weapon: down and up again.
            bool ready = InFight && !dead && (!sheathed || Holding == Style.Fists) && !Anim.GetBool("Sit") && !Anim.GetBool("Gathering");
            int stance = (int)Holding;
            bool changing = Mathf.RoundToInt(Anim.GetFloat("Stance")) != stance;
            fight = Mathf.MoveTowards(fight, ready && !changing ? 1f : 0f, dt * (changing ? 8f : 4f));
            if (changing && fight <= 0.01f) Anim.SetFloat("Stance", stance);
            Anim.SetFloat("Fight", Mathf.SmoothStep(0f, 1f, fight));

            StatusEffects fx = combatant != null ? combatant.Fx : null;
            if (fx != null && !dead)
            {
                if (fx.Stunned) { if (looping != "Stun") Play("Stun", 0.15f, 0f, true); }
                else if (looping == "Stun") Release();
                else if (fx.Has(EffectIds.Readying)) { if (looping != "CastLoop" && Time.time - lastCast > 0.4f && Time.time > ownLands + 0.3f) Play("CastLoop", 0.2f, 0f, true); }
                else if (looping == "CastLoop") Release();
            }
        }

        /// <summary>After the Animator has posed the body: a bent back, and the trails of its blades.</summary>
        void Finish()
        {
            if (Hunch > 0f && spineBone != null && !fell)
            {
                Vector3 right = chestBone != null ? Vector3.Cross(Vector3.up, chestBone.TransformDirection(fwdInChest)) : transform.right;
                Turn(spineBone, right.normalized, Hunch * 0.5f);
                if (chestBone != null) Turn(chestBone, right.normalized, Hunch * 0.5f);
                if (head != null) Turn(head, right.normalized, -Hunch * 0.6f);
            }
            Grip(Time.deltaTime, fell);
            bool threw = Time.time >= goneFrom && Time.time < goneUntil;
            if (threw != gone)
            {
                gone = threw;
                if (gone) handRScale = handR.localScale;
                handR.localScale = gone ? Vector3.zero : handRScale;
            }
            trailR?.Tick(handR.TransformPoint(0f, bladeR.low, 0f), handR.TransformPoint(0f, bladeR.tip, 0f));
            Transform l = OffWeaponHand;
            trailL?.Tick(l.TransformPoint(0f, bladeL.low, 0f), l.TransformPoint(0f, bladeL.tip, 0f));
        }

        private void OnDestroy()
        {
            trailR?.Destroy();
            trailL?.Destroy();
        }
    }
}
