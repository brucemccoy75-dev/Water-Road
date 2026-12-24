using System.Linq;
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
            StoryOnSpawned(s);
        }

        partial void StoryOnSpawned(Session s);

        void OnLogoutSystems(Session s)
        {
            PlaytestOut(s);
            SceneGone(s);
            CancelReadying(s);
            CombatOnGone(s);
            MoneyGone(s);
            CompanionsGone(s);
        }

        void BeforeSaveSystems(Session s) { }

        void ServerTickSystems()
        {
            DawnTick();
            StoryTick();
            GregTick();
            DungeonTick();
            ChosenTick();
            CompassTick();
            CurioTick();
            WildsTick();
            DrownTick();
            CompanionTick();
            RecallTick();
            MeadowFolkTick();
            ScenesTick();
            MapTick();
            PlaytestTick();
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
            else if (UseEstate(s, target) || UseHouse(s, target) || UseStairs(s, target) || TalkToNpc(s, target)) { }
            else InteractMore(s, target);
        }

        bool CommandSystems(Session s, string cmd, string[] p)
        {
            if (DevCommand(s, cmd, p)) return true;
            if (GregCommand(s, cmd)) return true;
            if (DungeonCommand(s, cmd, p)) return true;
            if (EstateCommand(s, cmd, p)) return true;
            if (CrawlCommand(s, cmd, p)) return true;
            if (CombatCommand(s, cmd, p)) return true;
            if (AbilityCommand(s, cmd, p)) return true;
            if (ItemCommand(s, cmd, p)) return true;
            if (MoneyCommand(s, cmd, p)) return true;
            if (CompanionCommand(s, cmd, p)) return true;
            if (WendzCommand(s, cmd, p)) return true;
            if (MapCommand(s, cmd, p)) return true;
            if (StoryCommand(s, cmd, p)) return true;
            return false;
        }

        partial void OnKillSystems(Session owner, List<Session> members, Npc npc)
        {
            PlaytestKill(members, npc);
            RollLoot(owner, members, npc);
            RollCoin(owner, members, npc);
            CompanionsOnKill(members, npc);
            StoryOnKill(owner, members, npc);
            DungeonOnKill(owner, members, npc);
        }

        partial void OnLevelSystems(Session s) { CompanionsOnLevel(s); SendState(s); }

        void OnBound(Session s, Monolith m, bool first)
        {
            GiveWelcomeKit(s, m);
            ItemsOnBound(s, m, first);
            StoryOnBound(s, m, first);
        }

        void FillViewMore(Session s, PlayerView v)
        {
            FillViewItems(s, v);
            FillViewStory(s, v);
            FillViewWrong(s, v);
            FillViewOpening(s, v);
            FillViewCrawl(s, v);
            FillViewMoney(s, v);
            FillViewEstate(s, v);
            FillViewHouse(s, v);
        }

        bool AbilityCommand(Session s, string cmd, string[] p)
        {
            if (cmd == "ranks" || cmd == "skills")
            {
                string cls = HasClass(s) ? data.Expertise(s.Character.Expertise).displayName : "no class yet";
                string known = string.Join(", ", KnownAbilities(s).Select(d => d.id));
                Tell(s, $"{cls}, level {s.Character.Level}. Skills: {known}.");
                Log($"skills {s.Name}: {s.Character.Expertise} L{s.Character.Level} [{known}] hotbar {s.Character.Hotbar}");
                return true;
            }
            if (!devMode) return false;
            if (cmd == "rank") { Tell(s, "There are no ranks now: skills come with levels (/level n)."); return true; }
            if (cmd == "class")   // /class building|electronics|none: set or clear the class (none = asked again at the next stone)
            {
                string id = p.Length > 1 ? p[1] : "";
                if (id == "warrior") id = Classes.Warrior;
                if (id == "inventor") id = Classes.Inventor;
                if (id == "none") id = "";
                if (id.Length > 0 && !Classes.IsClass(id)) { Tell(s, "Class: building (warrior), electronics (inventor) or none."); return true; }
                if (id.Length > 0) ChooseClass(s, id);
                else
                {
                    s.Character.Expertise = ""; s.Pc.Expertise.Value = ""; db.SetClass(s.Character.Id, "");
                    EnsureHotbar(s); SendState(s); Save(s, "class"); Tell(s, "No class. Touch a stone to choose.");
                }
                return true;
            }
            if (cmd == "energy") { s.Vitals.RestoreEnergy(9999); return true; }
            return false;
        }

        /// <summary>Extra XP from non-combat sources (quests, discovery, crafting): Modern "Schooled" +10%.</summary>
        float SkillXpBonus(Session s) => s.Pc.Era.Value == "modern" ? 1.1f : 1f;
    }
}
