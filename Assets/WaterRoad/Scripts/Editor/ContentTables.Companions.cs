using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Companions (Bruce 12-14): people who find you and walk with you for a while (GameServer.Companions.cs).
    /// Juno and Bram were taken out 12-18 (Bruce); Wendz (the story up to Ezra, GameServer.Wendz.cs) replaces them.
    /// Friendly, so nobody can attack them by mistake; talkable (E) for their dialog. Their numbers here are a
    /// person's at level 1; the server scales them to their leader's level and their own gear.
    /// </summary>
    public static partial class ContentTables
    {
        static EnemyDef Companion(string dir, string id, string name, int color)
        {
            var c = E(dir, id, name, "companions", EnemyShape.Humanoid, color, 1f);
            c.healthScale = 1.8f; c.damageMin = 3; c.damageMax = 7; c.attackDelay = 2.4f; c.armour = 4;
            c.walkSpeed = 2.4f; c.runSpeed = 6.6f; c.behaviour = Tactic.Melee; c.disposition = Disposition.Friendly;
            c.aggression = 0; c.courage = 10; c.social = 0; c.cunning = 5; c.xpScale = 0f; c.canParry = true;
            c.talkForms = "companion";
            c.loot = System.Array.Empty<LootEntry>();
            return c;
        }

        static EnemyDef[] CompanionEnemies(string dir) => new[]
        {
            Companion(dir, "companion_w", "Wendz", 0x7A5A6E),   // pulls you into hiding at the raided Waking Stone (level 4)
            Hunter(dir),
            Arrival(dir),
        };

        /// <summary>A newcomer out hunting in the Waking Meadow (GameServer.MeadowFolk.cs): friendly, never talks, and
        /// about as good at it as you are.</summary>
        static EnemyDef Hunter(string dir)
        {
            var c = Companion(dir, "companion_hunter", "newcomer", 0x8A7A66);
            c.healthScale = 1.3f; c.damageMin = 2; c.damageMax = 5; c.attackDelay = 2.6f; c.armour = 1; c.runSpeed = 5f;
            c.talkForms = "";
            return c;
        }

        /// <summary>A new arrival at the Waking Stone (the Reborn raid in Wendz's story): a person, friendly, never
        /// fought. The server lays them down as the dead and stands them up again; they never talk.</summary>
        static EnemyDef Arrival(string dir)
        {
            var c = E(dir, "story_arrival", "new arrival", "arrivals", EnemyShape.Humanoid, 0x9A8A7A, 1f);
            c.healthScale = 1f; c.damageMin = 1; c.damageMax = 2; c.attackDelay = 3f; c.armour = 0;
            c.walkSpeed = 1.6f; c.runSpeed = 4f; c.behaviour = Tactic.Melee; c.disposition = Disposition.Friendly;
            c.aggression = 0; c.courage = 0; c.social = 0; c.cunning = 0; c.xpScale = 0f;
            c.loot = System.Array.Empty<LootEntry>();
            return c;
        }
    }
}
