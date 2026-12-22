using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// What a bot playthrough writes down (run.json), saved as it goes so a crash keeps everything up
    /// to it. Tools/playthrough.ps1 turns it into the report. Plain fields: JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class PlaythroughReport
    {
        /// <summary>A part of the hour: a quest step, a walk, a dungeon floor.</summary>
        [Serializable] public sealed class Leg
        {
            public string id, title;
            public string result = "running";   // ok, assisted (the bot needed a cheat to get on), failed, skipped, running
            public string note = "";
            public float start, seconds;
            public int levelIn, levelOut, kills, deaths, xp;
        }

        /// <summary>Something wrong: exception, softlock, stuck, snag, wall (died too often), pace, bot (the bot's own limits).</summary>
        [Serializable] public sealed class Issue
        {
            public string kind, title, detail = "", leg = "", shot = "";
            public float at, x, y, z;
            public int count = 1;
        }

        [Serializable] public sealed class FightRow
        {
            public string enemy, leg, result;   // won, died, gave up, vanished
            public string skills = "";           // what was pressed, in order
            public int enemyLevel, level, attackers;
            public float at, seconds, hpStart, hpEnd;
            public bool assisted;
        }

        [Serializable] public sealed class LevelRow { public int level; public float at; public string leg; }
        [Serializable] public sealed class DeathRow { public float at, x, z; public string leg, cause; public int level; public bool assisted; }

        public string mode, cls, build, started;
        public bool finished;          // the bot got to the end of its list (whatever it found on the way)
        public bool timeUp;            // or ran out of its minutes
        public float seconds;          // play time so far
        public float walking, fighting, resting;
        public int level = 1, cheats;
        public List<Leg> legs = new List<Leg>();
        public List<Issue> issues = new List<Issue>();
        public List<FightRow> fights = new List<FightRow>();
        public List<LevelRow> levels = new List<LevelRow>();
        public List<DeathRow> deaths = new List<DeathRow>();

        /// <summary>Written beside itself and swapped in, so a crash mid-write never leaves half a file.</summary>
        public void Save(string path)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (IOException) { }   // the script is reading it this instant: the next save is seconds away
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>What the playthrough needs from the talk window: who is speaking, the replies, and picking one.</summary>
    public sealed partial class Hud
    {
        public static string OpenDialogTalker => instance != null && IsOpen(Window.Dialog) ? instance.dialogTalker : null;

        public static List<string> OpenDialogOptions()
        {
            var ids = new List<string>();
            if (OpenDialogTalker != null) foreach (var o in instance.dialogOptions) ids.Add(o.id);
            return ids;
        }

        public static void PickReply(string id) { if (instance != null) instance.ChooseDialog(id); }
        public static void CloseFlash() { if (instance != null) instance.flashShowing = false; }
    }
}
