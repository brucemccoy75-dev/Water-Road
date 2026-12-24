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
    /// ground speed from the position, sitting and dead from Vitals, a flinch when health drops; casts and
    /// gathering arrive as Act() from the server's observer calls, and blows, given and taken, from Combat/Blows
    /// (PersonBody.Fight.cs).
    ///
    /// The prefabs live under the gitignored Assets/ThirdParty (paid pack), so a clone without them
    /// keeps the capsule: Available is false and Attach returns null.
    /// </summary>
    public sealed partial class PersonBody : MonoBehaviour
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
        Transform handOff;   // Dual Wield: the off-hand weapon's holder (the left fist; the old body uses handL)
        Combatant combatant;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock mpb;
        Vitals vitals;
        /// <summary>A follower's body hangs under its NPC and has no Vitals of its own: NpcVisual says when it is sitting.</summary>
        public bool Sitting;
        /// <summary>It does not walk: it goes over the ground upright (Ezra on her feet).</summary>
        public bool Glides;

        /// <summary>A body hung under an NPC that lives and dies as that NPC does: it flinches, falls, and draws its
        /// weapon by these (a companion's doesn't, and is laid down by NpcVisual).</summary>
        public void LiveAs(Vitals v, Combatant c) { vitals = v; combatant = c; }
        Vector3 lastPos;
        float speed, airTime, lastHit, vy;
        int lastHealth = -1;
        float gatherUntil, swimLift;
        Vector3 offset;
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
            combatant = o.GetComponent<Combatant>();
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
            // Dual Wield (Bruce 12-15): a blade mount in the left fist, the right one mirrored across the body.
            Transform offMount = mh.Socket("hand_l", "Mount Blade L");
            if (offMount != null && blade != null)
            {
                MirrorAcross(offMount, blade, mh);
                handOff = new GameObject("Hand Off Blade").transform;
                handOff.SetParent(offMount, false);
                handOff.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            head = mh.Bone("Head") ?? transform;
            Wrap = Color.white;
            lastPos = o.position;
            SetupSheaths(mh);
            SetupArms(mh);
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
        /// <summary>Where an off-hand weapon is held (Dual Wield): the left fist, else the old body's left hand.</summary>
        public Transform OffWeaponHand => handOff != null ? handOff : handL;

        /// <summary>Put dst where src would be on the other side of the body (mirrored across the body's middle,
        /// left for right). Done at creation, while the rig stands in its symmetric rest pose.</summary>
        static void MirrorAcross(Transform dst, Transform src, ModularHuman mh)
        {
            Quaternion frame = BodyFrame(mh), inv = Quaternion.Inverse(frame);
            Transform l = mh.Bone("upperarm_l"), r = mh.Bone("upperarm_r");
            Vector3 centre = l != null && r != null ? (l.position + r.position) * 0.5f : mh.transform.position;
            Vector3 lp = inv * (src.position - centre); lp.x = -lp.x;
            Quaternion lr = inv * src.rotation;
            dst.position = centre + frame * lp;
            dst.rotation = frame * new Quaternion(lr.x, -lr.y, -lr.z, lr.w);
        }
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

        /// <summary>Play an action with no blow in it: a swing or a shot at the air, cast, castall, gather, hit.</summary>
        public void Act(string what)
        {
            if (Anim == null || (vitals != null && vitals.Dead.Value && what != "gatherstop")) return;
            switch (what)
            {
                case "swing": Strike(BlowKind.Weapon, BlowHand.Main); break;
                case "punch": Strike(BlowKind.Bare, BlowHand.Main); break;
                case "shoot": Strike(BlowKind.Shot, BlowHand.Main); break;
                case "cast":
                {
                    Fought(false);
                    Move m = Pick(Casts);
                    lastCast = Time.time;
                    Play(m.state, 0.1f, m.lands - CastWait);
                    break;
                }
                case "castall": Fought(false); lastCast = Time.time; Play("CastAll", 0.1f); break;
                case "gather":
                    Anim.SetBool("Gathering", true);
                    gatherUntil = Time.time + 6f;
                    gatherFace = NearestNode();
                    break;
                case "gatherstop": Anim.SetBool("Gathering", false); break;
                case "hit": Flinch(false); break;
            }
        }

        // Past DrawDistance (a few pixels tall in the haze) a body is not drawn, skinned or animated: the
        // villagers seen across the valley cost ten skinned meshes each at 500 m. Checked a few times a second.
        const float DrawDistance = 300f;
        bool farHidden;
        float nextFarCheck;

        bool Far()
        {
            if (Time.time < nextFarCheck) return farHidden;
            nextFarCheck = Time.time + 0.25f + Random.value * 0.1f;
            Camera cam = Camera.main;
            bool far = cam != null && (cam.transform.position - transform.position).sqrMagnitude > DrawDistance * DrawDistance;
            if (far || farHidden)   // while far, again each check: clothes put on meanwhile are new renderers
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = far;
            if (far != farHidden)
            {
                Anim.keepAnimatorStateOnDisable = true;
                Anim.enabled = !far;
            }
            farHidden = far;
            return far;
        }

        private void LateUpdate()
        {
            if (owner == null || Anim == null) return;
            if (Far()) { lastPos = owner.position; return; }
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
            bool dead = vitals != null && vitals.ShownDead;
            // Coming down hard on standing feet (the landing only shows then).
            if (airTime > 0f) Anim.SetBool("HardLand", airTime > 0.45f && speed < 1.8f);
            Anim.SetBool("Swimming", swimming && !dead);

            Anim.SetFloat("Speed", Glides ? 0f : Mathf.Min(speed, 6f));
            Anim.SetFloat("MoveRate", speed > 6f ? speed / 6f : 1f);
            Anim.SetBool("Grounded", airTime < 0.18f || PlayerMotor.DevFly && owner == (PlayerCharacter.Local != null ? PlayerCharacter.Local.transform : null));
            Anim.SetBool("Sit", (Sitting || vitals != null && vitals.Sitting.Value) && !dead);
            Anim.SetBool("Dead", dead);
            if (gatherUntil > 0f && Time.time > gatherUntil) { gatherUntil = 0f; Anim.SetBool("Gathering", false); }
            bool gathering = Anim.GetBool("Gathering") && speed < 1f;
            Quaternion want = gathering && gatherFace.HasValue ? Quaternion.LookRotation(gatherFace.Value) : owner.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-dt * 10f));

            if (vitals != null)
            {
                // Hurt by something that was no blow (a spell, a fall, drowning): Blows calls Struck for the rest.
                int hp = vitals.ShownHealth;
                if (lastHealth >= 0 && hp < lastHealth && !dead && Time.time - lastHit > 0.7f)
                {
                    lastHit = Time.time;
                    Flinch(lastHealth - hp > vitals.MaxHealth.Value * 0.2f);
                }
                lastHealth = hp;
            }
            // The stroke lies along the clip's own ground: lift it to the surface.
            swimLift = Mathf.MoveTowards(swimLift, swimming && !dead && speed > 0.8f ? 0.28f : 0f, dt * 0.6f);
            UpdateSheath(dead);
            Fighting(dt, dead, swimming);
            Vector3 off = Offset();
            if (transform.parent != null) off = transform.parent.InverseTransformVector(off);
            if (off != offset) { transform.localPosition += off - offset; offset = off; }
            RelaxArms(dt, dead);
            Finish();
        }

        // ------------------------------------------------------------------ sheathing (Bruce 12-14)
        // Out of a fight the blade goes to the left hip and the shield (or a bow) onto the back; a fight
        // (auto-attack on, a swing, a cast, a hit taken) draws them again. The swap happens part-way through
        // the pack's sheathe / unsheathe clips.

        /// <summary>Seconds after the last blow, given or taken, before the weapon goes away.</summary>
        public const float SheatheAfter = 7f;

        Transform hip, back, bowBack, poleBack, handRHome, handLHome;
        Transform hipR, handOffHome;   // Dual Wield: the off-hand blade sheathes on the right hip
        Vector3 handOffPos;
        Quaternion handOffRot;
        int placedKind = -1;   // what the right hand's holder was put away as: 0 at the hip, 1 a bow, 2 a long weapon
        Vector3 handRPos, handLPos, handLScale;
        Quaternion handRRot, handLRot;
        bool sheathed;
        float lastFight = -99f, swapAt = -1f;
        bool swapTo;    // the state the pending swap puts the gear in (true = sheathed)

        void Fought(bool instant)
        {
            lastFight = Time.time;
            if (!sheathed && !(swapAt >= 0f && swapTo)) return;
            if (instant) { swapAt = -1f; Place(false); }
            else Draw(true);
        }

        void SetupSheaths(ModularHuman mh)
        {
            handRHome = handR.parent; handRPos = handR.localPosition; handRRot = handR.localRotation;
            handLHome = handL.parent; handLPos = handL.localPosition; handLRot = handL.localRotation; handLScale = handL.localScale;
            // Holders on the pelvis and the upper spine, placed in the character's frame now (the rig stands
            // upright under an identity root at creation, so its frame is the body's).
            Transform pelvis = mh.Bone("pelvis"), chest = mh.Bone("spine_03");
            // The body's own frame, from its shoulders (the body transform can face the other way from the rig).
            Quaternion frame = BodyFrame(mh);
            Vector3 Dir(Vector3 v) => frame * v;
            if (pelvis != null)
            {
                hip = new GameObject("Sheath Hip").transform;
                hip.SetParent(pelvis, false);
                // The grip forward of the left hip, the blade down and back along the thigh (+Y of the holder).
                hip.position = new Vector3(pelvis.position.x, pelvis.position.y - 0.02f, pelvis.position.z) + Dir(new Vector3(-0.19f, 0f, 0.1f));
                hip.rotation = frame * Quaternion.LookRotation(Vector3.left, new Vector3(0.08f, -0.72f, -0.69f).normalized);
                if (handOff != null)
                {
                    hipR = new GameObject("Sheath Hip R").transform;
                    hipR.SetParent(pelvis, false);
                    MirrorAcross(hipR, hip, mh);
                    handOffHome = handOff.parent; handOffPos = handOff.localPosition; handOffRot = handOff.localRotation;
                }
            }
            if (chest != null)
            {
                // Shield: face out behind (+Z of the holder backwards), hung slightly low and tilted.
                back = new GameObject("Sheath Back").transform;
                back.SetParent(chest, false);
                back.position = chest.position + Dir(new Vector3(0f, -0.08f, -0.17f));
                back.rotation = frame * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-8f, 0f, 0f);
                // A bow across the back, corner to corner (its stave runs along the holder's X).
                bowBack = new GameObject("Sheath Bow").transform;
                bowBack.SetParent(chest, false);
                bowBack.position = chest.position + Dir(new Vector3(0f, -0.05f, -0.2f));
                bowBack.rotation = frame * Quaternion.Euler(0f, 0f, 50f) * Quaternion.Euler(90f, 0f, 0f);
                // A spear or long blade: the grip low on the left of the back, the shaft up over the right shoulder.
                poleBack = new GameObject("Sheath Pole").transform;
                poleBack.SetParent(chest, false);
                poleBack.position = chest.position + Dir(new Vector3(-0.16f, -0.38f, -0.2f));
                poleBack.rotation = frame * Quaternion.Euler(0f, 0f, -28f);
            }
            // A body that has never fought starts with its weapon put away.
            Place(true);
        }

        /// <summary>Hang what is put away further out, in metres: hips to the side, back behind. For a body in thick
        /// clothes, called as it is made (it still stands in the rig's rest pose).</summary>
        public void Clear(float side, float behind)
        {
            if (Human == null || hip == null || back == null) return;
            Quaternion frame = BodyFrame(Human);
            float s = transform.lossyScale.x;
            hip.position += frame * new Vector3(-side, 0f, 0.03f) * s;
            if (hipR != null) hipR.position += frame * new Vector3(side, 0f, 0.03f) * s;
            foreach (Transform t in new[] { back, bowBack, poleBack })
                if (t != null) t.position += frame * new Vector3(0f, 0f, -behind) * s;
        }

        public bool InFight =>
            (combatant != null && combatant.Attacking.Value) || Time.time - lastFight < SheatheAfter;

        /// <summary>What the right hand holds, from the shapes GearVisual made: 1 a bow (a wide stave), 2 a long
        /// weapon (over a metre), 0 anything else.</summary>
        int HeldKind()
        {
            Transform g = handR.Find("Gear Main");
            if (g == null || g.childCount == 0) return 0;
            // A modelled weapon (WeaponModels) says by its name; the blocked-out ones by their shape.
            string n = g.GetChild(0).name;
            if (n.StartsWith("Model")) return n == "Model Long" ? 2 : 0;
            Vector3 sc = g.GetChild(0).localScale;
            return sc.x > 0.5f ? 1 : sc.y > 1f ? 2 : 0;
        }

        void UpdateSheath(bool dead)
        {
            if (hip == null || back == null) return;
            bool want = !dead && !InFight;
            if (sheathed && swapAt < 0f && HeldKind() != placedKind) Place(true);   // the gear changed while put away
            if (swapAt >= 0f)
            {
                if (Time.time >= swapAt) { swapAt = -1f; Place(swapTo); }
                return;
            }
            if (want != sheathed) Draw(!want);
        }

        /// <summary>Start drawing (true) or putting away (false), with the clip if there is one.</summary>
        void Draw(bool draw)
        {
            if (hip == null || back == null) return;
            bool any = Holding != Style.Fists || handL.Find("Gear Off") != null;
            if (!any || !isActiveAndEnabled || Busy || looping != null || !Play(draw ? "Unsheathe" : "Sheathe", 0.1f)) { swapAt = -1f; Place(!draw); return; }
            swapTo = !draw;
            // The hand reaches the hip about a third into the draw, and halfway through the put-away.
            swapAt = Time.time + (draw ? 0.28f : 0.55f);
        }

        void Place(bool away)
        {
            sheathed = away;
            if (hip == null || back == null) return;
            if (away)
            {
                placedKind = HeldKind();
                handR.SetParent(placedKind == 1 ? bowBack : placedKind == 2 ? poleBack : hip, false);
                handR.localPosition = Vector3.zero;
                handR.localRotation = Quaternion.identity;
                handL.SetParent(back, false);
                handL.localPosition = Vector3.zero;
                handL.localRotation = Quaternion.identity;
                if (handOff != null && hipR != null)
                {
                    bool bow = Holding == Style.Bow && bowBack != null;   // held in the left hand: across the back, not at the hip
                    handOff.SetParent(bow ? bowBack : hipR, false);
                    handOff.localPosition = Vector3.zero;
                    handOff.localRotation = bow ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
                }
            }
            else
            {
                handR.SetParent(handRHome, false);
                handR.localPosition = handRPos; handR.localRotation = handRRot;
                handL.SetParent(handLHome, false);
                handL.localPosition = handLPos; handL.localRotation = handLRot; handL.localScale = handLScale;
                if (handOff != null && handOffHome != null)
                {
                    handOff.SetParent(handOffHome, false);
                    handOff.localPosition = handOffPos; handOff.localRotation = handOffRot;
                }
            }
        }

        /// <summary>For tests: is the gear put away now?</summary>
        public bool Sheathed => sheathed;

        // ------------------------------------------------------------------ arms at rest (Bruce 12-14)
        // The pack's idle was made on a slim mannequin; on the broad Quaternius bodies the same muscle values
        // hold the arms out from the sides, bowed. A small correction after the Animator brings the upper arms
        // in and the forearms back a little, full while standing or walking with nothing playing on the arms,
        // and none during an action (a swing, a cast) or while sitting, gathering or dead.

        /// <summary>Upper arm toward the body, forearm back out (degrees, about the body's forward axis).</summary>
        public static float ArmIn = 9f, ForeOut = 4f;

        Transform upperL, upperR, foreL, foreR;
        float relax;

        void SetupArms(ModularHuman mh)
        {
            upperL = mh.Bone("upperarm_l"); upperR = mh.Bone("upperarm_r");
            foreL = mh.Bone("lowerarm_l"); foreR = mh.Bone("lowerarm_r");
            chestBone = mh.Bone("spine_03") ?? mh.Bone("pelvis");
            spineBone = mh.Bone("spine_01");
            if (chestBone != null) fwdInChest = chestBone.InverseTransformDirection(BodyFrame(mh) * Vector3.forward);
        }

        Transform chestBone, spineBone;
        Vector3 fwdInChest = Vector3.forward;

        /// <summary>Which way the body faces, from its bones: right is from the left shoulder to the right one.</summary>
        static Quaternion BodyFrame(ModularHuman mh)
        {
            Transform l = mh.Bone("upperarm_l"), r = mh.Bone("upperarm_r");
            if (l == null || r == null) return mh.transform.rotation;
            Vector3 right = Vector3.ProjectOnPlane(r.position - l.position, Vector3.up);
            if (right.sqrMagnitude < 1e-6f) return mh.transform.rotation;
            return Quaternion.LookRotation(Vector3.Cross(right.normalized, Vector3.up), Vector3.up);
        }

        void RelaxArms(float dt, bool dead)
        {
            if (upperL == null || upperR == null || Anim == null) return;
            bool calm = !dead && !Anim.GetBool("Sit") && !Anim.GetBool("Gathering") && Anim.layerCount > 1 &&
                        Anim.GetCurrentAnimatorStateInfo(1).IsName("Empty") && !Anim.IsInTransition(1) &&
                        Anim.GetCurrentAnimatorStateInfo(0).IsName("Move");
            relax = Mathf.MoveTowards(relax, calm ? 1f - fight : 0f, dt * 4f);
            if (relax <= 0.001f) return;
            Vector3 fwd = chestBone != null ? chestBone.TransformDirection(fwdInChest) : transform.forward;
            Turn(upperL, fwd, ArmIn * relax);
            Turn(upperR, fwd, -ArmIn * relax);
            if (foreL != null) Turn(foreL, fwd, -ForeOut * relax);
            if (foreR != null) Turn(foreR, fwd, ForeOut * relax);
        }

        static void Turn(Transform bone, Vector3 axis, float deg) => bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation;
    }
}
