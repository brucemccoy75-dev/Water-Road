using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Curios: odd places with no quest attached. Walking up to one for the first time writes a line in
    /// the Discovery Log under Places and gives a little XP. Each is a WorldMarker whose id starts "curio_".
    /// </summary>
    public sealed partial class GameServer
    {
        static (string id, string title, string first, string log)[] curios;
        /// <summary>Every curio: these, and the Reborn bank's (GameServer.Reborn.cs).</summary>
        static (string id, string title, string first, string log)[] Curios => curios ??= CuriosBase.Concat(CuriosReborn).Concat(CuriosBandits).ToArray();

        /// <summary>Greg's town on the rock (12-14).</summary>
        static readonly (string id, string title, string first, string log)[] CuriosBandits =
        {
            ("curio_gregs_bridge", "Greg's bridge",
             "A bridge of sawn planks and rope from the top of Watch Hill to a rock nobody could climb, high over the plunge pool. Sawn. Nobody else on the river has a saw that cuts like that.",
             "Greg's people built it, and they keep it. It is the only way onto the rock, and every bandit who dies walks back over it from the broken stone, the long way round."),
            ("curio_greg_stores", "Greg's stores",
             "Tins with no labels, biscuits in sealed paper, flasks of coffee. Real coffee. Nothing on the river grows coffee.",
             "Greg feeds his people better than anyone on the river feeds anyone, and nobody knows from where. His bandits say he just knows where to look. They say it the same way every time."),
            ("curio_greg_crane", "The crane over the edge",
             "A wooden crane at the rock's south rim, its cable running down over the edge into the haze. The drum is worn bright.",
             "Something comes up this cable often enough to wear the drum. Nobody has seen what. At the bottom of the rock there is only grass."),
        };

        static readonly (string id, string title, string first, string log)[] CuriosBase =
        {
            ("curio_cairn", "The phone cairn",
             "A cairn of river stones, and around it, propped up like offerings, a ring of dead phones. A white plastic lawn chair faces the water. Nobody admits to bringing the chair.",
             "Moderns stacked these stones the first week and left their phones on them. No signal, no charge, no reason to keep them. Some still check. The lawn chair is the strange part: nothing else here is plastic."),
            ("curio_halo", "The fallen halo",
             "A curve of dark, seamless material rises out of the forest floor and goes back into it, taller than you. Its inner edge still glows the colour of the stones.",
             "It is the same work as the rings over the monoliths, but this one would have circled something a dozen times their size. It is cold to the touch on the warmest day. The moss will not grow on it."),
            ("curio_stone_ring", "The Stone Ring",
             "Nine standing stones in a clearing, none of them the same height, all of them leaning very slightly toward the one in the middle. The air in the ring is quieter than the air outside it.",
             "Somebody set these up long before anyone lived at the Ford or the Edge. Stand in the ring a while and the stones begin to hum; the woods answer, and not kindly. It goes easier with company."),
            ("curio_perfect", "The Too-Perfect Glade",
             "The trees around this clearing are all the same tree. Same height, same lean, same branch at the same place, standing on a grid you could rule lines along.",
             "Three marked stones stand in the middle, cut by three different hands: pictures, numbers, and a line in neither tongue. Whoever planted this ring did not expect anyone to notice. Or did."),
            ("curio_charcoal", "The Charcoal Clearing",
             "An old camp: a great black fire pit, charred logs, the frame of a shelter. The trees at the edge are burned on one side only, the side facing the fire.",
             "Good flint and better charcoal lie about for the taking. A wolf pack has made the place its own, and they are bigger here than by the river."),
            ("curio_hollow", "The Drowned Hollow",
             "A pond in a hollow of the south woods, with dead trees standing up out of it. Something long turns over under the surface and the reeds lean away from it.",
             "The eels here did not come up the river. The biggest of them, the Hollow Mother, takes a full group to bring out of the water."),
            ("curio_moss", "The Moss Lantern Glade",
             "The moss in this clearing glows, a cold green that does not flicker. It is brightest on the stones and the stumps, in rings, as if it were growing outward from something.",
             "Lantern moss grows only here. It is worth picking, and the wolves of the south woods seem to know it is worth guarding."),
            ("curio_bone_tree", "The Bone Tree",
             "A dead tree three times the height of the forest, bleached white, every branch bare. You have been able to see it over the canopy for a while.",
             "Nothing lives in it and nothing nests in it. From any clearing on the north side you can find it over the trees, which makes it the best landmark in the woods."),
            ("curio_mast", "The mast",
             "A black pole as tall as the trees, perfectly straight, with a light at the top that blinks twice and waits. It hums at the edge of hearing.",
             "Architect work, like the monoliths, but it does not feed or bind anyone. It is watching something, or calling something. The blink is the same as the one on Watch Hill."),
            ("curio_waystation", "The waystation",
             "Low stone walls on a shoulder of the hill, a swept floor, a fire ring with dry wood stacked beside it. Nobody is here. Nobody has been here for a long time, and there is no dust.",
             "Too tidy. The wood is cut to one length. Weighted under a stone on the wall is a note, in a hand older than anyone at the Edge remembers: \"Keep the fire for the next ones.\" Nobody knows who built the place. Ask, and everyone names someone older."),
            ("curio_empty_camp", "The Empty Camp",
             "Shelters fallen in on themselves in the deep wood, a cold fire ring, and behind them a row of graves. Every grave is open. None of them was dug from the outside.",
             "An earlier group lived here, all gone now. They buried their dead the first time, and found them back at the stone the next morning. After that they stopped digging. The settlers at the Ford and the Edge know the place and do not talk about it."),
            ("curio_note_grass", "The note at the Grass Stone",
             "A cold fire ring at the foot of the Grass Stone, and nobody keeping it. Under a rock is a note in three different hands.",
             "\"They take the dawn pile. Don't be here at first light.\"\n\"Greg's people. Kill one and he's back by dark.\"\n\"If you bind here, bind knowing.\"\nNo greeter stands at this stone. Greg's bandits drove them off."),
            ("curio_note_far", "The note at the Far Stone",
             "Another cold fire, another rock, another note. You know what it says before you unfold it.",
             "It is the same note. Not a copy: the same three hands, the same smudge on the second line, the same torn corner. \"They take the dawn pile. Don't be here at first light.\" Four hundred metres from the first one."),
            ("curio_pool", "The plunge pool",
             "A deep cold pool right under Watch Hill's east cliff.",
             "Deep enough, it turns out, to jump into from the top. The fast way down."),
            ("curio_summit", "The top of Watch Hill",
             "Standing stones round a blinking architect beacon, and the whole valley below you. From up here the river's bends line up: five of them, each with a stone on its bank, and past the last one, at the foot of the far mountains, a sixth place where the line is broken.",
             "From the summit the monoliths sit on the river's bends like beads on a string, and the string points east to the broken place under the northern mountains. Whoever placed the stones placed the river too."),
        };

        float nextCurioTick;

        void CurioTick()
        {
            if (Time.time < nextCurioTick) return;
            nextCurioTick = Time.time + 1f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals.Dead.Value) continue;
                Vector3 p = s.Player.transform.position;
                foreach (var c in AllCurios)
                {
                    if (Flag(s, "seen:" + c.id) != null) continue;
                    WorldMarker m = WorldMarker.Find(c.id);
                    if (m == null || !m.Contains(p)) continue;
                    SetFlag(s, "seen:" + c.id, "1");
                    Tell(s, c.first, ChatKind.Story);
                    Tell(s, $"New in your Discovery Log: {c.title}.", ChatKind.Story);
                    AddXp(s, Mathf.RoundToInt(40 * SkillXpBonus(s)), "discovery");
                    Log($"{s.Name} finds {c.id}");
                    SendState(s);
                }
            }
        }

        void FillViewCurios(Session s, PlayerView v)
        {
            foreach (var c in AllCurios)
                if (Flag(s, "seen:" + c.id) != null)
                    v.log.Add(new PlayerView.LogEntry { id = c.id, kind = "place", title = c.title, source = "Place", text = c.log, done = true });
        }
    }
}
