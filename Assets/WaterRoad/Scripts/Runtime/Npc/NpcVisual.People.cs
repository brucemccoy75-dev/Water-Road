using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad
{
    /// <summary>
    /// Greg's people and the husks on the same modular people the players are (12-24): the clothes of their kind,
    /// what they really carry in their hands, and the players' own fighting. Without the body parts they stay
    /// blocked out (NpcVisual.Make).
    /// </summary>
    public sealed partial class NpcVisual
    {
        static readonly Color Sash = new Color32(0xA8, 0x32, 0x2A, 255), Leather = new Color32(0x3E, 0x2E, 0x24, 255), Soot = new Color32(0x2C, 0x2A, 0x2C, 255);

        bool MakePerson(EnemyDef d, Color c)
        {
            bool bandit = d.group == "raiders", husk = d.shape == EnemyShape.Husk;
            if (!bandit && !husk || NetworkBootstrap.IsHeadless || !HumanBodies.Available) return false;
            string seed = d.id == "greg" ? "greg" : d.id + ":" + npc.ObjectId;
            HumanLook look = HumanLook.Default(seed);
            if (d.id == "greg") look = new HumanLook { Hair = 3, HairColour = 5, Skin = 1, Beard = true };
            if (husk) { look.Hair = PersonBody.Hash(seed) % 3 == 0 ? 1 : 0; look.HairColour = 5; look.Beard = false; }
            person = PersonBody.Attach(body, seed, look.Encode());
            if (person == null || person.Human == null)
            {
                if (person != null) Destroy(person.gameObject);
                person = null;
                return false;
            }
            Live();
            HumanBodies.Dress(person.Human, look, husk ? Rags(c) : Kit(d, c, seed));
            if (husk) Hollow(look);
            ItemDef weapon = npc.CarriedWeapon, other = npc.CarriedShield;
            if (d.id == "greg" && weapon == null) weapon = GameData.Get().Item("g_spear");   // he built it, and he never puts it down
            if (d.backstab >= 1.5f && weapon != null && weapon.OneHanded && other == null) other = weapon;   // a Commander: a knife in each hand
            person.ThrowsIt = d.behaviour == Tactic.Ranged && weapon != null && !weapon.ranged;
            if (person.ThrowsIt) weapon = GameData.Get().Item("short_spear") ?? weapon;
            GearVisual.Arm(person, weapon, other);
            plateHeight = 2.2f * body.localScale.y;
            return true;
        }

        static HumanBodies.Piece Ranger(Color c, int tex = 1) => new HumanBodies.Piece { outfit = "Ranger", tex = tex, colour = c };
        static HumanBodies.Piece Plain(Color c, int tex = 1) => new HumanBodies.Piece { outfit = "Peasant", tex = tex, colour = c };

        /// <summary>Greg's people: their kind's colour, dark boots, and the red sash every one of them wears.</summary>
        static Dictionary<Slot, HumanBodies.Piece> Kit(EnemyDef d, Color c, string seed)
        {
            uint h = PersonBody.Hash(seed) >> 5;
            Color dark = Color.Lerp(c, Soot, 0.6f);
            var o = new Dictionary<Slot, HumanBodies.Piece>
            {
                [Slot.Torso] = Ranger(c), [Slot.Arms] = Plain(Color.Lerp(c, FogWhite, 0.25f)), [Slot.Legs] = Plain(dark),
                [Slot.Feet] = Ranger(Leather), [Slot.Belt] = Ranger(Sash),
            };
            if (d.id == "greg")
            {
                o[Slot.Arms] = Ranger(Leather); o[Slot.Shoulders] = Ranger(Soot); o[Slot.Bracers] = Ranger(new Color32(0x8C, 0x8A, 0x82, 255)); o[Slot.Legs] = Ranger(Leather);
            }
            else if (d.backstab >= 1.5f)
            {
                o[Slot.Hood] = Ranger(Soot); o[Slot.Arms] = Ranger(Soot); o[Slot.Shoulders] = Ranger(dark); o[Slot.Bracers] = Ranger(Leather); o[Slot.Kneepads] = Ranger(Leather);
            }
            else
            {
                if (h % 2 == 0) o[Slot.Hood] = Ranger(new Color32(0x3A, 0x3F, 0x46, 255));
                if (h % 3 == 0) o[Slot.Bracers] = Ranger(Leather);
            }
            return o;
        }

        static Dictionary<Slot, HumanBodies.Piece> Rags(Color c)
        {
            Color worn = Color.Lerp(c, new Color32(0x5A, 0x52, 0x48, 255), 0.55f);
            return new Dictionary<Slot, HumanBodies.Piece> { [Slot.Torso] = Plain(worn, 2), [Slot.Arms] = Plain(worn, 2), [Slot.Legs] = Plain(Color.Lerp(worn, Soot, 0.4f), 2), [Slot.Feet] = Plain(Leather, 2) };
        }

        /// <summary>A person who woke wrong: skin gone grey, a stoop, and cold eyes.</summary>
        void Hollow(HumanLook look)
        {
            ModularHuman mh = person.Human;
            HumanCatalog cat = HumanCatalog.Get();
            string sex = look.Female ? "F" : "M";
            Material skin = RebornWear.Skin(cat, look.Female, new Color32(0x98, 0xA0, 0x9C, 255), 0.9f, 0f);
            RebornWear.Put(mh, Slot.Head, cat.Find(sex + "/Head"), skin);
            if (mh.Worn.ContainsKey(Slot.Hands)) RebornWear.Put(mh, Slot.Hands, cat.Find(sex + "/Hands"), skin);   // (some sleeves bring their own)
            RebornWear.Put(mh, Slot.Eyes, cat.Find(sex + "/Eyes"), RebornWear.Cached("husk eye", () =>
            {
                Material m = World.Look.Make(new Color(0.01f, 0.06f, 0.06f), 0f, World.Look.Kind.Person);
                m.SetFloat("_RimStrength", 0f);
                m.SetColor("_EmissionColor", new Color(0.25f, 1.9f, 1.8f));
                return m;
            }));
            person.Hunch = 24f;
        }
    }
}
