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

        void ServerTickSystems()
        {
            DawnTick();
        }

        void OnPlayerDiedSystems(Session s, GameObject killer)
        {
            CancelReadying(s);
            CombatOnGone(s);
        }

        void InteractSystems(Session s, IInteractable target)
        {
            if (target is Talker t) InteractTalk(s, t);
            else if (target is GatherNode n) Gather(s, n);
            else InteractMore(s, target);
        }

        bool CommandSystems(Session s, string cmd, string[] p)
        {
            if (CombatCommand(s, cmd, p)) return true;
            if (AbilityCommand(s, cmd, p)) return true;
            if (ItemCommand(s, cmd, p)) return true;
            if (StoryCommand(s, cmd, p)) return true;
            return false;
        }

        partial void OnKillSystems(Session owner, List<Session> members, Npc npc)
        {
            foreach (Session m in members) LearnOnKill(m, npc);
            RollLoot(owner, members, npc);
            StoryOnKill(owner, members, npc);
        }

        partial void OnLevelSystems(Session s) => SendState(s);

        void OnBound(Session s, Monolith m, bool first)
        {
            ItemsOnBound(s, m, first);
            StoryOnBound(s, m, first);
        }
        (string, string) RollFlash(Session s, string zone) => (null, null);

        void FillViewMore(Session s, PlayerView v)
        {
            FillViewItems(s, v);
            FillViewStory(s, v);
        }

        // Story (milestone 7)
        void InteractMore(Session s, IInteractable target) { }
        bool StoryCommand(Session s, string cmd, string[] p) => false;
        void StoryOnKill(Session owner, List<Session> members, Npc npc) { }
        void StoryOnBound(Session s, Monolith m, bool first) { }
        void FillViewStory(Session s, PlayerView v) { }
        void ExamineItem(Session s, ItemDef d) => Tell(s, d.description);
        void OnGotItem(Session s, string item, int count) { }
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
