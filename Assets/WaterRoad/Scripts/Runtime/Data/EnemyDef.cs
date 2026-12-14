using System;
using UnityEngine;

namespace WaterRoad.Data
{
    public enum EnemyShape { Boar, Wolf, Eel, Humanoid, Stalker, Husk, Warden, Villager, Robed, Skeleton, Bear, Deer, Rabbit }
    public enum Tactic { Melee, Ranged, Pack }
    public enum Disposition { Hostile, Wary, Neutral, Friendly, Fearful }
    public enum DamageType { Physical, Shock, Fire, Poison, Nanite }

    [Serializable]
    public struct LootEntry
    {
        public string itemId;
        [Range(0, 1)] public float chance;
        public int min, max;
        public int minLevel;          // only enemies of this level or higher drop it

        public LootEntry(string item, float chance, int min = 1, int max = 1, int minLevel = 0)
        { itemId = item; this.chance = chance; this.min = min; this.max = max; this.minLevel = minLevel; }
    }

    /// <summary>
    /// One enemy type: body, numbers, temperament and flags (design doc "NPC dispositions and
    /// AI" and "Per-enemy flags"). Spawn points set the level; these numbers scale with it.
    /// </summary>
    [CreateAssetMenu(menuName = "Water Road/Enemy")]
    public sealed class EnemyDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public string group;                 // NPC group for grudges (npc_memory) and shared camps
        public EnemyShape shape;
        public Color color = Color.gray;
        public float size = 1f;

        [Header("Numbers at level 1; Balance scales health and damage by level (docs/BALANCE.md)")]
        public float healthScale = 1f;       // 1 = a standard white-con enemy (28 health at level 1)
        public int damageMin = 2, damageMax = 6;
        public float attackDelay = 2.4f;
        public DamageType damageType = DamageType.Physical;
        public int armour;
        public float walkSpeed = 2.2f, runSpeed = 5.5f;
        public bool canParry;
        [Tooltip("Extra damage from behind the target: 0.8 = +80%. Backstabbers also work their way round behind you.")]
        public float backstab;
        public float xpScale = 1f;

        [Header("Behaviour")]
        public Tactic behaviour = Tactic.Melee;
        public Disposition disposition = Disposition.Hostile;
        public float rangedRange = 20f;      // ranged kiters keep 10 to 20 m
        [Range(0, 10)] public int aggression = 5, courage = 5, social = 5, cunning = 5;

        [Header("Flags")]
        public bool immuneStun, immuneRoot, immuneSlow, immunePoison, immuneBleed, immuneInterrupt;
        public bool waterOnly;                            // eels: never leaves the river
        public DamageType weakTo = DamageType.Physical;   // Physical means no weakness
        public int resistShock, resistFire, resistPoison, resistNanite;

        [Header("Animals")]
        public bool animal;                  // a beast of the woods: wolves hunt it, and it fights back to the death
        public bool huntsAnimals;            // wolves: attacks any other kind of animal it finds (Npc.Hunt)
        public bool howl;                    // wolves: once a fight, howls and every wolf near hits harder (Npc.Howl)

        [Header("Loot")]
        public LootEntry[] loot = Array.Empty<LootEntry>();

        [Header("Dungeon")]
        public string model;                 // Resources/Dungeon/<model> (an animated body), or "shade", "rat", "reborn_robe"
        public string talkForms;             // forms in which you can talk to it (E), comma separated, "default" for none
        public bool risesFromFloor;          // climbs up out of the floor when it spawns (the basement's waves)

        [TextArea] public string considerText;

        /// <summary>Stands on two legs (collider height, nameplate height).</summary>
        public bool UprightShape => shape == EnemyShape.Humanoid || shape == EnemyShape.Husk || shape == EnemyShape.Villager
            || shape == EnemyShape.Robed || shape == EnemyShape.Skeleton;

        public int Resist(DamageType t) => t switch
        {
            DamageType.Shock => resistShock,
            DamageType.Fire => resistFire,
            DamageType.Poison => resistPoison,
            DamageType.Nanite => resistNanite,
            _ => 0,
        };
    }
}
