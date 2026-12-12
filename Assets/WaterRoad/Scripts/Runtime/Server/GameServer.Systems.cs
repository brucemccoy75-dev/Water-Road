using FishNet.Object;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Where the later systems plug into the server: combat, abilities, items, quests and the
    /// story. Each hook below is filled in by the milestone that needs it.
    /// </summary>
    public sealed partial class GameServer
    {
        void OnSpawnedSystems(Session s) { }
        void OnLogoutSystems(Session s) { }
        void BeforeSaveSystems(Session s) { }
        void ServerTickSystems() { }
        void OnPlayerDiedSystems(Session s, GameObject killer) { }
        void InteractSystems(Session s, IInteractable target) { }
        bool CommandSystems(Session s, string cmd, string[] p) => false;
        void OnBound(Session s, Monolith m, bool first) { }
        bool TryCollectRation(Session s, Monolith m) => false;
        (string, string) RollFlash(Session s, string zone) => (null, null);

        public void SetTarget(PlayerActions a, NetworkObject target) { }
        public void AutoAttack(PlayerActions a, bool on) { }
        public void UseSlot(PlayerActions a, int slot) { }
        public void UseAbility(PlayerActions a, string abilityId) { }
        public void SpendStat(PlayerActions a, int stat) { }
        public void Train(PlayerActions a, string expertise) { }
        public void SetHotbar(PlayerActions a, int slot, string entry) { }
        public void ItemAction(PlayerActions a, string verb, string slot, string arg) { }
        public void Craft(PlayerActions a, string recipeId) { }
        public void DialogChoice(PlayerActions a, string talker, string option) { }
        public void IntroDone(PlayerActions a) { }
        public void SendState(PlayerActions a) { }
    }
}
