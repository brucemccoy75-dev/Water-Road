using UnityEngine;
using WaterRoad.World;
using WaterRoad.Combat;

namespace WaterRoad
{
    /// <summary>
    /// The animated body on a player (client only). Since 12-14 it is a Quaternius modular human
    /// (HumanBodies: the look picked at character creation, clothes from the worn gear) on the players'
    /// Person.controller; the older Human Mega Animations body with our own mesh (Water Road > Build People)
    /// is the fallback when the modular parts are missing. Reads everything it shows from what is already synced:
    /// ground speed from the position, sitting and dead from Vitals, a flinch when health drops; swings,
    /// shots, casts and gathering arrive as Act() from the server's observer calls.
    ///
    /// The prefabs live under the gitignored Assets/ThirdParty (paid pack), so a clone without them
    /// keeps the capsule: Available is false and Attach returns null.
    /// </summary>
    public sealed class PersonBody : MonoBehaviour
    {
        static GameObject male, female;
        static bool looked;

        // Palette: skin from the people's range, grail cloth near fog white, wraps in the earth colours.
        static readonly Color[] Skins =
        {
            new Color32(0xE0, 0xB8, 0x92, 255), new Color32(0xC0, 0x8A, 0x64, 255), new Color32(0xA0, 0x6E, 0x4A, 255),
            new Color32(0x86, 0x5A, 0x3C, 255), new Color32(0x6B, 0x4A, 0x32, 255),
        };
        static readonly Color[] Cloths =
        {
            new Color32(0xDD, 0xE3, 0xDC, 255), new Color32(0xD6, 0xD0, 0xBC, 255), new Color32(0xC9, 0xB4, 0x6A, 255),
            new Color32(0xB4, 0x9A, 0x5A, 255),
        };
        static readonly Color[] Wraps =
        {
            new Color32(0x4F, 0x6B, 0x3A, 255), new Color32(0x6B, 0x4A, 0x32, 255), new Color32(0x8E, 0x6A, 0x45, 255),
            new Color32(0xB5, 0x43, 0x2F, 255), new Color32(0x5D, 0x66, 0x73, 255), new Color32(0x2E, 0x46, 0x30, 255),
        };

        public Animator Anim { get; private set; }
        public string Seed { get; private set; }
        public bool Female { get; private set; }
        public Color Wrap { get; private set; }
        /// <summary>The modular body (null on the old fallback body).</summary>
        public ModularHuman Human { get; private set; }
        public HumanLook Look { get; private set; }

        Transform owner, handR, handL, head;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock mpb;
        Vitals vitals;
        Vector3 lastPos;
        float speed, airTime, lastHit, vy;
        int lastHealth = -1;
        int variant;
        float gatherUntil;
        Vector3? gatherFace;

        /// <summary>Which way the nearest gathering spot lies, so the body turns to it while gathering.</summary>
        Vector3? NearestNode()
        {
            Vector3? best = null;
            float bestD = 3.5f * 3.5f;
            foreach (var n in WaterRoad.World.Interactables.All)
            {
                if (!(n is WaterRoad.World.GatherNode g)) continue;
                Vector3 d = g.transform.position - owner.position; d.y = 0;
                if (d.sqrMagnitude < bestD && d.sqrMagnitude > 0.01f) { bestD = d.sqrMagnitude; best = d.normalized; }
            }
            return best;
        }

        public static bool Available => HumanBodies.Available || OldAvailable;

        static bool OldAvailable
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    male = Resources.Load<GameObject>("People/HumanM");
                    female = Resources.Load<GameObject>("People/HumanF");
                }
                return male != null;
            }
        }

        /// <summary>A stable hash (string.GetHashCode differs between runs and machines).</summary>
        public static uint Hash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s ?? "") { h ^= c; h *= 16777619; }
            return h;
        }

        /// <summary>Put a body on `owner` (local origin at the feet, +Z forward). The seed picks the
        /// build and colours, so everyone sees the same person for the same name.</summary>
        public static PersonBody Attach(Transform owner, string seed, string look = null)
        {
            if (NetworkBootstrap.IsHeadless) return null;
            if (HumanBodies.Available)
            {
                HumanLook l = HumanLook.From(look, seed);
                ModularHuman mh = HumanBodies.Create(owner, l, seed);
                if (mh != null)
                {
                    var mpb = mh.gameObject.AddComponent<PersonBody>();
                    mpb.SetupModular(owner, seed, l, mh);
                    return mpb;
                }
            }
            if (!OldAvailable) return null;
            uint h = Hash(seed);
            bool fem = female != null && (h & 1) == 1;
            GameObject go = Instantiate(fem ? female : male, owner, false);
            go.name = "Person";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var pb = go.AddComponent<PersonBody>();
            pb.Setup(owner, seed, fem, h);
            return pb;
        }

        void Setup(Transform o, string seed, bool fem, uint h)
        {
            owner = o;
            Seed = seed;
            Female = fem;
            Anim = GetComponent<Animator>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            vitals = o.GetComponent<Vitals>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "B-handProp.R") handR = t;
                else if (t.name == "B-handProp.L") handL = t;
                else if (t.name == "B-head") head = t;
            }
            handR = handR != null ? handR : transform;
            handL = handL != null ? handL : transform;
            head = head != null ? head : transform;
            Wrap = Wraps[(h >> 9) % Wraps.Length];
            Tint(Skins[(h >> 1) % Skins.Length], Cloths[(h >> 5) % Cloths.Length], Wrap);
            lastPos = o.position;
        }

        void SetupModular(Transform o, string seed, HumanLook l, ModularHuman mh)
        {
            owner = o;
            Seed = seed;
            Look = l;
            Female = l.Female;
            Human = mh;
            Anim = mh.Anim;
            vitals = o.GetComponent<Vitals>();
            var (blade, shield) = HumanBodies.Mounts(mh, l.Female);
            // GearVisual builds a held weapon along +Y from the grip (the old rig's hand-prop bones): a holder
            // turned so that +Y runs out along the blade mount's +Z, the tip.
            handR = new GameObject("Hand Main").transform;
            handR.SetParent(blade, false);
            handR.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // The shield: the disc's face along the mount's +Z (outward), its back on the sleeve.
            handL = new GameObject("Hand Off").transform;
            handL.SetParent(shield, false);
            handL.localPosition = new Vector3(0, 0, 0.026f);
            handL.localScale = Vector3.one * 0.82f;
            head = mh.Bone("Head") ?? transform;
            Wrap = Color.white;
            lastPos = o.position;
        }

        /// <summary>Dress the modular body for the look and the visible gear (AppearanceSlots order).</summary>
        public void Dress(HumanLook l, WaterRoad.Data.ItemDef[] worn)
        {
            if (Human == null) return;
            if (l.Female != Look.Female) return;   // a change of sex needs a new skeleton: PlayerCharacter rebuilds
            Look = l;
            HumanBodies.Dress(Human, l, HumanBodies.OutfitFor(l, Seed, worn));
        }

        public Transform Hand(bool right) => right ? handR : handL;
        public Transform Head => head;

        public void Tint(Color skinColour, Color cloth, Color wrap)
        {
            if (skin == null || Human != null) return;
            mpb ??= new MaterialPropertyBlock();
            Color[] cs = { skinColour, cloth, wrap };
            for (int i = 0; i < 3 && i < skin.sharedMaterials.Length; i++)
            {
                mpb.Clear();
                mpb.SetColor("_BaseColor", cs[i]);
                skin.SetPropertyBlock(mpb, i);
            }
        }

        /// <summary>Worn chest gear shows as the wrap's colour; null puts the person's own back.</summary>
        public void ChestColour(Color? c)
        {
            if (skin == null || Human != null) return;
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor("_BaseColor", c ?? Wrap);
            skin.SetPropertyBlock(mpb, 2);
        }

        /// <summary>Play an action: swing, punch, shoot, cast, castall, gather, hit.</summary>
        public void Act(string what)
        {
            if (Anim == null || (vitals != null && vitals.Dead.Value && what != "gatherstop")) return;
            switch (what)
            {
                case "swing": Anim.SetInteger("Variant", variant = (variant + 1) % 3); Anim.SetTrigger("Swing"); break;
                case "punch": Anim.SetInteger("Variant", variant = (variant + 1) % 2); Anim.SetTrigger("Punch"); break;
                case "shoot": Anim.SetTrigger("Shoot"); break;
                case "cast": Anim.SetTrigger("Cast"); break;
                case "castall": Anim.SetTrigger("CastAll"); break;
                case "gather":
                    Anim.SetBool("Gathering", true);
                    gatherUntil = Time.time + 6f;
                    gatherFace = NearestNode();
                    break;
                case "gatherstop": Anim.SetBool("Gathering", false); break;
                case "hit": Anim.SetTrigger("Hit"); break;
            }
        }

        private void LateUpdate()
        {
            if (owner == null || Anim == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = owner.position - lastPos;
            lastPos = owner.position;
            // Teleports and respawns jump the position: ignore anything faster than a sprint by far.
            float flat = new Vector3(d.x, 0, d.z).magnitude / dt;
            if (flat > 25f) flat = 0f;
            speed = Mathf.Lerp(speed, flat, 1f - Mathf.Exp(-dt * 10f));
            vy = Mathf.Lerp(vy, d.y / dt, 1f - Mathf.Exp(-dt * 12f));

            // Swimming (World/Water.cs) counts as footing: the legs tread instead of the fall pose.
            bool swimming = Water.Swimming(owner.position);
            WaterBodies.Note(this, owner.position);   // no foam ring drawn round a body in the water
            bool onGround = swimming || Physics.Raycast(owner.position + Vector3.up * 0.3f, Vector3.down, 0.55f, ~0, QueryTriggerInteraction.Ignore);
            // A real jump (rising fast) counts as airborne at once; a bump in the ground has to last.
            airTime = onGround && vy < 2f ? 0f : vy > 3f ? Mathf.Max(airTime + dt, 0.2f) : airTime + dt;
            Anim.SetFloat("VSpeed", vy);
            bool dead = vitals != null && vitals.Dead.Value;

            Anim.SetFloat("Speed", Mathf.Min(speed, 6f));
            Anim.SetFloat("MoveRate", speed > 6f ? speed / 6f : 1f);
            Anim.SetBool("Grounded", airTime < 0.18f || PlayerMotor.DevFly && owner == (PlayerCharacter.Local != null ? PlayerCharacter.Local.transform : null));
            Anim.SetBool("Sit", vitals != null && vitals.Sitting.Value && !dead);
            Anim.SetBool("Dead", dead);
            if (gatherUntil > 0f && Time.time > gatherUntil) { gatherUntil = 0f; Anim.SetBool("Gathering", false); }
            bool gathering = Anim.GetBool("Gathering") && speed < 1f;
            Quaternion want = gathering && gatherFace.HasValue ? Quaternion.LookRotation(gatherFace.Value) : owner.rotation;
            // A swimmer leans into the stroke.
            if (swimming && !dead) want *= Quaternion.Euler(Mathf.Clamp(speed * 9f, 0f, 30f), 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-dt * 10f));

            if (vitals != null)
            {
                int hp = vitals.Health.Value;
                if (lastHealth >= 0 && hp < lastHealth && !dead && Time.time - lastHit > 0.7f)
                {
                    lastHit = Time.time;
                    Act("hit");
                }
                lastHealth = hp;
            }
        }
    }
}
