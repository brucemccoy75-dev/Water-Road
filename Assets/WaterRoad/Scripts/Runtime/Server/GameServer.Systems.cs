using FishNet.Object;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Where the systems plug into the server: combat (milestone 4), abilities (5), items (6),
    /// the story (7). Each hook fans out to the systems that need it.
    /// </summary>
    public sealed partial class GameServer
    {
        void OnSpawnedSystems(Session s)
        {
            CombatOnSpawned(s);
        }

        void OnLogoutSystems(Session s)
        {
            CombatOnGone(s);
        }

        void BeforeSaveSystems(Session s) { }

        void ServerTickSystems() { }

        void OnPlayerDiedSystems(Session s, GameObject killer)
        {
            CombatOnGone(s);
        }

        void InteractSystems(Session s, IInteractable target) { }

        bool CommandSystems(Session s, string cmd, string[] p)
        {
            if (CombatCommand(s, cmd, p)) return true;
            return false;
        }

        void OnBound(Session s, Monolith m, bool first) { }
        bool TryCollectRation(Session s, Monolith m) => false;
        (string, string) RollFlash(Session s, string zone) => (null, null);

        public void UseSlot(PlayerActions a, int slot) { }
        public void UseAbility(PlayerActions a, string abilityId) { }
        public void Train(PlayerActions a, string expertise) { }
        public void SetHotbar(PlayerActions a, int slot, string entry) { }
        public void ItemAction(PlayerActions a, string verb, string slot, string arg) { }
        public void Craft(PlayerActions a, string recipeId) { }
        public void DialogChoice(PlayerActions a, string talker, string option) { }
        public void IntroDone(PlayerActions a) { }
        public void SendState(PlayerActions a) { }

        /// <summary>Extra XP from non-combat sources (quests, discovery, crafting): Modern "Schooled" +10%.</summary>
        float SkillXpBonus(Session s) => s.Pc.Era.Value == "modern" ? 1.1f : 1f;
    }
}
