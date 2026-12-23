using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// What the rooms of the Reborn house do (Bruce 12-23): the hearth that opens to the clock warden's key, the well you
    /// can only climb once Ezra is caught, the closet that knocks back, the place card, the toys that have been moved in
    /// one nursery when you have moved them in the other, and the still water that takes whoever trusts the wrong board.
    /// Kept in the character's flags as "estate:..." like the rest of the estate (GameServer.Estate.cs).
    /// </summary>
    public sealed partial class GameServer
    {
        static readonly string[] Toys = { "ball", "horse", "doll" };

        void FillViewHouse(Session s, PlayerView v)
        {
            if (Flag(s, "estate:" + EstateState.Key) != null) v.estate.Add(EstateState.Key);
            if (Flag(s, "estate:" + EstateState.Hearth) != null) v.estate.Add(EstateState.Hearth);
            foreach (string toy in Toys) if (Flag(s, "toy:" + toy) is string at) v.estate.Add($"toy:{toy}:{at}");
        }

        /// <summary>True when a way between floors isn't open to this character yet (and it said so).</summary>
        bool HouseWayShut(Session s, DungeonStairs st)
        {
            if (st.id == "hearth")
            {
                if (Flag(s, "estate:" + EstateState.Hearth) != null) return false;
                if (Flag(s, "estate:" + EstateState.Key) == null)
                {
                    Tell(s, "The fire is lit and gives no heat. Behind it the back of the hearth is one sheet of iron with a keyhole in the middle, shaped like nothing you have a key for. Far up in the house, a clock strikes something.", ChatKind.Story);
                    return true;
                }
                SetFlag(s, "estate:" + EstateState.Hearth, "1");
                Tell(s, "The clock warden's key turns without a sound. The back of the fireplace swings in, fire and all, and there is a stair behind it going down. Press E again to take it.", ChatKind.Story);
                Toast(s, "The hearth is open to you");
                Log($"{s.Name} opens the hearth");
                SendState(s); Save(s, "hearth");
                return true;
            }
            if (st.id == "well" && Flag(s, "ezra_caught") == null)
            {
                Tell(s, "Iron rungs, going up to a coin of grey daylight. They start a hand's width higher than you can reach. You try twice. It is a hand's width both times.", ChatKind.Story);
                return true;
            }
            return false;
        }

        static string HouseWayText(DungeonStairs st) => st.id switch
        {
            "hatch" => "You hang by your hands from the edge, and let go. It is further than it looked. The hatch shuts itself above you.",
            "well" => "Hand over hand, and then wet grass and the sky. You are sitting on the rim of the well in the court, and the house is looking at you.",
            _ => null,
        };

        bool UseHouse(Session s, IInteractable target)
        {
            if (target is HouseToy toy)
            {
                int at = int.TryParse(Flag(s, "toy:" + toy.toy), out int n) ? n : 0;
                SetFlag(s, "toy:" + toy.toy, ((at + 1) % 3).ToString());
                SetFlag(s, "toy:moved_" + (toy.upstairs ? "up" : "down"), "1");
                if (Flag(s, "toy:told") == null)
                    Tell(s, toy.toy == "ball" ? "You roll it across the rug. It stops sooner than it should." : toy.toy == "horse" ? "You drag it a little way over the boards. It goes on rocking after you let go." : "You move the small chair. The doll's head turns with it, to keep facing the door.", ChatKind.Story);
                Log($"{s.Name} moves the {toy.toy} ({(toy.upstairs ? "top" : "gallery")} floor)");
                SendState(s);
                return true;
            }
            if (!(target is HouseThing thing)) return false;
            switch (thing.id)
            {
                case "closet":
                {
                    int tries = int.TryParse(Flag(s, "closet"), out int c) ? c : 0;
                    string[] lines =
                    {
                        "Locked. You knock, because you were brought up to. Something in there knocks back.",
                        "You knock twice. It knocks twice. You knock once. It waits, and then it knocks three times, as if you had got it wrong.",
                        "You put your ear to the wood. On the other side, something puts its ear to the wood.",
                        "You don't knock this time. It does.",
                    };
                    Tell(s, lines[Mathf.Min(tries, lines.Length - 1)], ChatKind.Story);
                    SetFlag(s, "closet", (tries + 1).ToString());
                    return true;
                }
                case "card":
                    Tell(s, $"Heavy cream card, folded once, and one word on it in brown ink: {s.Name}. The plate behind it is warm. The ink is not quite dry.", ChatKind.Story);
                    return true;
            }
            return true;
        }

        // ---- The rooms that notice you ----

        float nextHouseTick;
        readonly Dictionary<Session, float> inStillWater = new Dictionary<Session, float>();

        void HouseTick()
        {
            if (Time.time < nextHouseTick) return;
            nextHouseTick = Time.time + 0.5f;
            foreach (Session s in Playing.ToList())
            {
                if (s.Character == null || s.Vitals.Dead.Value) { inStillWater.Remove(s); continue; }
                Vector3 p = s.Player.transform.position;
                if (p.z > 0f || !(DungeonLayout.RoomAt(p) is HouseLayout.Room room)) { inStillWater.Remove(s); continue; }
                if (room.id == "water") StillWater(s, p); else inStillWater.Remove(s);
                if ((room.id == "nursery2" && Flag(s, "toy:moved_down") != null || room.id == "nursery" && Flag(s, "toy:moved_up") != null) && Flag(s, "toy:told") == null)
                {
                    SetFlag(s, "toy:told", "1");
                    Tell(s, "The same rug, the same cot, the same three toys. They are standing where you put them. You did not put them here. You were on the other floor.", ChatKind.Story);
                    AddWrong(s, "house_nursery", "The nursery, twice", "the Reborn house", "There are two nurseries in the Reborn house, one above the other, and they are not alike: they are the same one. Move a toy in one and it has moved in the other. Somebody only made the room once.");
                    SendState(s);
                }
            }
        }

        /// <summary>Through a board that wasn't there: it is not deep, and it is not only water. It takes a twentieth of you
        /// every second until you are back up the steps.</summary>
        void StillWater(Session s, Vector3 p)
        {
            bool under = p.y < DungeonLayout.Floors[DungeonLayout.Under].zero.y + HouseLayout.StillWater - 0.25f;
            if (!under) { inStillWater.Remove(s); return; }
            if (!inStillWater.TryGetValue(s, out float next))
            {
                inStillWater[s] = Time.time + 1f;
                Tell(s, "The board was only a picture of a board. The water closes over your knees, and it is warm, and it pulls. There are steps by the door you came in by.", ChatKind.Story);
                Log($"{s.Name} falls in the still water");
                return;
            }
            if (Time.time < next) return;
            inStillWater[s] = Time.time + 1f;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(s.Vitals.MaxHealth.Value * 0.05f));
            s.Vitals.TakeDamage(dmg, null);
            Tell(s, $"The still water takes {dmg} from you.", ChatKind.Combat);
        }

        /// <summary>The clock's warden carries the key to the hearth. It is remembered, not carried: a full bag can't lose it.</summary>
        void HouseOnKill(List<Session> members, Npc npc)
        {
            if (npc.NameOverride.Value != DungeonLayout.ClockWarden) return;
            foreach (Session m in members)
            {
                if (Flag(m, "estate:" + EstateState.Key) != null) continue;
                SetFlag(m, "estate:" + EstateState.Key, "1");
                Toast(m, "You have the hearth key");
                Tell(m, "Something falls out of the iron and rings on the boards: a key as long as your hand, still hot, with the drawing room's fireplace cast on its bow. Behind you the hatch in the floor has unlatched itself.", ChatKind.Story);
                SendState(m); Save(m, "hearth key");
            }
            Log($"the clock warden falls to {string.Join(", ", members.Select(m => m.Name))}");
        }

        /// <summary>Someone who logged out in the old cellars, or is somehow in a wall: to the front door.</summary>
        static Vector3 SafeInHouse(Vector3 saved)
        {
            if (saved.z > 0f) return saved;
            if (DungeonLayout.FloorAt(saved) is DungeonLayout.Floor f && DungeonLayout.RoomAt(saved) != null && Mathf.Abs(saved.y - f.zero.y) < 2.5f) return saved;
            return WorldMarker.Find(DungeonLayout.HillLanding) is WorldMarker door ? door.transform.position + Vector3.up * 0.2f : saved;
        }
    }
}
