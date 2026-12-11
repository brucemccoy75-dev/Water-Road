using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using WaterRoad.Data;
using WaterRoad.Net;

namespace WaterRoad.Server
{
    /// <summary>A character as the server holds it while it is played.</summary>
    public sealed class CharacterRecord
    {
        public long Id, AccountId;
        public string Name, Era, Expertise;
        public int Level = 1;
        public long Xp;
        public Stats Allocated;          // points spent from level-ups (stat choice per level)
        public string BoundMonolith;     // null until bound (milestone 3)
        public bool HasPosition;
        public Vector3 Position;
        public float Yaw;
        public Dictionary<string, int> ExpertiseRanks = new Dictionary<string, int>();

        public Stats TotalStats(GameData data)
        {
            Stats s = Stats.All(Stats.Base) + Allocated;
            EraDef era = data != null ? data.Era(Era) : null;
            return era != null ? s + era.statAdjust : s;
        }

        public CharacterSummary Summary() => new CharacterSummary { Id = Id, Name = Name, Era = Era, Expertise = Expertise, Level = Level };
    }

    /// <summary>
    /// The SQLite save file. Tables follow the design doc ("Tables in the save file").
    /// Builds: ServerData/waterroad.db next to the server exe. Editor: ServerData/ in the project.
    /// </summary>
    public sealed class SaveDatabase : IDisposable
    {
        const int SchemaVersion = 1;
        readonly Sqlite db;
        public string Path { get; }

        public SaveDatabase(string path = null)
        {
            Path = path ?? DefaultPath();
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            db = new Sqlite(Path);
            Migrate();
        }

        public static string DefaultPath()
        {
            string root = System.IO.Path.GetDirectoryName(Application.dataPath); // exe folder or project folder
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-db=", StringComparison.OrdinalIgnoreCase)) return a.Substring(4);
            return System.IO.Path.Combine(root, "ServerData", "waterroad.db");
        }

        void Migrate()
        {
            long version = (long)db.Query("PRAGMA user_version;")[0]["user_version"];
            if (version >= SchemaVersion) return;
            db.Transaction(() =>
            {
                db.Execute(@"CREATE TABLE IF NOT EXISTS accounts (
                    id INTEGER PRIMARY KEY, username TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    password_hash BLOB NOT NULL, salt BLOB NOT NULL, iterations INTEGER NOT NULL,
                    created TEXT NOT NULL, last_login TEXT);");
                db.Execute(@"CREATE TABLE IF NOT EXISTS characters (
                    id INTEGER PRIMARY KEY, account_id INTEGER NOT NULL REFERENCES accounts(id),
                    name TEXT NOT NULL UNIQUE COLLATE NOCASE, era TEXT NOT NULL, expertise TEXT NOT NULL,
                    level INTEGER NOT NULL DEFAULT 1, xp INTEGER NOT NULL DEFAULT 0,
                    str INTEGER NOT NULL DEFAULT 0, con INTEGER NOT NULL DEFAULT 0, dex INTEGER NOT NULL DEFAULT 0,
                    int INTEGER NOT NULL DEFAULT 0, wis INTEGER NOT NULL DEFAULT 0, luck INTEGER NOT NULL DEFAULT 0,
                    bound_monolith TEXT, pos_x REAL, pos_y REAL, pos_z REAL, yaw REAL,
                    created TEXT NOT NULL, last_played TEXT);");
                db.Execute(@"CREATE TABLE IF NOT EXISTS expertise_ranks (
                    character_id INTEGER NOT NULL REFERENCES characters(id), expertise TEXT NOT NULL,
                    rank INTEGER NOT NULL DEFAULT 0, points_spent INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (character_id, expertise));");
                // Later milestones; created now so the save file has the doc's shape from day one.
                db.Execute(@"CREATE TABLE IF NOT EXISTS inventory (character_id INTEGER NOT NULL REFERENCES characters(id),
                    slot TEXT NOT NULL, item_id TEXT NOT NULL, count INTEGER NOT NULL DEFAULT 1, PRIMARY KEY (character_id, slot));");
                db.Execute(@"CREATE TABLE IF NOT EXISTS memory_threads (character_id INTEGER NOT NULL REFERENCES characters(id),
                    thread_id TEXT NOT NULL, step INTEGER NOT NULL DEFAULT 0, state TEXT NOT NULL, PRIMARY KEY (character_id, thread_id));");
                db.Execute(@"CREATE TABLE IF NOT EXISTS flashes_seen (character_id INTEGER NOT NULL REFERENCES characters(id),
                    flash_id TEXT NOT NULL, seen_at TEXT NOT NULL, PRIMARY KEY (character_id, flash_id));");
                db.Execute(@"CREATE TABLE IF NOT EXISTS deaths (id INTEGER PRIMARY KEY, character_id INTEGER NOT NULL REFERENCES characters(id),
                    zone TEXT, time TEXT NOT NULL, flash_rolled INTEGER NOT NULL DEFAULT 0);");
                db.Execute(@"CREATE TABLE IF NOT EXISTS world_state (key TEXT PRIMARY KEY, value TEXT);");
                db.Execute($"PRAGMA user_version = {SchemaVersion};");
            });
        }

        static string Now() => DateTime.UtcNow.ToString("o");

        // ---- Accounts ----

        const int Iterations = 100_000;

        static byte[] Hash(string password, byte[] salt, int iterations)
        {
            using var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
            return kdf.GetBytes(32);
        }

        /// <summary>Returns the new account id, or 0 if the name is taken.</summary>
        public long CreateAccount(string username, string password)
        {
            if (db.Query("SELECT id FROM accounts WHERE username = ?;", username).Count > 0) return 0;
            byte[] salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            db.Execute("INSERT INTO accounts (username, password_hash, salt, iterations, created) VALUES (?,?,?,?,?);",
                username, Hash(password, salt, Iterations), salt, Iterations, Now());
            return db.LastInsertId;
        }

        /// <summary>Returns the account id, or 0 if the name or password is wrong.</summary>
        public long CheckLogin(string username, string password)
        {
            var rows = db.Query("SELECT id, password_hash, salt, iterations FROM accounts WHERE username = ?;", username);
            if (rows.Count == 0) return 0;
            var r = rows[0];
            byte[] expected = (byte[])r["password_hash"];
            byte[] actual = Hash(password, (byte[])r["salt"], (int)(long)r["iterations"]);
            if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return 0;
            long id = (long)r["id"];
            db.Execute("UPDATE accounts SET last_login = ? WHERE id = ?;", Now(), id);
            return id;
        }

        public string AccountName(long accountId) =>
            db.Query("SELECT username FROM accounts WHERE id = ?;", accountId) is { Count: > 0 } rows ? (string)rows[0]["username"] : null;

        // ---- Characters ----

        public bool NameTaken(string name) => db.Query("SELECT 1 FROM characters WHERE name = ?;", name).Count > 0;

        public long CreateCharacter(long accountId, string name, string era, string expertise)
        {
            long id = 0;
            db.Transaction(() =>
            {
                db.Execute("INSERT INTO characters (account_id, name, era, expertise, created) VALUES (?,?,?,?,?);",
                    accountId, name, era, expertise, Now());
                id = db.LastInsertId;
                db.Execute("INSERT INTO expertise_ranks (character_id, expertise, rank, points_spent) VALUES (?,?,0,0);", id, expertise);
            });
            return id;
        }

        public List<CharacterSummary> ListCharacters(long accountId)
        {
            var list = new List<CharacterSummary>();
            foreach (var r in db.Query("SELECT id, name, era, expertise, level FROM characters WHERE account_id = ? ORDER BY id;", accountId))
                list.Add(new CharacterSummary { Id = (long)r["id"], Name = (string)r["name"], Era = (string)r["era"], Expertise = (string)r["expertise"], Level = (int)(long)r["level"] });
            return list;
        }

        public CharacterRecord LoadCharacter(long accountId, long characterId)
        {
            var rows = db.Query("SELECT * FROM characters WHERE id = ? AND account_id = ?;", characterId, accountId);
            if (rows.Count == 0) return null;
            var r = rows[0];
            var c = new CharacterRecord
            {
                Id = characterId, AccountId = accountId,
                Name = (string)r["name"], Era = (string)r["era"], Expertise = (string)r["expertise"],
                Level = (int)(long)r["level"], Xp = (long)r["xp"],
                Allocated = new Stats
                {
                    STR = (int)(long)r["str"], CON = (int)(long)r["con"], DEX = (int)(long)r["dex"],
                    INT = (int)(long)r["int"], WIS = (int)(long)r["wis"], LUCK = (int)(long)r["luck"],
                },
                BoundMonolith = r["bound_monolith"] as string,
            };
            if (r["pos_x"] != null)
            {
                c.HasPosition = true;
                c.Position = new Vector3((float)(double)r["pos_x"], (float)(double)r["pos_y"], (float)(double)r["pos_z"]);
                c.Yaw = r["yaw"] is double y ? (float)y : 0f;
            }
            foreach (var e in db.Query("SELECT expertise, rank FROM expertise_ranks WHERE character_id = ?;", characterId))
                c.ExpertiseRanks[(string)e["expertise"]] = (int)(long)e["rank"];
            db.Execute("UPDATE characters SET last_played = ? WHERE id = ?;", Now(), characterId);
            return c;
        }

        public void SaveCharacter(CharacterRecord c)
        {
            db.Transaction(() =>
            {
                db.Execute(@"UPDATE characters SET level = ?, xp = ?, str = ?, con = ?, dex = ?, int = ?, wis = ?, luck = ?,
                    bound_monolith = ?, pos_x = ?, pos_y = ?, pos_z = ?, yaw = ? WHERE id = ?;",
                    c.Level, c.Xp, c.Allocated.STR, c.Allocated.CON, c.Allocated.DEX, c.Allocated.INT, c.Allocated.WIS, c.Allocated.LUCK,
                    c.BoundMonolith,
                    c.HasPosition ? (object)c.Position.x : null, c.HasPosition ? (object)c.Position.y : null,
                    c.HasPosition ? (object)c.Position.z : null, c.HasPosition ? (object)c.Yaw : null, c.Id);
                foreach (var kv in c.ExpertiseRanks)
                    db.Execute(@"INSERT INTO expertise_ranks (character_id, expertise, rank) VALUES (?,?,?)
                        ON CONFLICT(character_id, expertise) DO UPDATE SET rank = excluded.rank;", c.Id, kv.Key, kv.Value);
            });
        }

        public void Dispose() => db.Dispose();
    }
}
