using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Where people live, and what each place believes (Docs: "how the new world explains itself").
    ///   The Waking Camp, right beside the Waking Stone where new arrivals wake: Ruth's small hut and
    ///     firepit, and a pile of plain cloth. Nobody stays long. No shops, no trainers.
    ///   The Ford, at the Ford Stone: a hamlet behind a half-built wall. "We were given another go."
    ///   The Empty Camp, in the deep wood inside the Bone Tree loop: fallen shelters, open graves.
    ///   The Edge, where the trees stop (WorldBuilder.BuildVillage): the oldest arrivals, and a watch
    ///     post facing the grass.
    ///   Greg's stone: the broken sixth stone under the north mountains, walled in by his bandits (who wake there).
    /// Greeters keep the three forest stones. The two Plains stones have a cold fire and a note.
    /// </summary>
    public static partial class WorldBuilder
    {
        public static Vector3 CampFire => WorldLayout.OnBank(WorldLayout.CampX, 30f);
        public static Vector3 FordCenter => WorldLayout.OnBank(WorldLayout.FordHamletX, 50f);
        public static Vector3 EmptyCamp => new Vector3(800f, 0, 555f);   // clear of the wolf den (760, 639)
        /// <summary>The broken stone stands at the back of the broken site, toward the mountains.</summary>
        public static Vector3 BrokenStone => BrokenSite + new Vector3(0, 0, 14f);
        const float ChosenWall = 33f;

        static void SettlementExclusions()
        {
            exclusions.Add((new Vector2(CampFire.x - 3f, CampFire.z + 3f), 14f));
            exclusions.Add((new Vector2(FordCenter.x, FordCenter.z), 26f));
            exclusions.Add((new Vector2(EmptyCamp.x, EmptyCamp.z), 15f));
            exclusions.Add((new Vector2(BrokenSite.x, BrokenSite.z), ChosenWall + 5f));
        }

        static void SettlementFlatten(ref float h, float x, float z)
        {
            h = Flatten(h, x, z, FordCenter, 20f, 34f, -1f);
            h = Flatten(h, x, z, EmptyCamp, 10f, 20f, -1f);
            h = Flatten(h, x, z, CampFire + new Vector3(-3f, 0, 3f), 9f, 17f, -1f);
        }

        /// <summary>Worn ground: the Ford's yard, and the foot of the Waking Camp's fire.</summary>
        static float SettlementPath(float x, float z)
        {
            var q = new Vector2(x, z);
            float ford = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 12f, Vector2.Distance(q, new Vector2(FordCenter.x, FordCenter.z))));
            float camp = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 6f, Vector2.Distance(q, new Vector2(CampFire.x, CampFire.z))));
            return Mathf.Max(ford, camp * 0.8f);
        }

        static Vector3 Polar(Vector3 c, float deg, float r) => c + new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0, Mathf.Sin(deg * Mathf.Deg2Rad)) * r;

        static void BuildSettlements(Terrain terrain)
        {
            var root = new GameObject("Settlements").transform;
            Material wood = Mat("Bark", Bark, 0.1f), thatch = Mat("Thatch", Color.Lerp(DryGrass, Ochre, 0.35f), 0.05f);
            Material cloth = Mat("Plain Cloth", Hex(0xC9BFA8), 0.05f), dirt = Mat("Turned Earth", Hex(0x3B2F26), 0.02f);

            // ================= The Waking Camp =================
            var camp = new GameObject("Waking Camp").transform;
            camp.SetParent(root);
            Vector3 cf = CampFire; cf.y = terrain.SampleHeight(cf);
            camp.position = cf;
            var fire = Fire(camp, cf, true, "Camp Fire");
            AddWorldMarker(fire, "camp_fire", "the Waking Camp's fire", 6f);
            // Ruth's hut, behind the fire, its door toward the fire and the stone.
            Vector3 hutAt = WorldLayout.OnBank(WorldLayout.CampX - 7f, 36f);
            hutAt.y = terrain.SampleHeight(hutAt);
            float toFire = Mathf.Atan2(cf.z - hutAt.z, cf.x - hutAt.x) * Mathf.Rad2Deg;   // polar angle, hut -> fire
            var hut = ArtPiece(HutsFbx, HutArt[0], camp, "Ruth's Hut");
            if (hut != null)
            {
                // The Ford's huts face their centre with yaw = -(angle from centre) - 90; same here, from the fire.
                hut.transform.SetPositionAndRotation(hutAt - Vector3.up * 0.05f, Quaternion.Euler(0, -(toFire + 180f) - 90f, 0));
                hut.AddComponent<MeshCollider>().sharedMesh = hut.GetComponent<MeshFilter>().sharedMesh;
                hut.isStatic = true;
                exclusions.Add((new Vector2(hutAt.x, hutAt.z), 6f));
            }
            else LeanToProp(terrain, camp, hutAt, 90f - toFire, wood, thatch, false);
            // Drift logs to sit on round the fire.
            for (int i = 0; i < 3; i++)
            {
                float a = 0.6f + i * 2.1f;
                var log = Part(camp, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a) * 3.2f, 0.22f, Mathf.Sin(a) * 3.2f), new Vector3(0.4f, 1.1f, 0.4f), Mat("Driftwood", Hex(0x9A9184), 0.05f));
                log.transform.localRotation = Quaternion.Euler(90f, -a * Mathf.Rad2Deg, 0);
            }
            // Ruth by her fire, facing where people wake; the dawn pile against the hut.
            Vector3 ruth = cf + new Vector3(3.4f, 0, -1.2f);
            float faceWake = Mathf.Atan2(StartSpot.x - ruth.x, StartSpot.z - ruth.z) * Mathf.Rad2Deg;
            Person(terrain, root, "greeter_1", "Ruth", "Greeter", null, ruth, faceWake, Hex(0xC9BFA8), Hex(0xB5AA92));
            DawnPile(terrain, camp, hutAt + new Vector3(4.2f, 0, -2.6f), cloth, 7);

            // ================= The Ford =================
            var ford = new GameObject("The Ford").transform;
            ford.SetParent(root);
            Vector3 fc = FordCenter; fc.y = terrain.SampleHeight(fc);
            ford.position = fc;
            var hearth = Fire(ford, fc, true, "Ford Hearth");
            AddWorldMarker(hearth, "ford_hamlet", "the Ford", 24f);
            float[] fordHuts = { 105f, 165f, 225f };
            for (int i = 0; i < fordHuts.Length; i++)
            {
                Vector3 p = Polar(fc, fordHuts[i], 12.5f);
                p.y = terrain.SampleHeight(p);
                var art = ArtPiece(HutsFbx, HutArt[(i + 1) % 3], ford, $"Ford Hut {i + 1}");
                if (art != null)
                {
                    art.transform.SetPositionAndRotation(p - Vector3.up * 0.05f, Quaternion.Euler(0, -fordHuts[i] - 90f, 0));
                    art.AddComponent<MeshCollider>().sharedMesh = art.GetComponent<MeshFilter>().sharedMesh;
                    art.isStatic = true;
                }
                else LeanToProp(terrain, ford, p, -fordHuts[i] - 90f, wood, thatch, false);
            }
            // The wall: finished to the west, half height to the north, and after that only posts.
            Palisade(terrain, ford, fc, 20f, 135f, 265f, 2.6f, wood);
            Palisade(terrain, ford, fc, 20f, 105f, 135f, 1.3f, wood);
            for (int k = 0; k < 5; k++)
            {
                Vector3 p = Polar(fc, 78f + k * 6f, 20f); p.y = terrain.SampleHeight(p);
                var post = Part(ford, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.16f, 0.7f, 0.16f), wood);
                post.transform.position = p + Vector3.up * 0.7f;
            }
            Vector3 maud = Polar(fc, 98f, 17.5f);
            Person(terrain, root, "builder", "Maud Ashby", "Builder", null, maud, 200f, Hex(0x8A5A3A), Hex(0x4A3A2A));
            // Her timber, stacked.
            for (int k = 0; k < 6; k++)
            {
                var log = Part(ford, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.22f, 1.5f, 0.22f), wood);
                Vector3 lp = maud + new Vector3(2.2f + (k % 3) * 0.26f - (k / 3) * 0.13f, 0, 1.2f); lp.y = terrain.SampleHeight(lp) + 0.12f + (k / 3) * 0.22f;
                log.transform.SetPositionAndRotation(lp, Quaternion.Euler(90f, 12f, 0));
            }
            Person(terrain, root, "preacher", "Brother Amos", "Lay preacher", null, fc + new Vector3(3.2f, 0, 2.4f), 230f, Hex(0x4A4A52), Hex(0x2B2D33));
            Person(terrain, root, "fisher", "Sela", "Fisher", null, WorldLayout.OnBank(WorldLayout.FordHamletX - 4f, 19f), 170f, Hex(0x6E8FA0), Hex(0x5A4030));
            // A drying rack of fish beside her.
            Vector3 rack = WorldLayout.OnBank(WorldLayout.FordHamletX - 6.5f, 20f); rack.y = terrain.SampleHeight(rack);
            var rk = new GameObject("Drying Rack").transform; rk.SetParent(ford); rk.position = rack;
            foreach (float x in new[] { -1f, 1f }) Part(rk, PrimitiveType.Cylinder, new Vector3(x, 0.8f, 0), new Vector3(0.07f, 0.8f, 0.07f), wood);
            Part(rk, PrimitiveType.Cylinder, new Vector3(0, 1.55f, 0), new Vector3(0.05f, 1.05f, 0.05f), wood).transform.localRotation = Quaternion.Euler(0, 0, 90f);
            for (int k = 0; k < 5; k++) Part(rk, PrimitiveType.Cube, new Vector3(-0.8f + k * 0.4f, 1.3f, 0), new Vector3(0.08f, 0.4f, 0.16f), Mat("Fish", Hex(0x8FA3A8), 0.5f));
            Vector3 stone2 = MonolithSpot(1);
            Person(terrain, root, "greeter_2", "Tak", "Greeter", null, stone2 + new Vector3(-4.5f, 0, 3.2f), 120f, Hex(0x7A5A3A), Hex(0x5A4030));
            DawnPile(terrain, ford, stone2 + new Vector3(-6f, 0, 4.4f), cloth, 4);

            // ================= The Pine Stone =================
            Vector3 stone3 = MonolithSpot(2);
            Person(terrain, root, "greeter_3", "Halloran", "Greeter", null, stone3 + new Vector3(3.6f, 0, 3.4f), 215f, Hex(0x5D6673), Hex(0x3A3A3A));
            DawnPile(terrain, root, stone3 + new Vector3(5.2f, 0, 4.2f), cloth, 3);

            // ================= The Empty Camp =================
            var empty = new GameObject("Empty Camp").transform;
            empty.SetParent(root);
            Vector3 ec = EmptyCamp; ec.y = terrain.SampleHeight(ec);
            empty.position = ec;
            Fire(empty, ec, false, "Cold Fire");
            LeanToProp(terrain, empty, ec + new Vector3(-6f, 0, 2f), 100f, wood, thatch, true);
            LeanToProp(terrain, empty, ec + new Vector3(4f, 0, 6f), 200f, wood, thatch, true);
            LeanToProp(terrain, empty, ec + new Vector3(6f, 0, -3f), 290f, wood, thatch, true);
            // The graves, in a row behind the shelters. Every one is open, the earth thrown outward.
            for (int k = 0; k < 6; k++)
            {
                Vector3 g = ec + new Vector3(-7.5f + k * 3f, 0, -8.5f - (k % 2) * 0.6f); g.y = terrain.SampleHeight(g);
                var grave = new GameObject($"Open Grave {k + 1}").transform; grave.SetParent(empty); grave.position = g;
                grave.rotation = Quaternion.Euler(0, (k % 3 - 1) * 5f, 0);
                Part(grave, PrimitiveType.Cube, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.05f, 2f), Mat("Grave Dark", Hex(0x0E0C0B), 0f));
                Part(grave, PrimitiveType.Sphere, new Vector3(0.95f, 0.05f, 0.2f), new Vector3(1.1f, 0.5f, 1.9f), dirt);
                Part(grave, PrimitiveType.Sphere, new Vector3(-0.85f, 0.02f, -0.3f), new Vector3(0.8f, 0.35f, 1.4f), dirt);
                Part(grave, PrimitiveType.Cylinder, new Vector3(0, 0.45f, 1.25f), new Vector3(0.09f, 0.45f, 0.09f), wood).transform.localRotation = Quaternion.Euler(0, 0, 8f * (k % 2 == 0 ? 1 : -1));
            }
            AddWorldMarker(empty.gameObject, "curio_empty_camp", "the Empty Camp", 13f);

            // ================= The Edge: who lives there, and the watch post =================
            Vector3 c = VillageCenter;
            Person(terrain, root, "tinkerer", "Tomas Reyes", "Tinkerer", null, c + new Vector3(9f, 0, 5f), 240f, Hex(0x3A5A7A), Hex(0x2B2D33));
            Person(terrain, root, "trader", "Nkem", "Trader", null, c + new Vector3(-8.5f, 0, -6.5f), 50f, Hex(0xB8623A), Hex(0x3A3A3A));
            Vector3 bl = c + new Vector3(-7.2f, 0, -5.2f); bl.y = terrain.SampleHeight(bl);
            var blanket = new GameObject("Trader's Blanket").transform; blanket.SetParent(root); blanket.position = bl;
            Part(blanket, PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(2.2f, 0.04f, 1.5f), Mat("Blanket", Hex(0x7A2E2E), 0.05f));
            Part(blanket, PrimitiveType.Cube, new Vector3(-0.6f, 0.12f, 0.2f), new Vector3(0.5f, 0.14f, 0.4f), Mat("Pelt", Hex(0x6E655A), 0.05f));
            Part(blanket, PrimitiveType.Cylinder, new Vector3(0.3f, 0.1f, -0.2f), new Vector3(0.3f, 0.05f, 0.3f), Mat("Copper", Hex(0xB87333), 0.6f));
            Part(blanket, PrimitiveType.Cube, new Vector3(0.75f, 0.12f, 0.3f), new Vector3(0.22f, 0.16f, 0.3f), Mat("Battery", Hex(0x3A3F46), 0.4f));
            // The watch post on the east side: a platform on four legs, looking out over the grass.
            Vector3 wp = c + new Vector3(35f, 0, -3f); wp.y = terrain.SampleHeight(wp);
            var tower = new GameObject("Watch Post").transform; tower.SetParent(root); tower.position = wp;
            foreach (var (x, z) in new[] { (-1.3f, -1.3f), (1.3f, -1.3f), (-1.3f, 1.3f), (1.3f, 1.3f) })
                Part(tower, PrimitiveType.Cylinder, new Vector3(x, 2.4f, z), new Vector3(0.2f, 2.4f, 0.2f), wood);
            Part(tower, PrimitiveType.Cube, new Vector3(0, 4.4f, 0), new Vector3(3.4f, 0.15f, 3.4f), wood);
            foreach (float x in new[] { -1.6f, 1.6f }) Part(tower, PrimitiveType.Cube, new Vector3(x, 5f, 0), new Vector3(0.08f, 1f, 3.4f), wood);
            Part(tower, PrimitiveType.Cube, new Vector3(0, 5f, -1.6f), new Vector3(3.4f, 1f, 0.08f), wood);
            Part(tower, PrimitiveType.Cube, new Vector3(0, 6.6f, 0), new Vector3(4.2f, 0.12f, 4.2f), thatch).transform.localRotation = Quaternion.Euler(0, 0, 9f);
            Part(tower, PrimitiveType.Cube, new Vector3(-0.9f, 2.2f, 1.9f), new Vector3(0.7f, 4.6f, 0.08f), wood).transform.localRotation = Quaternion.Euler(-14f, 0, 0);
            var pc = tower.gameObject.AddComponent<BoxCollider>(); pc.center = new Vector3(0, 2.4f, 0); pc.size = new Vector3(3f, 4.8f, 3f);
            var po = tower.gameObject.AddComponent<NavMeshObstacle>(); po.carving = true; po.shape = NavMeshObstacleShape.Box; po.center = pc.center; po.size = pc.size;
            Person(terrain, root, "watch", "Ilse", "Watch", null, wp + new Vector3(3.2f, 0, 1.5f), 90f, Hex(0x4F6B3A), Hex(0x4A3A2A));

            // ================= The Plains stones: nobody, a cold fire, and the same note =================
            string[] noteIds = { "curio_note_grass", "curio_note_far" };
            string[] noteNames = { "the note at the Grass Stone", "the note at the Far Stone" };
            for (int i = 0; i < 2; i++)
            {
                Vector3 st = MonolithSpot(3 + i);
                Vector3 fp = st + new Vector3(-4.5f, 0, -3.5f); fp.y = terrain.SampleHeight(fp);
                var cold = Fire(root, fp, false, "Cold Fire " + (i + 1));
                // The note: the same rock, the same paper, the same torn corner at both stones.
                Part(cold.transform, PrimitiveType.Cube, new Vector3(1.7f, 0.03f, 0.4f), new Vector3(0.32f, 0.02f, 0.24f), Mat("Paper", Hex(0xE8E2D0), 0.05f)).transform.localRotation = Quaternion.Euler(0, 23f, 0);
                Part(cold.transform, PrimitiveType.Sphere, new Vector3(1.78f, 0.09f, 0.42f), new Vector3(0.2f, 0.14f, 0.17f), Mat("Stone", StoneGrey, 0.15f));
                AddWorldMarker(cold, noteIds[i], noteNames[i], 5f);
            }

            // ================= Greg's stone =================
            BuildChosenHold(terrain, root, wood);
        }

        /// <summary>The broken sixth stone, the Chosen's wall round it, their tents, and Greg.</summary>
        static void BuildChosenHold(Terrain terrain, Transform root, Material wood)
        {
            var spawners = GameObject.Find("Spawners")?.transform ?? root;
            Vector3 p = BrokenStone; p.y = terrain.SampleHeight(p);
            var go = new GameObject("Monolith 6 (Broken)");
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(p - Vector3.up * 0.3f, Quaternion.Euler(4f, 205f, 7f));   // it leans
            var mono = go.AddComponent<Monolith>();
            mono.id = "broken"; mono.displayName = "the Broken Stone"; mono.biome = "plains";
            mono.held = true; mono.heldBy = "Greg's Chosen";
            Material basalt = Mat("Basalt", Basalt, 0.55f), glyph = Emissive("Broken Glyph", Color.Lerp(SignalCyan, Hex(0xE2B65A), 0.55f), 1.1f);
            var art = MonolithArt();
            if (art.body != null)
            {
                // The pillar without its crown: no crown hovers over this one.
                var body = MeshPart(go.transform, "Body", art.body, basalt, glyph);
                body.AddComponent<MeshCollider>().sharedMesh = art.body;
                body.isStatic = true;
            }
            else BlockMonolith(go.transform, basalt, glyph);
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 4f, 0);
            l.type = LightType.Point; l.color = Hex(0xE2B65A); l.range = 8f; l.intensity = 0.9f;
            // The ring you stand in to stop them waking (GameServer.Greg StoneRingRadius).
            var ring = new GameObject("Stone Ring").transform; ring.SetParent(root); ring.position = p;
            for (int k = 0; k < 16; k++)
            {
                Vector3 q = Polar(p, k * 22.5f, 6f); q.y = terrain.SampleHeight(q);
                var s = Part(ring, PrimitiveType.Cube, Vector3.zero, new Vector3(0.9f, 0.1f, 0.3f), glyph);
                s.transform.SetPositionAndRotation(q + Vector3.up * 0.05f, Quaternion.Euler(0, -k * 22.5f + 90f, 0));
            }

            // The wall: a full palisade with one gate, facing the river (south).
            Vector3 c = BrokenSite; c.y = terrain.SampleHeight(c);
            var hold = new GameObject("Chosen Hold").transform; hold.SetParent(root); hold.position = c;
            Palisade(terrain, hold, c, ChosenWall, -75f, 255f, 3.4f, wood);
            foreach (float a in new[] { -75f, 255f })
            {
                Vector3 g = Polar(c, a, ChosenWall); g.y = terrain.SampleHeight(g);
                var gp = Part(hold, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.5f, 2.6f, 0.5f), wood);
                gp.transform.position = g + Vector3.up * 2.6f;
                Part(gp.transform, PrimitiveType.Cube, new Vector3(0, 1.08f, 0), new Vector3(1.6f, 0.12f, 1.6f), Emissive("Fire", SunlitGold, 2.5f));
            }
            // Tents along the inside of the wall, and a fire.
            Material hide = Mat("Tent Hide", Color.Lerp(Ochre, Bark, 0.4f), 0.05f);
            foreach (float a in new[] { 150f, 200f, -20f, 30f })
            {
                Vector3 t = Polar(c, a, ChosenWall - 6f); t.y = terrain.SampleHeight(t);
                var tent = new GameObject("Tent").transform; tent.SetParent(hold);
                tent.SetPositionAndRotation(t, Quaternion.Euler(0, -a, 0));
                Part(tent, PrimitiveType.Cube, new Vector3(0, 1.1f, 0.7f), new Vector3(3f, 0.08f, 2.1f), hide).transform.localRotation = Quaternion.Euler(-48, 0, 0);
                Part(tent, PrimitiveType.Cube, new Vector3(0, 1.1f, -0.7f), new Vector3(3f, 0.08f, 2.1f), hide).transform.localRotation = Quaternion.Euler(48, 0, 0);
                Part(tent, PrimitiveType.Cylinder, new Vector3(0, 1.9f, 0), new Vector3(0.08f, 1.6f, 0.08f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            Vector3 cfire = c + new Vector3(0, 0, -12f); cfire.y = terrain.SampleHeight(cfire);
            Fire(hold, cfire, true, "Chosen Fire");

            float off = BrokenSite.z - WorldLayout.RiverZ(BrokenSite.x);
            // Greg moved to his tent in the town over the bridge (WorldBuilder.Bandits.cs, 12-14). Two bandits keep
            // the stone where their dead wake.
            Spawner(spawners, terrain, "Stone Guard", "raider", BrokenSite.x + 3f, off - 9f, 9, 9, 2, 2f, true, "stone_guard", null, 600f).wander = 0f;
        }

        /// <summary>A ring of stones and a fire (or cold ash) in the middle. Returns the fire's object.</summary>
        static GameObject Fire(Transform parent, Vector3 at, bool lit, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = at;
            Material stone = Mat("Stone", StoneGrey, 0.15f);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 2f / 8f;
                Part(go.transform, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.95f, 0.12f, Mathf.Sin(a) * 0.95f), new Vector3(0.5f, 0.34f, 0.45f), stone);
            }
            Part(go.transform, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(1.6f, 0.03f, 1.6f), Mat("Ash", Hex(0x55524C), 0.05f));
            if (lit)
            {
                Part(go.transform, PrimitiveType.Cube, new Vector3(0, 0.35f, 0), new Vector3(0.5f, 0.5f, 0.5f), Emissive("Fire", SunlitGold, 2.5f)).transform.localRotation = Quaternion.Euler(30, 45, 0);
                var l = new GameObject("Firelight").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0, 1.4f, 0);
                l.type = LightType.Point; l.color = SunlitGold; l.range = 12f; l.intensity = 2f;
            }
            else
            {
                Material charcoal = Mat("Charcoal", Hex(0x1E1C1A), 0.05f);
                Part(go.transform, PrimitiveType.Cylinder, new Vector3(0.1f, 0.1f, 0), new Vector3(0.14f, 0.5f, 0.14f), charcoal).transform.localRotation = Quaternion.Euler(90, 30, 0);
                Part(go.transform, PrimitiveType.Cylinder, new Vector3(-0.1f, 0.12f, 0.1f), new Vector3(0.12f, 0.45f, 0.12f), charcoal).transform.localRotation = Quaternion.Euler(90, 110, 0);
            }
            var col = go.AddComponent<CapsuleCollider>(); col.radius = 1.1f; col.height = 1.2f; col.center = new Vector3(0, 0.4f, 0);
            exclusions.Add((new Vector2(at.x, at.z), 4f));
            return go;
        }

        /// <summary>A slanted roof on poles (the Shelter ability's shape, as scenery). Open side on local +Z.</summary>
        static void LeanToProp(Terrain terrain, Transform parent, Vector3 at, float yaw, Material wood, Material roof, bool fallen)
        {
            at.y = terrain.SampleHeight(at);
            var lean = new GameObject(fallen ? "Fallen Shelter" : "Lean-to").transform;
            lean.SetParent(parent);
            lean.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            if (fallen)
            {
                Part(lean, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(3f, 0.08f, 2.5f), roof).transform.localRotation = Quaternion.Euler(-7f, 0, 9f);
                Part(lean, PrimitiveType.Cylinder, new Vector3(-1.1f, 0.12f, 1.4f), new Vector3(0.1f, 1.1f, 0.1f), wood).transform.localRotation = Quaternion.Euler(90f, 25f, 0);
                Part(lean, PrimitiveType.Cylinder, new Vector3(1.5f, 0.5f, 0.9f), new Vector3(0.1f, 0.6f, 0.1f), wood).transform.localRotation = Quaternion.Euler(0, 0, 38f);
            }
            else
            {
                foreach (float x in new[] { -1.3f, 1.3f })
                {
                    Part(lean, PrimitiveType.Cylinder, new Vector3(x, 1.1f, 1f), new Vector3(0.1f, 1.1f, 0.1f), wood);
                    Part(lean, PrimitiveType.Cylinder, new Vector3(x, 0.4f, -1f), new Vector3(0.1f, 0.4f, 0.1f), wood);
                }
                Part(lean, PrimitiveType.Cube, new Vector3(0, 1.4f, 0), new Vector3(3f, 0.08f, 2.5f), roof).transform.localRotation = Quaternion.Euler(-28, 0, 0);
                Part(lean, PrimitiveType.Cube, new Vector3(0, 0.06f, 0.1f), new Vector3(2.2f, 0.06f, 1.6f), Mat("Reed Mat", Color.Lerp(DryGrass, Moss, 0.3f), 0.05f));
                var col = lean.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.5f, -1.1f); col.size = new Vector3(3f, 1f, 0.3f);
            }
            exclusions.Add((new Vector2(at.x, at.z), 3.5f));
        }

        /// <summary>Folded cloth in a stack: shirts, pants, wraps, all one colour.</summary>
        static void DawnPile(Terrain terrain, Transform parent, Vector3 at, Material cloth, int folds)
        {
            at.y = terrain.SampleHeight(at);
            var pile = new GameObject("Dawn Pile").transform;
            pile.SetParent(parent);
            pile.position = at;
            for (int k = 0; k < folds; k++)
            {
                int stack = k % 2;
                Part(pile, PrimitiveType.Cube, new Vector3(stack * 0.62f, 0.05f + (k / 2) * 0.09f, 0), new Vector3(0.52f, 0.08f, 0.4f), cloth)
                    .transform.localRotation = Quaternion.Euler(0, (k * 7) % 11 - 5f, 0);
            }
            exclusions.Add((new Vector2(at.x, at.z), 2f));
        }

        /// <summary>A log wall along an arc (degrees, anticlockwise from +X), in 2.4 m panels that block and carve.</summary>
        static void Palisade(Terrain terrain, Transform parent, Vector3 c, float r, float fromDeg, float toDeg, float height, Material wood)
        {
            float step = 2.4f / r * Mathf.Rad2Deg;
            int n = Mathf.Max(1, Mathf.RoundToInt((toDeg - fromDeg) / step));
            for (int k = 0; k < n; k++)
            {
                float deg = Mathf.Lerp(fromDeg, toDeg, (k + 0.5f) / n);
                Vector3 p = Polar(c, deg, r);
                p.y = terrain.SampleHeight(p);
                var panel = new GameObject("Palisade").transform;
                panel.SetParent(parent);
                panel.SetPositionAndRotation(p, Quaternion.Euler(0, -deg + 90f, 0));
                for (int i = 0; i < 5; i++)
                {
                    float h = height * (0.9f + ((k * 5 + i) * 37 % 23) / 23f * 0.22f);
                    Part(panel, PrimitiveType.Cylinder, new Vector3(-0.98f + i * 0.49f, h / 2f - 0.2f, 0), new Vector3(0.46f, h / 2f, 0.46f), wood)
                        .transform.localRotation = Quaternion.Euler(0, 0, ((k + i) % 3 - 1) * 1.5f);
                }
                var col = panel.gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0, height / 2f, 0); col.size = new Vector3(2.5f, height, 0.5f);
                var ob = panel.gameObject.AddComponent<NavMeshObstacle>();
                ob.carving = true; ob.shape = NavMeshObstacleShape.Box; ob.center = col.center; ob.size = new Vector3(2.6f, height, 0.7f);
            }
        }
    }
}
