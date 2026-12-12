using System.Collections.Generic;
using System.Text;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Data;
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
            AbilitiesOnSpawned(s);
        }

        void OnLogoutSystems(Session s)
        {
            CancelReadying(s);
            CombatOnGone(s);
        }

        void BeforeSaveSystems(Session s) { }

        void ServerTickSystems() { }

        void OnPlayerDiedSystems(Session s, GameObject killer)
        {
            CancelReadying(s);
            CombatOnGone(s);
        }

        void InteractSystems(Session s, IInteractable target)
        {
            if (target is Talker t) InteractTalk(s, t);
        }

        bool CommandSystems(Session s, string cmd, string[] p)
        {
            if (CombatCommand(s, cmd, p)) return true;
            if (AbilityCommand(s, cmd, p)) return true;
            return false;
        }

        partial void OnKillSystems(Session owner, List<Session> members, Npc npc)
        {
            foreach (Session m in members) LearnOnKill(m, npc);
        }

        partial void OnLevelSystems(Session s) => SendState(s);

        void OnBound(Session s, Monolith m, bool first) { }
        bool TryCollectRation(Session s, Monolith m) => false;
        (string, string) RollFlash(Session s, string zone) => (null, null);

        // Items (milestone 6)
        public void ItemAction(PlayerActions a, string verb, string slot, string arg) { }
        public void Craft(PlayerActions a, string recipeId) { }
        bool IsHotbarItem(Session s, string id) => false;
        void UseHotbarItem(Session s, string id) { }
        string LearnMaterialsText(string expertise) => "";
        bool TakeLearnMaterials(Session s, string expertise, out string missing) { missing = null; return true; }
        void FillViewMore(Session s, PlayerView v) { }

        // Story (milestone 7)
        public void IntroDone(PlayerActions a) { }
        bool EchoKnown(Session s, string id) => false;
        void UseEcho(Session s, Combatant me, AbilityDef d, Combatant target) { }
        void OnLampPlaced(Session s, Vector3 at) { }
        string TalkGreeting(Session s, Talker t) => null;
        void TalkOpenMore(Session s, Talker t, StringBuilder text, List<(string, string)> options) { }
        bool TalkChoiceMore(Session s, Talker t, string option) => false;

        bool AbilityCommand(Session s, string cmd, string[] p)
        {
            if (cmd == "ranks")
            {
                Tell(s, $"Expertise points: {ExpertisePoints(s)}. " + string.Join(", ", s.Character.ExpertiseRanks));
                Log($"ranks {s.Name}: points {ExpertisePoints(s)} {string.Join(", ", s.Character.ExpertiseRanks)} hotbar {s.Character.Hotbar}");
                return true;
            }
            if (!devMode) return false;
            if (cmd == "rank" && p.Length > 2 && int.TryParse(p[2], out int r))
            {
                s.Character.ExpertiseRanks[p[1]] = Mathf.Clamp(r, 0, MaxRank);
                EnsureHotbar(s);
                SendState(s);
                Tell(s, $"{p[1]} rank {r}.");
                return true;
            }
            if (cmd == "energy") { s.Vitals.RestoreEnergy(9999); return true; }
            return false;
        }

        /// <summary>Extra XP from non-combat sources (quests, discovery, crafting): Modern "Schooled" +10%.</summary>
        float SkillXpBonus(Session s) => s.Pc.Era.Value == "modern" ? 1.1f : 1f;
    }
}
