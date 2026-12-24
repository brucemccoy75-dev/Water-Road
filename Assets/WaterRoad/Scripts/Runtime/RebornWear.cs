using System.Collections.Generic;
using UnityEngine;
using WaterRoad.Data;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad
{
    /// <summary>
    /// The Reborn's clothes (Bruce 12-23), worn over the same modular people the players are: a robe, deep hood
    /// and purple cord (acolytes, adepts, the surgeons), a one-piece iron face and breastplate (wardens, the
    /// Keeper), a grey body bound in rope (the rare penitent), and a torn gown with a ring of iron behind the head
    /// (Ezra on her feet). Every one of them has the lit red eyes.
    ///
    /// The shapes are Resources/Reborn/*.bytes, written by Art/Blender/reborn_wear.py in the game's own rest pose
    /// and bone names, so the bind poses are taken from the body's own torso piece. An EnemyDef asks for a suit
    /// with model = "suit_robe", "suit_iron" or "suit_bound". Client only.
    /// </summary>
    public static class RebornWear
    {
        public const string Prefix = "suit_";

        static readonly Color Purple = new Color32(0x4A, 0x2A, 0x5C, 255), Lilac = new Color32(0x5C, 0x30, 0x82, 255), Deep = new Color32(0x2A, 0x18, 0x34, 255);
        static readonly Color Dim = new Color32(0x2B, 0x26, 0x30, 255), Iron = new Color32(0x5B, 0x54, 0x5F, 255), Cord = new Color32(0x7B, 0x3F, 0xA6, 255);
        static readonly Color HotCord = new Color32(0x9A, 0x2B, 0xFF, 255), Ember = new Color32(0xE0, 0x40, 0x2A, 255);
        static readonly Color Ashen = new Color32(0xA3, 0x92, 0x9C, 255), Pale = new Color32(0x8F, 0x7E, 0x8A, 255), White = new Color32(0xD9, 0xD2, 0xE4, 255);

        // ------------------------------------------------------------------ the shapes

        sealed class Shape
        {
            public string[] bones, stuffs;
            public Mesh[] levels;
        }

        static readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        /// <summary>Read a shape (the layout is in reborn_wear.py's write). `held`: a hand weapon, turned to stand
        /// along +Y; otherwise clothes, given the bind poses of `torso`.</summary>
        static Shape Load(string name, HumanCatalog.Part torso, bool held)
        {
            if (shapes.TryGetValue(name, out Shape s)) return s;
            shapes[name] = null;
            var file = Resources.Load<TextAsset>("Reborn/" + name);
            if (file == null) { Debug.LogWarning($"[WaterRoad] no Resources/Reborn/{name}"); return null; }
            using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes));
            if (r.ReadUInt32() != 0x31575257u) { Debug.LogWarning($"[WaterRoad] Reborn/{name} is not a shape file"); return null; }   // "WRW1"
            int nb = r.ReadByte(), ns = r.ReadByte();
            string Name() => System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            s = new Shape { bones = new string[nb], stuffs = new string[ns] };
            for (int i = 0; i < nb; i++) s.bones[i] = Name();
            for (int i = 0; i < ns; i++) s.stuffs[i] = Name();
            Matrix4x4[] bind = null;
            if (!held)
            {
                Matrix4x4[] all = torso.levels[0].bindposes;
                bind = new Matrix4x4[nb];
                for (int i = 0; i < nb; i++)
                {
                    int k = System.Array.IndexOf(torso.bones, s.bones[i]);
                    if (k < 0 || k >= all.Length) { Debug.LogWarning($"[WaterRoad] Reborn/{name}: no bone {s.bones[i]}"); return null; }
                    bind[i] = all[k];
                }
            }
            s.levels = new Mesh[r.ReadByte()];
            for (int l = 0; l < s.levels.Length; l++)
            {
                int n = r.ReadUInt16();
                var v = new Vector3[n]; var no = new Vector3[n]; var uv = new Vector2[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized;
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    byte[] b = r.ReadBytes(8);
                    float sum = Mathf.Max(1, b[4] + b[5] + b[6] + b[7]);
                    w[i] = new BoneWeight
                    {
                        boneIndex0 = b[0], boneIndex1 = b[1], boneIndex2 = b[2], boneIndex3 = b[3],
                        weight0 = b[4] / sum, weight1 = b[5] / sum, weight2 = b[6] / sum, weight3 = b[7] / sum,
                    };
                    if (held) { v[i] = new Vector3(v[i].x, v[i].z, v[i].y); no[i] = new Vector3(no[i].x, no[i].z, no[i].y); }
                }
                var m = new Mesh { name = $"Reborn {name}{(l > 0 ? "@" + l : "")}", vertices = v, normals = no, uv = uv, subMeshCount = ns };
                for (int k = 0; k < ns; k++)
                {
                    var t = new int[r.ReadInt32()];
                    for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16();
                    if (held) for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                    m.SetTriangles(t, k);
                }
                if (!held) { m.boneWeights = w; m.bindposes = bind; }
                m.RecalculateBounds();
                s.levels[l] = m;
            }
            return shapes[name] = s;
        }

        // ------------------------------------------------------------------ the stuffs

        static Texture2D weave, twist;

        /// <summary>Across: a fine weave. Up: how open the spot is, dark in the folds to light.</summary>
        static Texture2D Weave()
        {
            if (weave != null) return weave;
            const int n = 64;
            weave = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Reborn weave", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            var rng = new System.Random(12);
            for (int x = 0; x < n; x++)
            {
                float thread = 0.95f + 0.05f * (float)rng.NextDouble();
                for (int y = 0; y < n; y++)
                {
                    byte b = (byte)(255f * Mathf.Lerp(0.52f, 1f, y / (n - 1f)) * thread);
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            }
            weave.SetPixels32(px);
            weave.Apply(true, true);
            return weave;
        }

        /// <summary>Three strands laid round each other: u round the rope, v along it.</summary>
        static Texture2D Twist()
        {
            if (twist != null) return twist;
            const int n = 64;
            twist = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Reborn rope", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float k = Mathf.PingPong(3f * (x + y) / n, 0.5f) * 2f;
                    byte b = (byte)(255f * Mathf.Lerp(0.5f, 1f, Mathf.Sqrt(k)));
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            twist.SetPixels32(px);
            twist.Apply(true, true);
            return twist;
        }

        internal static Material Cached(string key, System.Func<Material> make)
        {
            if (mats.TryGetValue(key, out Material m) && m != null) return m;
            m = make();
            m.name = "Reborn " + key;
            return mats[key] = m;
        }

        /// <summary>Cloth, cord or iron in a colour. Cloth shows both its sides.</summary>
        static Material Stuff(string stuff, Color c) => Cached(stuff + ColorUtility.ToHtmlStringRGB(c), () =>
        {
            bool cord = stuff == "cord" || stuff == "hot", iron = stuff == "iron";
            Material m = World.Look.Make(c, iron ? 0.5f : 0.05f, World.Look.Kind.Person);
            m.SetTexture("_BaseMap", cord ? Twist() : Weave());
            if (!cord && !iron) { m.SetFloat("_Cull", 0f); m.SetFloat("_Grime", 0.5f); }
            if (stuff == "hot") m.SetColor("_EmissionColor", c.linear * 0.55f);
            return m;
        });

        /// <summary>The welds and cracks: the eyes' red, lower.</summary>
        static Material Seam() => Cached("seam", () =>
        {
            Material m = World.Look.Make(Ember, 0.3f, World.Look.Kind.Person);
            m.SetColor("_EmissionColor", new Color(1.5f, 0.09f, 0.03f));
            return m;
        });

        /// <summary>Their eyes, and an adept's coal. Nearly pure red: the old ember orange at this strength
        /// tonemaps to white on a lit almond this size (12-23).</summary>
        internal static Material Eye(float bright = 2.6f) => Cached("eye" + bright, () =>
        {
            Material m = World.Look.Make(new Color(0.12f, 0.005f, 0.004f), 0f, World.Look.Kind.Person);
            m.SetFloat("_RimStrength", 0f);
            m.SetColor("_EmissionColor", new Color(bright, bright * 0.02f, bright * 0.008f));
            return m;
        });

        /// <summary>Skin: in the shadow of a hood, with a little of the eyes' red on it, or the colour of the dead.</summary>
        internal static Material Skin(HumanCatalog cat, bool female, Color? dye, float shadow, float glow)
        {
            Material own = female ? cat.skinFemale : cat.skinMale;
            string key = $"skin {(female ? "f" : "m")} {(dye.HasValue ? ColorUtility.ToHtmlStringRGB(dye.Value) : "")} {shadow} {glow}";
            return Cached(key, () =>
            {
                var m = new Material(own);
                if (dye.HasValue)
                {
                    Color mean = cat.skinMean.linear, d = dye.Value;
                    m.SetFloat("_DyeMid", 0.2126f * mean.r + 0.7152f * mean.g + 0.0722f * mean.b);
                    d.a = 1f;
                    m.SetColor("_Dye", d);
                }
                m.SetColor("_BaseColor", new Color(shadow, shadow, shadow, 1f));
                if (glow > 0f) m.SetColor("_EmissionColor", new Color(glow, glow * 0.09f, glow * 0.04f));
                return m;
            });
        }

        // ------------------------------------------------------------------ dressing

        static HumanBodies.Piece Dyed(int tex, Color c) => new HumanBodies.Piece { outfit = "Ranger", tex = tex, colour = c };

        /// <summary>The suit an enemy wears ("robe", "iron", "bound"), or null.</summary>
        public static string SuitOf(EnemyDef d) =>
            d != null && d.model != null && d.model.StartsWith(Prefix) ? d.model.Substring(Prefix.Length) : null;

        /// <summary>A body in this suit under `parent`, or null when the people or the shapes are not here (the
        /// caller then blocks one out as before). The seed picks the person; `cloth` is the def's colour.</summary>
        public static PersonBody Make(Transform parent, string suit, Color cloth, string seed)
        {
            if (NetworkBootstrap.IsHeadless || !HumanBodies.Available) return null;
            HumanCatalog cat = HumanCatalog.Get();
            bool black = false;
            HumanLook look = HumanLook.Default(seed);
            look.Female = suit == "risen" || suit == "robe" && look.Female;
            look.Hair = suit == "risen" ? 4 : 0;   // long and white, or nothing under a hood
            look.Beard = false;
            string sex = look.Female ? "F" : "M";
            HumanCatalog.Part torso = cat.Find(sex + "/Ranger/Torso");
            if (suit == "death") { suit = "robe"; black = true; }   // the undertaker: the robe, all black, and no face
            Shape shape = torso != null ? Load(suit + (look.Female ? "_f" : "_m"), torso, false) : null;
            if (shape == null) return null;
            PersonBody person = PersonBody.Attach(parent, seed, look.Encode());
            ModularHuman mh = person != null ? person.Human : null;
            if (mh == null) { if (person != null) Object.Destroy(person.gameObject); return null; }

            // Room for the cloth: what it puts away hangs outside the skirt and the mantle.
            if (suit != "bound") person.Clear(0.08f, 0.09f);

            // What shows of the ordinary clothes under it.
            var under = new Dictionary<Slot, HumanBodies.Piece>();
            Color mantle = Lilac, main = Purple;
            switch (suit)
            {
                case "robe":
                    // The def's own purple, a shade down, so an acolyte and an adept are told apart at a distance.
                    main = Color.Lerp(cloth, Purple, 0.6f); mantle = Color.Lerp(cloth, Lilac, 0.5f);
                    if (black) { main = cloth; mantle = Color.Lerp(cloth, Color.black, 0.4f); }
                    under[Slot.Torso] = Dyed(1, main);
                    under[Slot.Feet] = Dyed(1, Dim);
                    break;
                case "iron":
                    mantle = Color.Lerp(cloth, Purple, 0.7f);
                    under[Slot.Torso] = Dyed(1, Deep);
                    under[Slot.Arms] = Dyed(1, Dim);
                    under[Slot.Bracers] = Dyed(1, Iron);
                    under[Slot.Legs] = Dyed(1, Dim);
                    under[Slot.Kneepads] = Dyed(1, Iron);
                    under[Slot.Feet] = Dyed(1, Iron);
                    break;
                case "bound":
                    under[Slot.Legs] = new HumanBodies.Piece { outfit = "Peasant", tex = 1, colour = Dim };
                    under[Slot.Feet] = new HumanBodies.Piece { outfit = "Peasant", tex = 1, colour = Dim };
                    break;
                case "risen":
                    under[Slot.Torso] = Dyed(1, Lilac);
                    break;
            }
            HumanBodies.Dress(mh, look, under);

            // The body itself: a face in the shade of the hood, or the grey of someone the rope has had a while.
            bool dead = suit == "bound" || suit == "risen";
            Color? grey = suit == "bound" ? Ashen : suit == "risen" ? Pale : (Color?)null;
            float tone = 1f - 0.12f * look.Skin;
            // Under the hill the picture is exposed for the dark and Ezra stands in her own light: her eyes and her
            // skin both come down, or the one is lost in the other.
            Material eye = Eye(black ? 0f : suit == "risen" ? 1.1f : 2.6f);
            Material hand = Skin(cat, look.Female, grey, dead ? 1f : 0.85f * tone, 0f);
            Material face = dead ? hand : black ? Skin(cat, look.Female, null, 0.015f, 0f) : Skin(cat, look.Female, null, 0.36f * tone, 0.035f);
            Put(mh, Slot.Head, cat.Find(sex + "/Head"), face);
            if (suit != "iron") Put(mh, Slot.Hands, cat.Find(sex + "/Hands"), hand);
            Put(mh, Slot.Eyes, cat.Find(sex + "/Eyes"), eye);
            if (suit == "bound") mh.Unequip(Slot.Brows);
            if (suit == "risen")
            {
                Color hair = HumanBodies.TintFor(White, cat.hairMean);
                mh.Tint(Slot.Hair, hair);
                mh.Tint(Slot.Brows, hair);
            }

            var stuffs = new Material[shape.stuffs.Length];
            for (int i = 0; i < stuffs.Length; i++)
                stuffs[i] = shape.stuffs[i] switch
                {
                    "cloth" => Stuff("cloth", main),
                    "mantle" => Stuff("cloth", mantle),
                    "dark" => Stuff("cloth", Deep),
                    "cord" => Stuff("cord", black ? Dim : Cord),
                    "hot" => Stuff("hot", HotCord),
                    "iron" => Stuff("iron", Iron),
                    "skin" => hand,
                    "seam" => Seam(),
                    _ => eye,   // "eye"
                };
            mh.EquipLevels(Slot.Wear, shape.levels, shape.bones, stuffs);
            return person;
        }

        internal static void Put(ModularHuman mh, Slot slot, HumanCatalog.Part part, Material mat)
        {
            if (part == null) return;
            mh.EquipLevels(slot, part.levels, part.bones, new[] { mat });
            mh.Tint(slot, mat.GetColor("_BaseColor"), mat.HasProperty("_Dye") ? mat.GetColor("_Dye") : Color.clear);   // over what the base clothes left on the slot
        }

        // ------------------------------------------------------------------ what they fight with

        /// <summary>The iron cleaver or knife under the holder (blade along +Y, grip at the holder), or null: not one of those.</summary>
        public static GameObject Hand(ItemDef item, Transform holder)
        {
            string name = item == null ? null : item.id == "iron_cleaver" ? "cleaver" : item.id == "iron_knife" ? "knife" : null;
            Shape s = name != null ? Load(name, null, true) : null;
            if (s == null) return null;
            var go = new GameObject("Model Short", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(holder, false);
            go.GetComponent<MeshFilter>().sharedMesh = s.levels[0];
            var ms = new Material[s.stuffs.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = s.stuffs[i] == "iron" ? Stuff("iron", Iron) : s.stuffs[i] == "seam" ? Seam() : Stuff("cloth", Purple);
            go.GetComponent<MeshRenderer>().sharedMaterials = ms;
            return go;
        }
    }
}
