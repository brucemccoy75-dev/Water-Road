using UnityEngine;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// Stamina and swimming (Bruce 12-14).
    ///
    /// Stamina: one pool for anything that takes breath (running and swimming now, climbing later).
    /// Size and refill come from STR and DEX (Rules.MaxStamina, Rules.StaminaRegen). Running with
    /// Shift drains it; walking or standing refills it after a short pause. Run it dry and you are
    /// winded: no running until it is back to 30%.
    ///
    /// Swimming: past waist deep (Water.SwimDepth) you swim instead of walk, head and shoulders out.
    /// Space rises, Ctrl dives. Treading water, swimming and diving all cost stamina (Shift swims
    /// harder and costs more). With none left you go at half speed and drown: the server takes about
    /// a tenth of your health a second (dead in ~10 s) until you reach shallow water. In the river's
    /// channel the current carries you east and back to your own bank (Water.Current): it cannot be
    /// swum across, only crossed by a bridge.
    ///
    /// Movement is owner-side (like the rest of PlayerMotor); drowning is reported to the server,
    /// which checks you really are in deep water before it hurts you.
    /// </summary>
    public sealed partial class PlayerMotor
    {
        public const float SwimSpeedBase = 2.4f, SwimSpeedFast = 3.4f;
        // Stamina a second.
        public const float SprintCost = 10f, TreadCost = 1.5f, SwimCost = 3.5f, FastSwimCost = 8f, DiveCost = 2f;
        const float RegenDelay = 0.8f, WindedUntil = 0.3f;

        /// <summary>The local player's stamina (the HUD bar reads these).</summary>
        public static float Stamina { get; private set; } = 100f;
        public static float MaxStamina { get; private set; } = 100f;
        /// <summary>Running or swimming right now (the bar shows).</summary>
        public static bool StaminaInUse { get; private set; }
        /// <summary>Ran dry: no running until it is back to 30%.</summary>
        public static bool Winded { get; private set; }
        public static bool Swimming { get; private set; }
        public static bool Drowning { get; private set; }

        /// <summary>Scripted bots run tirelessly on land (so walk timings in old tests hold) unless a
        /// script turns this on; in the water they tire like anyone.</summary>
        public static bool BotTires;
        /// <summary>Scripted bots: hold dive.</summary>
        public static bool BotDive;

        bool swimming, staminaReady, drowningSent;
        float lastDrain, swimSince;
        /// <summary>Hysteresis at the river's edge (12-14): you start swimming past 1.1 m but only stop
        /// below 0.75 m, and a change holds at least this long, so the current pushing you back to the
        /// shallows doesn't flip you in and out every half second.</summary>
        const float SwimExitDepth = 0.75f, SwimHold = 0.8f;

        /// <summary>Owner: in or out of deep water this frame?</summary>
        bool SwimCheck()
        {
            Vector3 p = transform.position;
            float depth = Water.Depth(p);
            float surface = WorldLayout.WaterLevel;
            bool held = Time.time - swimSince < SwimHold;
            if (!swimming)
            {
                // Feet sank past waist deep (walked in, jumped off a bridge, fell in).
                if (depth > Water.SwimDepth && p.y < surface - Water.SwimDepth + 0.05f && !held)
                {
                    swimming = true; swimSince = Time.time;
                    fallSpeed = 0f; verticalVelocity = 0f;
                }
            }
            else if (p.y > surface - 0.2f || (depth < SwimExitDepth && !held))   // found your feet (or climbed out)
            {
                swimming = false; swimSince = Time.time;
            }
            Swimming = swimming;
            return swimming;
        }

        /// <summary>Owner: spend or refill stamina for this frame; returns whether you may run.</summary>
        bool Breathe(bool run, bool moving, bool swim, bool diving)
        {
            int str = 10, dex = 10;
            if (character != null)
            {
                try { var e = character.Effective(); str = e.STR; dex = e.DEX; } catch (System.Exception) { }
            }
            MaxStamina = Rules.MaxStamina(str, dex);
            if (!staminaReady) { Stamina = MaxStamina; staminaReady = true; }

            if (Winded && Stamina >= MaxStamina * WindedUntil) Winded = false;
            bool sprint = run && moving && !Winded;
            float drain = 0f;
            if (swim) drain = (moving ? (sprint ? FastSwimCost : SwimCost) : TreadCost) + (diving ? DiveCost : 0f);
            else if (sprint && !(BotGoal.HasValue && !BotTires)) drain = SprintCost;

            float dt = Time.deltaTime;
            if (drain > 0f) { Stamina -= drain * dt; lastDrain = Time.time; }
            else if (Time.time - lastDrain > RegenDelay) Stamina += Rules.StaminaRegen(str, dex) * dt;
            Stamina = Mathf.Clamp(Stamina, 0f, MaxStamina);
            if (Stamina <= 0f && (sprint || swim)) { Winded = true; sprint = false; }

            StaminaInUse = swim || sprint;
            bool drowning = swim && Stamina <= 0f;
            Drowning = drowning;
            if (drowning != drowningSent && actions != null)
            {
                drowningSent = drowning;
                actions.CmdDrowning(drowning);
            }
            return sprint;
        }

        float SwimSpeed(bool fast) => (fast ? SwimSpeedFast : SwimSpeedBase) * (Stamina <= 0f ? 0.5f : 1f);

        /// <summary>Owner: move through deep water. Float at the surface, rise with Space, dive with
        /// Ctrl (while you have breath); the river's current carries you.</summary>
        void SwimMove(Vector3 stroke, bool rise, bool dive)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float y = transform.position.y;
            float surface = WorldLayout.WaterLevel - Water.FloatDepth;
            float vy;
            if (dive && Stamina > 0f) vy = -1.8f;
            else
            {
                // Bob up to the surface (never past it); come down gently from a jump or a fall.
                vy = Mathf.Clamp((surface - y) / dt, -3f, rise ? 2.6f : 1.4f);
            }
            Vector3 velocity = stroke + Water.Current(transform.position) + Vector3.up * vy;
            controller.Move(velocity * dt);
            verticalVelocity = 0f;
            fallSpeed = 0f;
            wasGrounded = true;
            LocalSpeed = new Vector2(stroke.x, stroke.z).magnitude;
            LocalGrounded = false;
        }

        /// <summary>Respawns and teleports: a fresh breath.</summary>
        void OnTeleported()
        {
            if (!IsOwner) return;
            swimming = false; Swimming = false;
            Winded = false;
            Stamina = MaxStamina;
            if (drowningSent && actions != null) { drowningSent = false; actions.CmdDrowning(false); }
            Drowning = false;
        }
    }
}
