using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The rooms inside the Reborn house (Bruce 12-23): the shells and furniture from Art/Blender/house.py, set where
    /// DungeonLayout has the floors, with what you bump into, the lamps, the pictures, the stairs, who lives in which
    /// room and the odd things: the piano, the closet, the two nurseries, the still room and the boards over the water.
    ///
    /// The way through: front door, the hall's stairs, the gallery, sickroom, bath, back stair, the top floor from the
    /// second nursery to the clock room (its warden has the hearth key), down the hatch into the chapel, back through
    /// the hunt and music rooms to the drawing room's hearth, and under the house to Ezra. The well is the way out.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string HouseFbx = "Assets/WaterRoad/Art/House.fbx";

        static void HouseMaterials()
        {
            void Pattern(string name, int kind, float size, float smooth = -1f)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                if (m == null || !m.HasProperty("_Pattern")) return;
                m.SetFloat("_Pattern", kind); m.SetFloat("_PatternSize", size);
                if (smooth >= 0f) m.SetFloat("_Smoothness", smooth);
                EditorUtility.SetDirty(m);
            }
            Pattern("House Stone", 1, 0.55f); Pattern("House Flags", 1, 1.1f, 0.3f); Pattern("House Boards", 4, 0.24f, 0.32f);
            void Glow(string name, Color c)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat");
                if (m == null) return;
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); EditorUtility.SetDirty(m);
            }
            Glow("House Moon", new Color(0.16f, 0.2f, 0.5f) * 1.2f);
            Glow("House Flame", new Color(1f, 0.42f, 0.12f) * 4f);
            Glow("House Vat", new Color(0.55f, 0.03f, 0.08f) * 1.6f);
        }

        /// <summary>The still water: dark, and clear enough to show what hangs under it.</summary>
        static Material StillWater()
        {
            var m = Asset($"{Dir}/HouseWater.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));   // not under Materials: the palette pass would make it opaque
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.02f, 0.05f, 0.07f, 0.5f)); m.SetFloat("_Smoothness", 0.96f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static readonly Dictionary<string, Color> LampColours = new Dictionary<string, Color>
        {
            ["warm"] = new Color(1f, 0.76f, 0.52f), ["fire"] = new Color(1f, 0.48f, 0.2f), ["moon"] = new Color(0.52f, 0.6f, 1f),
            ["red"] = new Color(0.95f, 0.2f, 0.26f), ["cyan"] = new Color(0.4f, 0.92f, 1f),
        };

        static void BuildHouse(Transform root)
        {
            HouseMaterials();
            // Modelled in place, like the estate. If the importer ever faces it the other way, turn it all.
            Mesh probe = ArtMesh(HouseFbx, "House_Room_hall");
            if (probe == null) { Debug.LogWarning("[WaterRoad] no " + HouseFbx + ": run Art/Blender/house.py. The house has no inside."); return; }
            float turn = probe.bounds.center.x > 0f ? 180f : 0f;
            if (turn > 0f) Debug.LogWarning("[WaterRoad] the house's art came in turned round: turning it back");

            GameObject Piece(string mesh, Transform parent, Vector3 at, float yaw = 0f, bool still = true)
            {
                var go = ArtPiece(HouseFbx, "House_" + mesh, parent);
                if (go == null) return null;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw + turn, 0f));
                go.isStatic = still;
                // The stylized shader reads each object's own origin for its base shading; batching would bake it away.
                if (still) GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
                return go;
            }

            var floors = new Transform[DungeonLayout.Floors.Length];
            foreach (DungeonLayout.Floor f in DungeonLayout.Floors)
            {
                var fr = new GameObject(Cap(f.name)).transform;
                fr.SetParent(root, false);
                floors[f.index] = fr;
                var rooms = new GameObject("Rooms").transform; rooms.SetParent(fr, false);
                var blocks = new GameObject("Blocks").transform; blocks.SetParent(fr, false);
                var lights = new GameObject("Lights", typeof(HouseLights)).transform; lights.SetParent(fr, false);
                var pictures = new GameObject("Pictures").transform; pictures.SetParent(fr, false);

                foreach (HouseLayout.Room r in HouseLayout.Rooms)
                {
                    if (r.floor != f.index) continue;
                    GameObject shell = Piece("Room_" + r.id, rooms, f.zero);
                    if (shell != null) shell.AddComponent<MeshCollider>().sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh;
                    GameObject things = ArtMesh(HouseFbx, "House_Things_" + r.id) != null ? Piece("Things_" + r.id, rooms, f.zero) : null;
                    // The still water's shores, bed and steps are among its things: they are the only ground it has.
                    if (things != null && r.id == "water") things.AddComponent<MeshCollider>().sharedMesh = things.GetComponent<MeshFilter>().sharedMesh;
                }
                foreach (HouseLayout.Block b in HouseLayout.Blocks)
                {
                    if (b.floor != f.index) continue;
                    GameObject go = Solid(blocks, "Block", f.World((b.x0 + b.x1) / 2f, (b.y0 + b.y1) / 2f, b.z + b.height / 2f), new Vector3(b.x1 - b.x0, b.height, b.y1 - b.y0));
                    // Tables, beds and benches: the box keeps feet out, and shots go over it.
                    if (b.seePast || b.height < 1.3f) go.AddComponent<WaterRoad.Combat.SightThrough>();
                }
                foreach (HouseLayout.Lamp l in HouseLayout.Lamps)
                    if (l.floor == f.index) PointLight(lights, f.World(l.x, l.y, l.z), LampColours[l.colour], l.range, l.intensity, l.flicker);
                foreach (HouseLayout.Picture p in HouseLayout.Pictures)
                {
                    if (p.floor != f.index) continue;
                    Vector3 n = new Vector3(-p.nx, 0f, p.ny);
                    Block("Portrait " + p.face, pictures, f.World(p.x, p.y, p.z) + n * 0.035f, new Vector3(p.w, p.h, 1f), Portrait(p.face, p.w / p.h),
                        Quaternion.LookRotation(-n).eulerAngles.y, PrimitiveType.Quad);
                }
            }

            HouseStairs(floors);
            HouseOddities(floors, Piece);
            HouseSpawners(floors);
            HouseMarkers(floors);
            Debug.Log($"[WaterRoad] house built: {HouseLayout.Rooms.Length} rooms, {HouseLayout.Blocks.Length} blocks, {HouseLayout.Lamps.Length} lamps, {HouseLayout.Pictures.Length} portraits");
        }

        /// <summary>A face plate as an old painting: browned, and cut to the frame's shape.</summary>
        static Material Portrait(string face, float aspect)
        {
            Material m = Textured("House Portrait " + face, new Color(0.78f, 0.66f, 0.5f), 0.45f, $"{Root}/Resources/Icons/Faces/{face}.png");
            if (m.HasProperty("_BaseMap"))
            {
                m.SetTextureScale("_BaseMap", new Vector2(Mathf.Min(1f, aspect), 1f));
                m.SetTextureOffset("_BaseMap", new Vector2((1f - Mathf.Min(1f, aspect)) / 2f, 0f));
            }
            if (m.HasProperty("_GradeDark")) m.SetFloat("_GradeDark", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- Stairs, and the other ways between floors ----

        static void HouseStairs(Transform[] floors)
        {
            void Way(string id, string place, string to, string prompt, float range = 3.2f)
            {
                var go = new GameObject("Stairs " + id);
                go.transform.SetParent(floors[FloorOf(place)], false);
                go.transform.position = DungeonLayout.Spot(place);
                var st = go.AddComponent<DungeonStairs>();
                st.id = id; st.to = to; st.prompt = prompt; st.range = range;
            }
            void Land(string id, string place, string name)
            {
                Vector3 at = DungeonLayout.Spot(place, out float yaw);
                Marker(floors[FloorOf(place)], id, name, at, yaw, 3f);
            }
            Land(DungeonLayout.Landing(DungeonLayout.Ground), "entry", "the entrance hall");
            Land(DungeonLayout.Landing(DungeonLayout.Upper), "foot_upper", "the portrait gallery");
            Land(DungeonLayout.Landing(DungeonLayout.Top), "foot_top", "the head of the back stair");
            Land(DungeonLayout.Landing(DungeonLayout.Under), "foot_under", "the foot of the hidden stair");
            Land(DungeonLayout.FootHall, "foot_hall", "the foot of the stairs");
            Land(DungeonLayout.FootBack, "foot_back", "the foot of the back stair");
            Land(DungeonLayout.FromHatch, "from_hatch", "the chapel floor");
            Land(DungeonLayout.FromHearth, "from_hearth", "the hearth");

            Way("front", "front", DungeonLayout.HillLanding, "Go out into the court");
            Way("up_hall", "stair_hall", DungeonLayout.Landing(DungeonLayout.Upper), "Go up the stairs");
            Way("down_gallery", "stair_upper", DungeonLayout.FootHall, "Go down to the hall");
            Way("up_back", "stair_back", DungeonLayout.Landing(DungeonLayout.Top), "Go up the back stair");
            Way("down_back", "stair_top", DungeonLayout.FootBack, "Go down the back stair");
            Way("hatch", "hatch", DungeonLayout.FromHatch, "Drop through the hatch", 2.6f);
            Way("hearth", "hearth", DungeonLayout.Landing(DungeonLayout.Under), "Look behind the fire", 3.6f);
            Way("up_hearth", "stair_under", DungeonLayout.FromHearth, "Climb up behind the hearth");
            Way("well", "well_up", DungeonLayout.HillLanding, "Climb the well");
        }

        static int FloorOf(string place)
        {
            foreach (HouseLayout.Place p in HouseLayout.Places) if (p.name == place) return p.floor;
            Debug.LogWarning("[WaterRoad] the house has no place " + place);
            return 0;
        }

        // ---- The odd things ----

        static void HouseOddities(Transform[] floors, System.Func<string, Transform, Vector3, float, bool, GameObject> piece)
        {
            Transform G = floors[DungeonLayout.Ground], U = floors[DungeonLayout.Upper], T = floors[DungeonLayout.Top], B = floors[DungeonLayout.Under];
            HouseThing Thing(Transform parent, string id, string prompt, Vector3 at, float range = 3f)
            {
                var go = new GameObject("House " + id);
                go.transform.SetParent(parent, false);
                go.transform.position = at;
                var h = go.AddComponent<HouseThing>();
                h.id = id; h.prompt = prompt; h.range = range;
                return h;
            }

            // The dining table, laid for one more than are coming: your name is on the card.
            Vector3 card = DungeonLayout.Spot("card", out float cardYaw);
            piece("Card", G, card, cardYaw, true);
            var tgo = new GameObject("Card Name", typeof(TextMesh));
            tgo.transform.SetParent(G, false);
            Quaternion facing = Quaternion.Euler(0f, cardYaw, 0f);
            foreach (float side in new[] { 1f })
                tgo.transform.SetPositionAndRotation(card + facing * new Vector3(0f, 0.065f, -0.032f * side) + Vector3.up * 0.005f, facing * Quaternion.Euler(20f, 0f, 0f));
            var tm = tgo.GetComponent<TextMesh>();
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 44; tm.characterSize = 0.05f;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.color = new Color32(0x3A, 0x18, 0x22, 255);
            tgo.transform.localScale = Vector3.one * 0.13f;
            tgo.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tgo.AddComponent<NamedStone>().text = tm;
            Thing(G, "card", "Read the place card", card, 2.6f);

            var piano = new GameObject("House Piano", typeof(HousePiano));
            piano.transform.SetParent(G, false);
            piano.transform.position = DungeonLayout.Spot("piano") + Vector3.up;

            // The fireplace's back, and the stair behind it (HouseStairs "hearth").
            Vector3 hearth = DungeonLayout.Spot("hearth", out float hearthYaw);
            GameObject back = piece("Hearth_Back", G, hearth - Quaternion.Euler(0f, hearthYaw, 0f) * Vector3.forward * 0.15f, hearthYaw, false);
            if (back != null) back.AddComponent<HouseHearth>().leaf = back.transform;

            foreach (HouseLayout.Door d in HouseLayout.Doors)
                if (d.kind == "closet")
                {
                    Vector3 at = DungeonLayout.Floors[d.floor].World(d.at + new Vector2(0f, -0.8f), 1.2f);
                    Thing(U, "closet", "Try the closet door", at, 3f).gameObject.AddComponent<HouseKnock>();
                }

            // The two nurseries: the same three toys, standing where you last put them, a floor apart.
            foreach (bool up in new[] { false, true })
            {
                HouseLayout.Room r = HouseLayout.Find(up ? "nursery2" : "nursery");
                Vector3 Spot(float x, float y) => DungeonLayout.Floors[r.floor].World(r.Middle + new Vector2(up ? -x : x, y));
                void Toy(string toy, string mesh, params Vector3[] spots)
                {
                    GameObject go = piece(mesh, up ? T : U, spots[0], 25f, false);
                    if (go == null) return;
                    var t = go.AddComponent<HouseToy>();
                    t.toy = toy; t.upstairs = up; t.spots = spots;
                }
                Toy("ball", "Toy_Ball", Spot(0.2f, 1.3f), Spot(3.4f, -1.2f), Spot(-4.6f, 3.8f));
                Toy("horse", "Toy_Horse", Spot(-1.7f, 1.0f), Spot(2.6f, 3.4f), Spot(-5.4f, -2.4f));
                Toy("doll", "Toy_Doll", Spot(2.1f, -2.0f), Spot(-4.8f, 0.7f), Spot(1.0f, 5.0f));
            }

            // The still room.
            {
                HouseLayout.Room r = HouseLayout.Find("still");
                var hang = new GameObject("House Still", typeof(HouseStill)).transform;
                hang.SetParent(T, false);
                hang.position = DungeonLayout.Spot("still");
                var rng = new System.Random(Seed + 77);
                string[] kinds = { "Hang_Cup", "Hang_Chair", "Hang_Book", "Hang_Vase", "Hang_Book", "Hang_Lamp", "Hang_Cup", "Hang_Book" };
                float N(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
                for (int i = 0; i < 34; i++)
                {
                    // Head height and over, but for the few you walk round.
                    Vector2 m = r.At(N(0.1f, 0.9f), N(0.08f, 0.92f));
                    GameObject go = piece(kinds[i % kinds.Length], hang, DungeonLayout.Floors[r.floor].World(m, i % 6 == 0 ? N(1.1f, 1.7f) : N(2.1f, 4.4f)), 0f, false);
                    if (go != null) go.transform.rotation = Quaternion.Euler(N(-50f, 50f), N(0f, 360f), N(-50f, 50f));
                }
                GameObject table = piece("Hang_Table", hang, DungeonLayout.Floors[r.floor].World(r.At(0.5f, 0.45f), 3.1f), 0f, false);
                if (table != null) table.transform.rotation = Quaternion.Euler(24f, 40f, 12f);
            }

            WordDoor(B, piece);
            Boards(B, piece);
        }

        /// <summary>The iron door on the neck: no handle, no keyhole. It listens.</summary>
        static void WordDoor(Transform under, System.Func<string, Transform, Vector3, float, bool, GameObject> piece)
        {
            Vector3 at = DungeonLayout.Spot("word_door"), outside = DungeonLayout.Spot("word_out", out float outYaw), inside = DungeonLayout.Spot("word_in", out float inYaw);
            piece("Word_Door", under, at, 90f, true);
            Solid(under, "Word Door", at + Vector3.up * 1.7f, new Vector3(0.5f, 3.4f, 3.4f));
            Vector3 dir = (outside - at).normalized;
            Talker(under, DungeonLayout.LabDoor, at + dir * 1.1f, outYaw);
            Talker(under, DungeonLayout.LabDoorInside, at - dir * 1.1f, inYaw);
            Marker(under, DungeonLayout.LabOutside, "the iron door", outside, outYaw, 3f);
            Marker(under, DungeonLayout.LabInside, "the far side of the iron door", inside, inYaw, 3f);
        }

        /// <summary>The still water: boards from one shore to the other. The ones that hold have a reflection. The
        /// others are only drawn, and you go through them.</summary>
        static void Boards(Transform under, System.Func<string, Transform, Vector3, float, bool, GameObject> piece)
        {
            DungeonLayout.Floor f = DungeonLayout.Floors[DungeonLayout.Under];
            HouseLayout.Room r = HouseLayout.Find("water");
            var root = new GameObject("Still Water").transform;
            root.SetParent(under, false);
            Vector3 mid = f.World(r.Middle, HouseLayout.StillWater);
            Block("Water", root, mid, new Vector3(r.x1 - r.x0, r.y1 - r.y0, 1f), StillWater(), 0f, PrimitiveType.Quad, new Vector3(90f, 0f, 0f));
            foreach (HouseLayout.Board b in HouseLayout.Boards)
            {
                Vector3 at = f.World(b.x, b.y, 0f);
                piece("Board", root, at, 0f, true);
                if (!b.holds) continue;
                GameObject ghost = piece("Board", root, at + Vector3.up * (2f * HouseLayout.StillWater), 0f, true);
                if (ghost != null) ghost.transform.localScale = new Vector3(1f, -1f, 1f);
                Solid(root, "Board", at + Vector3.down * 0.1f, new Vector3(HouseLayout.BoardSize, 0.2f, HouseLayout.BoardSize), 0f, true);
            }
            foreach (Collider c in root.Find("Water").GetComponents<Collider>()) Object.DestroyImmediate(c);
        }

        // ---- Who lives where ----

        /// <summary>One or two to a room and never the next room's too (Bruce 12-13: no crowd control yet, so about two on
        /// you at once): walls between them, and none of them social enough to call through a door. The hall, the
        /// cloakroom, both nurseries, the still water and its shores are empty.</summary>
        static void HouseSpawners(Transform[] floors)
        {
            var roots = new Transform[floors.Length];
            for (int i = 0; i < floors.Length; i++) { roots[i] = new GameObject("Spawners").transform; roots[i].SetParent(floors[i], false); }
            NpcSpawner Post(string room, float u, float v, string name, string enemy, int minL, int maxL, int count = 1, float radius = 1.2f, string camp = null, string named = null, float respawn = 600f)
            {
                var go = new GameObject(name);
                go.transform.SetParent(roots[HouseLayout.Find(room).floor], false);
                go.transform.position = DungeonLayout.In(room, u, v) + Vector3.up * 0.2f;
                var s = go.AddComponent<NpcSpawner>();
                s.enemyId = enemy; s.minLevel = minL; s.maxLevel = maxL; s.count = count; s.radius = radius;
                s.linkedCamp = camp != null; s.campId = camp; s.nameOverride = named; s.respawnSeconds = respawn;
                return s;
            }

            // The ground floor, 4-5.
            Post("dining", 0.2f, 0.3f, "Footman", "reborn_acolyte", 4, 4, 1, 1f, "h_dining");
            Post("dining", 0.82f, 0.75f, "Second Footman", "reborn_acolyte", 4, 5, 1, 1f, "h_dining");
            Post("kitchen", 0.62f, 0.75f, "Cook", "reborn_surgeon", 5, 5);
            Post("larder", 0.35f, 0.4f, "Larder Dead", "bone_minion", 4, 5, 2, 2f, "h_larder");
            Post("servants", 0.25f, 0.5f, "Butler's Shade", "pale_shade", 5, 5);
            Post("servants", 0.8f, 0.9f, "Hall Rat", "cellar_rat", 4, 4);
            Post("chapel", 0.35f, 0.35f, "Chapel Acolyte", "reborn_acolyte", 5, 5, 1, 1f, "h_chapel");
            Post("chapel", 0.62f, 0.62f, "Chapel Adept", "reborn_adept", 5, 5, 1, 1f, "h_chapel");
            Rare(roots[0], "Chapel Acolyte", 0.25f);
            Post("hunt", 0.35f, 0.65f, "Hunt Guard", "bone_guard", 5, 5, 1, 1.2f, "h_hunt");
            Post("hunt", 0.6f, 0.3f, "Hunt Archer", "bone_archer", 5, 5, 1, 1.2f, "h_hunt");
            Post("music", 0.75f, 0.35f, "The Listener", "pale_shade", 5, 5);
            Post("drawing", 0.6f, 0.4f, "Drawing Room Adept", "reborn_adept", 5, 5);

            // The gallery floor, 5.
            Post("gallery", 0.22f, 0.5f, "Gallery Warden", "reborn_warden", 5, 5, 1, 1.2f, "h_gallery");
            Post("gallery", 0.16f, 0.4f, "Gallery Mage", "bone_mage", 5, 5, 1, 1.2f, "h_gallery");
            var beat = Post("bay", 0.5f, 0.45f, "Gallery Patrol", "bone_guard", 5, 5);
            beat.patrol = new[] { DungeonLayout.In("bay", 0.15f, 0.45f), DungeonLayout.In("bay", 0.85f, 0.45f), DungeonLayout.In("gallery", 0.9f, 0.45f), DungeonLayout.In("gallery", 0.72f, 0.35f) };
            Post("linen", 0.4f, 0.5f, "Linen Dead", "bone_minion", 5, 5);
            Post("master", 0.55f, 0.75f, "The One in the Bedroom", "pale_shade", 5, 6);
            Post("dressing", 0.35f, 0.62f, "The Dressed Dead", "bone_minion", 5, 5, 2, 2f, "h_dressing");
            Post("sick", 0.55f, 0.55f, "Night Surgeon", "reborn_surgeon", 5, 5);
            Post("bath", 0.35f, 0.35f, "The Bather", "pale_shade", 5, 5);

            // The top floor, 5-6: the Librarian and the clock's warden.
            Post("boxroom", 0.45f, 0.5f, "Box Room Rats", "cellar_rat", 5, 5, 2, 2f, "h_box");
            Post("library", 0.5f, 0.27f, "The Librarian", "librarian", 6, 6, 1, 0.8f, null, "the Librarian", 1200f);
            Post("library", 0.93f, 0.5f, "Reader by the Door", "bone_reader", 5, 6);
            Post("library", 0.06f, 0.5f, "Reader at the End", "bone_reader", 5, 6);
            Post("map", 0.3f, 0.3f, "The Surveyor", "reborn_adept", 6, 6);
            Rare(roots[2], "The Surveyor", 0.25f);
            Post("still", 0.5f, 0.75f, "The Still Shade", "pale_shade", 6, 6);
            Post("clock", 0.5f, 0.55f, "The Clock Warden", "reborn_warden", 6, 6, 1, 0.8f, null, DungeonLayout.ClockWarden, 900f);

            // Under the house, 6. The water is empty, and so is her room until you are in it.
            Post("wine", 0.75f, 0.5f, "Cellar Guard", "bone_guard", 6, 6, 1, 1f, "h_wine");
            Post("wine", 0.6f, 0.3f, "Cellar Archer", "bone_archer", 6, 6, 1, 1f, "h_wine");
            Post("work", 0.22f, 0.5f, "Surgeons", "reborn_surgeon", 6, 6, 2, 1.8f, "h_work");
            Rare(roots[3], "Surgeons", 0.25f);
            Post("work", 0.85f, 0.5f, "The Last Surgeon", "reborn_surgeon", 6, 6);
        }

        static void HouseMarkers(Transform[] floors)
        {
            void Curio(string id, string name, string room, float radius, float u = 0.5f, float v = 0.5f) =>
                Marker(floors[HouseLayout.Find(room).floor], id, name, DungeonLayout.In(room, u, v), 0f, radius);
            Curio("curio_house_hall", "the entrance hall", "hall", 8f);
            Curio("curio_house_dining", "the dining room", "dining", 5.5f);
            Curio("curio_house_music", "the music room", "music", 6.5f);
            Curio("curio_house_hunt", "the hunt room", "hunt", 7f);
            Curio("curio_house_servants", "the servants' hall", "servants", 7f);
            Curio("curio_house_chapel", "the chapel", "chapel", 8f);
            Curio("curio_house_gallery", "the portrait gallery", "gallery", 7f, 0.5f, 0.35f);
            Curio("curio_house_nursery", "the nursery", "nursery", 5.5f);
            Curio("curio_house_sick", "the sickroom", "sick", 6.5f);
            Curio("curio_house_nursery2", "the nursery, again", "nursery2", 5.5f);
            Curio("curio_dungeon_stacks", "the library", "library", 9f);
            Curio("curio_house_map", "the map room", "map", 6f);
            Curio("curio_house_still", "the still room", "still", 6f);
            Curio("curio_house_clock", "the clock room", "clock", 8f);
            Curio("curio_dungeon_lab", "the workroom", "work", 9f);
            Curio("curio_house_water", "the still water", "water", 9f, 0.1f, 0.7f);
            Marker(floors[DungeonLayout.Under], DungeonLayout.CatSpot, "the deep room's floor", DungeonLayout.Deep, 180f, 6f);
            Marker(floors[DungeonLayout.Under], "curio_dungeon_basement", "the deep room", DungeonLayout.Deep, 0f, 15f);
        }
    }
}
