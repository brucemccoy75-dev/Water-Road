using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// How a player's body looks, chosen at character creation and saved with the character (flag "look"):
    /// body type, hair style, hair colour, skin tone and, for a man, a beard. Encoded in five characters,
    /// "m3214" = male, hair 3, colour 2, skin 1, beard on. Characters made before there was a choice get one
    /// derived from their name (Default), which keeps the sex and skin tone the old bodies picked by the same hash.
    /// </summary>
    public struct HumanLook
    {
        public bool Female;
        public int Hair;        // 0 bald, 1..5 HairFiles
        public int HairColour;  // HairColours
        public int Skin;        // Skins
        public bool Beard;      // men only

        public static readonly string[] HairNames = { "Bald", "Buzzed", "Cropped", "Parted", "Long", "Buns" };
        /// <summary>The Quaternius hair meshes (Universal Base Characters, free tier) for each style.</summary>
        public static readonly string[] HairFiles = { null, "Hair_Buzzed", "Hair_BuzzedFemale", "Hair_SimpleParted", "Hair_Long", "Hair_Buns" };

        public static readonly string[] HairColourNames = { "Black", "Dark brown", "Brown", "Auburn", "Blond", "Grey" };
        public static readonly Color[] HairColours =
        {
            new Color32(0x26, 0x22, 0x20, 255), new Color32(0x3A, 0x28, 0x1C, 255), new Color32(0x5E, 0x40, 0x2A, 255),
            new Color32(0x7A, 0x3A, 0x20, 255), new Color32(0xC9, 0xA8, 0x6A, 255), new Color32(0x9A, 0x96, 0x90, 255),
        };

        /// <summary>Skin tones: the people's palette (the same five the old bodies used).</summary>
        public static readonly Color[] Skins =
        {
            new Color32(0xE0, 0xB8, 0x92, 255), new Color32(0xC0, 0x8A, 0x64, 255), new Color32(0xA0, 0x6E, 0x4A, 255),
            new Color32(0x86, 0x5A, 0x3C, 255), new Color32(0x6B, 0x4A, 0x32, 255),
        };

        public string HairFile => Hair > 0 && Hair < HairFiles.Length ? HairFiles[Hair] : null;

        public HumanLook Clean()
        {
            HumanLook l = this;
            l.Hair = Mathf.Clamp(l.Hair, 0, HairFiles.Length - 1);
            l.HairColour = Mathf.Clamp(l.HairColour, 0, HairColours.Length - 1);
            l.Skin = Mathf.Clamp(l.Skin, 0, Skins.Length - 1);
            if (l.Female) l.Beard = false;
            return l;
        }

        public string Encode()
        {
            HumanLook l = Clean();
            return $"{(l.Female ? 'f' : 'm')}{l.Hair}{l.HairColour}{l.Skin}{(l.Beard ? 1 : 0)}";
        }

        public override string ToString() => Encode();

        public static bool TryParse(string s, out HumanLook look)
        {
            look = default;
            if (string.IsNullOrEmpty(s) || s.Length != 5 || (s[0] != 'm' && s[0] != 'f')) return false;
            for (int i = 1; i < 5; i++) if (s[i] < '0' || s[i] > '9') return false;
            look = new HumanLook { Female = s[0] == 'f', Hair = s[1] - '0', HairColour = s[2] - '0', Skin = s[3] - '0', Beard = s[4] == '1' };
            HumanLook clean = look.Clean();
            bool ok = clean.Hair == look.Hair && clean.HairColour == look.HairColour && clean.Skin == look.Skin;
            look = clean;
            return ok;
        }

        /// <summary>A saved look, or the default for this seed (the character's name) when there is none.</summary>
        public static HumanLook From(string saved, string seed) => TryParse(saved, out HumanLook l) ? l : Default(seed);

        /// <summary>A look for someone who never chose one: sex and skin from the same hash the old bodies
        /// used (so nobody changes sex or colour), a style that suits the sex, a colour, a beard half the time.</summary>
        public static HumanLook Default(string seed)
        {
            uint h = PersonBody.Hash(seed ?? "");
            bool female = (h & 1) == 1;
            int[] styles = female ? new[] { 2, 4, 5, 3 } : new[] { 1, 3, 2, 1, 0 };
            return new HumanLook
            {
                Female = female,
                Skin = (int)((h >> 1) % (uint)Skins.Length),
                Hair = styles[(h >> 9) % (uint)styles.Length],
                HairColour = (int)((h >> 13) % (uint)HairColours.Length),
                Beard = !female && ((h >> 17) & 1) == 1,
            };
        }
    }
}
