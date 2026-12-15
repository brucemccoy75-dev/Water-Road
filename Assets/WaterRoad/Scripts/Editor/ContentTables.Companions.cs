using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Companions (Bruce 12-14): people who find you and walk with you for a while (GameServer.Companions.cs).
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
            Companion(dir, "companion_a", "Juno", 0x6E8FA0),   // finds you after your first death
            Companion(dir, "companion_b", "Bram", 0x8A6A4A),   // joins a fight soon after level 4
        };
    }
}
