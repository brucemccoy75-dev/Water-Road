using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad
{
    /// <summary>
    /// Builds and dresses the players' bodies from the Quaternius modular parts (HumanCatalog): one skeleton
    /// per sex, driven by the players' Person.controller through Humanoid retargeting, every part at its game
    /// and far level under a LODGroup. The look (HumanLook) decides head, hair, beard and skin; worn gear
    /// decides the clothes (OutfitFor: each item becomes a piece of the Ranger or Peasant outfit, in one of
    /// the three colour textures, tinted to the item's colour). An empty slot shows plain peasant clothes.
    /// </summary>
    public static class HumanBodies
    {
        /// <summary>Visible gear in PlayerCharacter.Appearance, in this order, separated by '|'.</summary>
        public static readonly EquipSlot[] AppearanceSlots =
        {
            EquipSlot.MainHand, EquipSlot.OffHand, EquipSlot.Head, EquipSlot.Chest, EquipSlot.Arms,
            EquipSlot.Hands, EquipSlot.Legs, EquipSlot.Feet, EquipSlot.Back, EquipSlot.Waist,
            EquipSlot.Light,   // not worn: GearVisual.CarryLight shows it at the hip
        };

        /// <summary>The clothing slots a body can wear; Dress puts on or takes off each of these.</summary>
        public static readonly Slot[] Clothing =
            { Slot.Hood, Slot.Torso, Slot.Belt, Slot.Arms, Slot.Bracers, Slot.Shoulders, Slot.Legs, Slot.Kneepads, Slot.Feet };

        // Where the weapons sit, per sex, in their bone's local frame: measured once from the idle pose on the
        // game-level body (HumanCatalogBuilder.MeasureMounts, the method from the modular-humans test) and
        // written in here so the attach point is fixed. Blade: on hand_r, the grip in the fist, +Z the tip,
        // +Y the back of the hand. Shield: on lowerarm_l, its back on the outside of the forearm, +Z outward.
        // Measured 12-14 (Build Human Catalog log): the shield's back 8.2 cm out from the male forearm bone, 5.7 cm on the female.
        public static readonly Vector3 BladePosM = new Vector3(0.0294f, 0.0940f, 0.0117f), BladePosF = new Vector3(0.0312f, 0.0755f, 0.0154f);
        public static readonly Quaternion BladeRotM = new Quaternion(-0.20621f, 0.09246f, 0.67266f, 0.70460f), BladeRotF = new Quaternion(-0.21396f, 0.09437f, 0.65659f, 0.71708f);
        public static readonly Vector3 ShieldPosM = new Vector3(0.0792f, 0.1353f, -0.0198f), ShieldPosF = new Vector3(0.0533f, 0.1064f, -0.0216f);
        public static readonly Quaternion ShieldRotM = new Quaternion(0f, -0.78834f, 0f, -0.61523f), ShieldRotF = new Quaternion(0f, -0.82950f, 0f, -0.55851f);

        static RuntimeAnimatorController male, female;
        static bool looked;

        public static bool Available
        {
            get
            {
                HumanCatalog c = HumanCatalog.Get();
                if (c == null || c.maleRig == null || c.femaleRig == null) return false;
                if (!looked)
                {
                    looked = true;
                    male = Resources.Load<RuntimeAnimatorController>("People/Person");
                    female = Resources.Load<RuntimeAnimatorController>("People/PersonF") ?? male;
                }
                // The animations are the paid Human pack (gitignored): without them, the old fallback.
                return male != null;
            }
        }

        public static RuntimeAnimatorController Controller(bool fem) { _ = Available; return fem ? female : male; }

        /// <summary>A mean-coloured texture times this tint comes out as `target`.</summary>
        public static Color TintFor(Color target, Color mean)
        {
            Color t = target.linear, m = mean.linear;
            return new Color(Mathf.Min(3f, t.r / Mathf.Max(0.02f, m.r)), Mathf.Min(3f, t.g / Mathf.Max(0.02f, m.g)), Mathf.Min(3f, t.b / Mathf.Max(0.02f, m.b)), 1f).gamma;
        }

        static string Sex(bool fem) => fem ? "F" : "M";

        /// <summary>A bare body of the look's sex under `parent` (origin at the feet, +Z forward), with its head,
        /// eyes, brows, hair and beard on and the base clothes; null when the parts are not here.</summary>
        public static ModularHuman Create(Transform parent, HumanLook look, string seed)
        {
            if (!Available) return null;
            HumanCatalog cat = HumanCatalog.Get();
            GameObject go = Object.Instantiate(look.Female ? cat.femaleRig : cat.maleRig, parent, false);
            go.name = "Person";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var mh = go.GetComponent<ModularHuman>();
            mh.LodTransitions = cat.transitions;
            Animator a = mh.Anim;
            a.runtimeAnimatorController = Controller(look.Female);
            a.applyRootMotion = false;
            // Always: with CullUpdateTransforms the LOD'd skinned parts never counted as seen and every body
            // stood in the bind pose. A handful of people on screen, so the cost is small.
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Dress(mh, look, OutfitFor(look, seed, null));
            return mh;
        }

        // ------------------------------------------------------------------ outfits

        /// <summary>One clothing piece: which outfit file it comes from, which of its three colour textures, and
        /// the colour it is tinted to (none: the texture's own colours).</summary>
        public struct Piece
        {
            public string outfit;
            public int tex;
            public Color? colour;
            public string item;     // the item it shows, or null for base clothes

            public override string ToString() => $"{outfit}{tex}{(colour.HasValue ? "#" + ColorUtility.ToHtmlStringRGB(colour.Value) : "")}";
        }

        static bool Has(ItemDef d, params string[] words)
        {
            foreach (string w in words) if (d.id.Contains(w)) return true;
            return false;
        }

        static int TexOf(string id) => 1 + (int)(PersonBody.Hash(id) % 3u);

        static Piece Of(string outfit, ItemDef d) => new Piece { outfit = outfit, tex = TexOf(d.id), colour = d.color, item = d.id };

        /// <summary>The clothes for this look and worn gear (`worn` in AppearanceSlots order; null = nothing worn).
        /// The gear-to-piece table is in the README ("Player bodies").</summary>
        public static Dictionary<Slot, Piece> OutfitFor(HumanLook look, string seed, ItemDef[] worn)
        {
            ItemDef W(EquipSlot s)
            {
                if (worn == null) return null;
                int i = System.Array.IndexOf(AppearanceSlots, s);
                return i >= 0 && i < worn.Length ? worn[i] : null;
            }
            int baseTex = 1 + (int)((PersonBody.Hash(seed ?? "") >> 3) % 3u);
            var o = new Dictionary<Slot, Piece>
            {
                [Slot.Torso] = new Piece { outfit = "Peasant", tex = baseTex },
                [Slot.Arms] = new Piece { outfit = "Peasant", tex = baseTex },
                [Slot.Legs] = new Piece { outfit = "Peasant", tex = baseTex },
                [Slot.Feet] = new Piece { outfit = "Peasant", tex = baseTex },
            };
            ItemDef head = W(EquipSlot.Head), chest = W(EquipSlot.Chest), arms = W(EquipSlot.Arms), hands = W(EquipSlot.Hands);
            ItemDef legs = W(EquipSlot.Legs), feet = W(EquipSlot.Feet), back = W(EquipSlot.Back), waist = W(EquipSlot.Waist);

            if (head != null) o[Slot.Hood] = Of("Ranger", head);
            if (chest != null)
            {
                bool heavy = chest.armour >= 9 || Has(chest, "plate", "mail", "scrap", "vest", "jacket");
                o[Slot.Torso] = Of(heavy ? "Ranger" : "Peasant", chest);
                // Plate and pelts come with something on the shoulders (unless a cloak is there).
                if (back == null && (heavy && chest.armour >= 12 || Has(chest, "fur"))) o[Slot.Shoulders] = Of("Ranger", chest);
            }
            if (back != null) o[Slot.Shoulders] = Of("Ranger", back);
            if (arms != null) o[Slot.Bracers] = Of("Ranger", arms);
            if (hands != null) o[Slot.Arms] = Of("Ranger", hands);             // the ranger's sleeves end in gloves
            if (legs != null)
            {
                bool armoured = legs.armour >= 8 || Has(legs, "greave", "plate");
                o[Slot.Legs] = Of(armoured || legs.armour >= 5 ? "Ranger" : "Peasant", legs);
                if (armoured) o[Slot.Kneepads] = Of("Ranger", legs);
            }
            if (feet != null) o[Slot.Feet] = Of(Has(feet, "boot") ? "Ranger" : "Peasant", feet);
            if (waist != null) o[Slot.Belt] = Of("Ranger", waist);
            return o;
        }

        // ------------------------------------------------------------------ dressing

        /// <summary>What is on each slot now (part key + texture), so Dress only swaps what changed.</summary>
        sealed class Dressed : MonoBehaviour
        {
            public readonly Dictionary<Slot, string> keys = new Dictionary<Slot, string>();
            public HumanLook look;
            public bool any;
        }

        /// <summary>How much of a gear piece's colour is the item's dye (the rest is the texture's own colours).</summary>
        public const float DyeAmount = 0.78f;

        static void Put(ModularHuman mh, Dressed d, Slot slot, HumanCatalog.Part part, Material mat, Color? tint, Color? dye = null)
        {
            if (part == null) { Off(mh, d, slot); return; }
            string key = part.key + "/" + (mat != null ? mat.name : "");
            if (!d.keys.TryGetValue(slot, out string had) || had != key)
            {
                mh.EquipLevels(slot, part.levels, part.bones, new[] { mat });
                d.keys[slot] = key;
            }
            Color dc = dye ?? Color.clear;
            if (dye.HasValue) dc.a = DyeAmount;
            mh.Tint(slot, tint ?? Color.white, dc);
        }

        static void Off(ModularHuman mh, Dressed d, Slot slot)
        {
            if (!d.keys.Remove(slot)) return;
            mh.Unequip(slot);
        }

        /// <summary>Put the look and the clothes on `mh`, changing only what differs from what it wears.</summary>
        public static void Dress(ModularHuman mh, HumanLook look, Dictionary<Slot, Piece> outfit)
        {
            HumanCatalog cat = HumanCatalog.Get();
            if (mh == null || cat == null) return;
            Dressed d = mh.GetComponent<Dressed>() ?? mh.gameObject.AddComponent<Dressed>();
            string s = Sex(look.Female);
            Material skinMat = look.Female ? cat.skinFemale : cat.skinMale;
            Color skin = TintFor(HumanLook.Skins[look.Skin], cat.skinMean);
            Color hair = TintFor(HumanLook.HairColours[look.HairColour], cat.hairMean);

            Put(mh, d, Slot.Head, cat.Find(s + "/Head"), skinMat, skin);
            Put(mh, d, Slot.Eyes, cat.Find(s + "/Eyes"), cat.eye, null);
            Put(mh, d, Slot.Brows, cat.Find(s + "/Brows"), look.Female ? cat.hair2 : cat.hair1, hair);
            string style = look.HairFile;
            Put(mh, d, Slot.Hair, style != null ? cat.Find("Hair/" + style) : null, style == "Hair_Long" || style == "Hair_Buns" ? cat.hair2 : cat.hair1, hair);
            Put(mh, d, Slot.Beard, look.Beard && !look.Female ? cat.Find("Hair/Hair_Beard") : null, cat.hair1, hair);

            bool hands = true;
            foreach (Slot slot in Clothing)
            {
                if (outfit == null || !outfit.TryGetValue(slot, out Piece p)) { Off(mh, d, slot); continue; }
                HumanCatalog.Part part = cat.Find($"{s}/{p.outfit}/{slot}");
                if (part == null && p.outfit == "Peasant") part = cat.Find($"{s}/Ranger/{slot}");   // no such peasant piece
                Material mat = cat.Outfit(part != null && part.key.Contains("/Ranger/") ? "Ranger" : "Peasant", p.tex);
                // Gear is dyed its item's colour over the texture's light and shade (Stylized _Dye), scaled so
                // the piece's own mean shade (not the whole texture's) comes out as the item's colour.
                Color? dye = p.colour;
                if (dye.HasValue && part != null && part.mids != null && part.mids.Length >= p.tex && part.mids[p.tex - 1] > 0.001f)
                {
                    float k = Mathf.Clamp(mat.GetFloat("_DyeMid") / part.mids[p.tex - 1], 0.4f, 2.5f);
                    Color lin = dye.Value.linear * k;
                    dye = new Color(lin.r, lin.g, lin.b, 1f).gamma;
                }
                Put(mh, d, slot, part, mat, null, dye);
                if (slot == Slot.Arms && part != null) hands = part.hasHands;
            }
            // Sleeves that stop short (the man's peasant shirt) leave the forearms and hands out: the body's own.
            Put(mh, d, Slot.Hands, hands ? null : cat.Find(s + "/Hands"), skinMat, skin);
            // A hood hides the hair under it (hair through cloth is the usual clip); the beard stays.
            if (mh.Worn.ContainsKey(Slot.Hair)) mh.Show(Slot.Hair, outfit == null || !outfit.ContainsKey(Slot.Hood));
            d.look = look;
            d.any = true;
        }

        /// <summary>For tests and logs: "Torso=F/Ranger/Torso/Q_Ranger_2 ..." for every worn slot.</summary>
        public static string Describe(ModularHuman mh)
        {
            if (mh == null) return "(no body)";
            Dressed d = mh.GetComponent<Dressed>();
            if (d == null) return "(not dressed)";
            var sb = new System.Text.StringBuilder();
            foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                if (d.keys.TryGetValue(slot, out string k))
                {
                    bool shown = mh.Worn.TryGetValue(slot, out SkinnedMeshRenderer r) && r != null && r.enabled;
                    sb.Append(slot).Append('=').Append(k).Append(shown ? "" : "(hidden)").Append(' ');
                }
            return sb.ToString().Trim();
        }

        // ------------------------------------------------------------------ weapon mounts

        /// <summary>The blade mount (right fist) and shield mount (left forearm) on a body, made on first use.</summary>
        public static (Transform blade, Transform shield) Mounts(ModularHuman mh, bool fem)
        {
            Transform blade = mh.Socket("hand_r", "Mount Blade"), shield = mh.Socket("lowerarm_l", "Mount Shield");
            if (blade != null) { blade.localPosition = fem ? BladePosF : BladePosM; blade.localRotation = fem ? BladeRotF : BladeRotM; }
            if (shield != null) { shield.localPosition = fem ? ShieldPosF : ShieldPosM; shield.localRotation = fem ? ShieldRotF : ShieldRotM; }
            return (blade, shield);
        }
    }
}
