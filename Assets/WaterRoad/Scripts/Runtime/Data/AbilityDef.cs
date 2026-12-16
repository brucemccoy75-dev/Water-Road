using UnityEngine;

namespace WaterRoad.Data
{
    public enum AbilityTarget { Self, Enemy, Ground }

    /// <summary>
    /// One expertise ability. The numbers live here so they can be tuned in the asset; what the
    /// ability does is code on the server, chosen by id (GameServer.Abilities).
    /// </summary>
    [CreateAssetMenu(menuName = "Water Road/Ability")]
    public sealed class AbilityDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public string expertise;          // building / electronics / echo
        public int rank = 1;              // old expertise rank (kept for old assets; see level)
        public int level;                 // character level that teaches it to its class (0 = from rank)
        [Range(0, 1)] public float cost = 0.1f;   // share of the full energy pool
        public float readying;            // seconds before it fires (0 = instant)
        public float cooldown = 6f;
        public AbilityTarget target = AbilityTarget.Enemy;
        public float range = 20f;
        public DamageType damageType = DamageType.Physical;
        public int damageMin, damageMax;  // base damage at level 1, scaled by level and INT
        public float duration;            // effect seconds
        public float magnitude;           // effect strength (share)
        public float radius;              // area abilities
        public float hate;                // flat hate burst (scaled by level)
        public string iconText;           // two letters on the hotbar until there are icons
        public bool passive;              // always on once learned (Dual Wield): not used, never on the hotbar
        [TextArea] public string description;
    }
}
