using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// The class choice (12-13): a new character wakes with no class. The first touch of a stone shows
    /// the two shapes, Warrior and Inventor, marks the one their era suits, and lets them take either.
    /// The welcome kit comes after the choice. Also the odd jobs Maud and Tomas give, now that nobody trains.
    /// </summary>
    public sealed partial class GameServer
    {
        const string StoneDialog = "stone:";

        /// <summary>The class choice dialog at a stone. Options: class:building, class:electronics.</summary>
        void OfferClass(Session s, Monolith m)
        {
            EraDef era = data.Era(s.Character.Era);
            string suits = Classes.Suits(era);
            string text = suits == null
                ? "The stone warms under your hand. Two shapes rise in the light. Neither pulls harder than the other."
                : "The stone warms under your hand. Two shapes rise in the light, and your hand already knows one of them.";
            var options = new List<(string, string)>();
            foreach (string id in Classes.Ids)
            {
                ExpertiseDef c = data.Expertise(id);
                if (c == null) continue;
                var first = data.abilities.Where(d => d.expertise == id && Classes.SkillLevel(d) <= 2).OrderBy(d => Classes.SkillLevel(d)).Select(d => d.displayName);
                string col = id == Classes.Warrior ? "#ff9a4a" : "#5fd8ff";
                text += $"\n\n<color={col}><b>{c.displayName}</b></color>{(suits == id ? $"  ({era.displayName} suits this)" : "")}\n{c.fightsWith} Energy: {c.energyName}. First skills: {string.Join(", ", first)}.";
                options.Add(("class:" + id, $"Take the {c.displayName}{(suits == id ? " (your era suits it)" : "")}."));
            }
            options.Add(("bye", "Not yet."));
            var sb = new System.Text.StringBuilder(text);
            foreach (var o in options) sb.Append($"\n@{o.Item1} {o.Item2}");
            s.Actions.TargetDialog(s.Conn, $"{StoneDialog}{m.id}|{m.displayName}", sb.ToString());
            Log($"{s.Name} offered a class at {m.id} (era {s.Character.Era} suits {suits ?? "either"})");
        }

        /// <summary>A choice in the stone's dialog. True if it was one.</summary>
        bool StoneChoice(Session s, string talker, string option)
        {
            if (!talker.StartsWith(StoneDialog)) return false;
            if (option == "bye") return true;
            Monolith m = Interactables.Find("monolith:" + talker.Substring(StoneDialog.Length)) as Monolith
                         ?? Interactables.All.OfType<Monolith>().FirstOrDefault(x => x.id == talker.Substring(StoneDialog.Length));
            if (m == null || s.Player == null || Vector3.Distance(m.Position, s.Player.transform.position) > m.Range + 4f) return true;
            if (!option.StartsWith("class:") || HasClass(s)) return true;
            string id = option.Substring(6);
            if (!Classes.IsClass(id)) return true;
            ChooseClass(s, id);
            GiveWelcomeKit(s, m);
            return true;
        }

        static string An(string name) => ("AEIOU".IndexOf(char.ToUpperInvariant(name[0])) >= 0 ? "an " : "a ") + name;

        void ChooseClass(Session s, string id)
        {
            ExpertiseDef c = data.Expertise(id);
            s.Character.Expertise = id;
            s.Pc.Expertise.Value = id;
            db.SetClass(s.Character.Id, id);
            EnsureHotbar(s);
            Toast(s, $"You are {An(c.displayName)}.");
            Tell(s, $"The shape settles into your hands. You are {An(c.displayName)}. Your {c.energyName} is yours now.", ChatKind.Story);
            foreach (AbilityDef d in KnownAbilities(s).Where(d => d.expertise == id))
                Tell(s, $"You know {d.displayName}: {d.description}", ChatKind.Xp);
            Tell(s, "More skills come to you as you grow. Press K to see what comes when.", ChatKind.Loot);
            Log($"{s.Name} chose class {id}");
            Save(s, "class");
            SendState(s);
        }

        // ---- Odd jobs at the Ford and the Edge (they used to be trainers) ----

        static readonly Dictionary<string, (string quest, string ask, string offer)> Jobs = new Dictionary<string, (string, string, string)>
        {
            ["builder"] = ("maud_hides", "Need a hand with anything?",
                "\"Always. Bring down four of those boars on the bank, and bring me four wood and two stone while you're about it. Hide for lashings, sinew for binding. Nothing stands up here without them.\""),
            ["tinkerer"] = ("tomas_eels", "Anything I can do for you?",
                "\"Kill three river eels, keep two of their organs, and find me two copper ore. Their bellies hold a charge. Don't ask me how I know.\""),
        };

        void WorkOpen(Session s, Talker t, List<(string, string)> options)
        {
            if (Jobs.TryGetValue(t.id, out var job) && !QuestKnown(s, job.quest)) options.Add(("job:" + t.id, job.ask));
        }

        bool WorkChoice(Session s, Talker t, string option)
        {
            if (!option.StartsWith("job:") || !Jobs.TryGetValue(t.id, out var job)) return false;
            if (QuestKnown(s, job.quest)) { TalkTo(s, t); return true; }
            Say(s, t, job.offer);
            StartQuest(s, job.quest);
            return true;
        }
    }
}
