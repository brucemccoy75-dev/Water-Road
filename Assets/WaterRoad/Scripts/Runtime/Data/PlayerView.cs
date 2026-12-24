using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace WaterRoad.Data
{
    /// <summary>
    /// What only the owning player needs to see about their character: ranks, hotbar, bag,
    /// equipment, Discovery Log. The server sends it as JSON whenever it changes.
    /// </summary>
    [Serializable]
    public sealed class PlayerView
    {
        [Serializable] public struct Rank { public string expertise; public int rank; public bool learning; }
        [Serializable] public struct Slot { public string slot; public string item; public int count; }
        [Serializable] public struct LogEntry { public string id; public string kind; public string title; public string source; public string step; public string hint; public bool done; public string text; public string stepId; }

        public List<Rank> ranks = new List<Rank>();
        public int expertisePoints;            // unspent
        public string[] hotbar = new string[6];
        public List<string> abilities = new List<string>();   // known ability and Echo ids
        public List<Slot> bag = new List<Slot>();
        public List<Slot> equipped = new List<Slot>();
        public List<LogEntry> log = new List<LogEntry>();
        public List<string> recipes = new List<string>();     // recipe ids this character can craft
        public string magic = "";              // the school Ezra taught (life / death / pain), "" if none
        public int rations;                    // waiting in the bound monolith's cylinder
        public List<string> depleted = new List<string>();     // gather nodes this player has emptied
        public List<float> depletedLeft = new List<float>();   // seconds until each refills
        public float nextDawn;                 // seconds until the next dawn
        public double worldClock;              // the server's day/night clock when this was sent (DayNight)
        public bool introSeen = true;
        public int suspicion;
        public bool compass;                   // the welcome kit's compass: minimap and compass strip on
        public bool hasCompassTarget;
        public Vector3 compassTarget;          // where the compass needle points (the village, until you have got there)
        public string compassLabel = "";
        public bool noteHeld;                  // the welcome note is still carried (it lives in the Discovery Log)
        public bool noteRead;                  // its seal is broken
        /// <summary>Ruth's tutorial holds you in (12-20): inside leashRadius of leashCenter (0 = none), west of leashMaxX (0 = none); leashText when you hit it.</summary>
        public Vector3 leashCenter;
        public float leashRadius, leashMaxX;
        public string leashText = "";
        public bool leashRuth;                 // at the end of this leash Ruth comes running after you
        public bool recallStone;               // carrying the recall stone (the button after hotbar slot 6)
        public float recallIn;                 // seconds until it can be used, as of this view
        public string recallTo = "";           // the stone it goes to
        /// <summary>Not empty: the bridges are shut to you, and this is why (GameServer.Wendz.cs).</summary>
        public string bridgeText = "";
        /// <summary>Bump when the server and the client must come from the same build (the world layout,
        /// the gather flow...). A client that hears another number from its server says so on screen.</summary>
        public const int Build = 7;
        public int build;
        public List<string> party = new List<string>();   // the other members of this player's group
        /// <summary>Followers met so far (the sheet's Followers tab, Bruce 12-16).</summary>
        [Serializable] public struct Follower { public string key; public string name; public string status; public bool with; public bool canAdd; public bool canRemove; public string reason; }
        public List<Follower> followers = new List<Follower>();
        /// <summary>The world map's pins (Bruce 12-16): kind quest / clue / stone / bound; id is the stone's id for stones.</summary>
        [Serializable] public struct MapPin { public string id; public string kind; public string title; public string text; public Vector3 pos; public bool below; }
        public List<MapPin> pins = new List<MapPin>();
        public bool recallReady;               // the map's once-a-day trip to a stone is free
        public bool crawl;                     // in a dungeon crawl: the kill counter shows while under the hill
        public int crawlKilled, crawlTotal;
        public float crawlSeconds;             // how long the crawl has run (or took, once cleared)
        public bool crawlCleared;
        public int crawlDeaths;                // crawlers' deaths under the hill during it
        public long coin;                      // the purse, in silver (Money: 100 to the gold)
        public string trader = "";             // the trader you asked to sell to (a Talker id), "" if none
        public bool autoAttackHit, autoAttackSkill;   // Options > Combat (GameServer.Money.cs keeps them in flags)
        public List<string> estate = new List<string>();   // what this character has done on the Reborn estate (EstateState)
        public float receivedAt;               // client time it arrived (for the timers above)

        public static PlayerView Current { get; private set; } = new PlayerView();
        public static event Action Changed;

        public byte[] ToBytes() => Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));

        public static void Receive(byte[] bytes)
        {
            Current = JsonUtility.FromJson<PlayerView>(Encoding.UTF8.GetString(bytes)) ?? new PlayerView();
            Current.receivedAt = Time.time;
            WaterRoad.World.DayNight.Sync(Current.worldClock);
            Changed?.Invoke();
        }

        public int Count(string item)
        {
            int n = 0;
            foreach (Slot b in bag) if (b.item == item) n += b.count;
            return n;
        }

        public bool Depleted(string node)
        {
            int i = depleted.IndexOf(node);
            return i >= 0 && Time.time - receivedAt < depletedLeft[i];
        }

        public int RankOf(string expertise)
        {
            foreach (Rank r in ranks) if (r.expertise == expertise) return r.rank;
            return -1;
        }
    }
}
