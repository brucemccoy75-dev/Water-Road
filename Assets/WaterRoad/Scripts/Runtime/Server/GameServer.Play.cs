using System.Collections;
using System.Globalization;
using System.Linq;
using FishNet.Object;
using UnityEngine;
using WaterRoad.Combat;
using WaterRoad.Net;
using WaterRoad.World;

namespace WaterRoad.Server
{
    /// <summary>
    /// Milestone 3: monoliths, death and respawn, Rebirth Sickness, sitting, fall damage,
    /// chat and the slash commands (test commands only with -dev or in the editor).
    /// </summary>
    public sealed partial class GameServer
    {
        public const float RespawnDelay = 1.6f;   // the death fade on the client covers this

        // ---- Spawn / logout hooks ----

        void OnSpawned(Session s)
        {
            s.Vitals.ClearDiedListeners();   // a pooled body: drop the last session's hook (12-16)
            s.Vitals.OnDied += (v, killer) => OnPlayerDied(s, killer);
            RestoreEffects(s);
            SortBags(s.Character);
            TidyKit(s);
            s.Pc.Recompute(true);
            OnSpawnedSystems(s);
            PlaytestIn(s);
            MorningOnSpawn(s);
            Log($"{s.Name} enters {WorldLayout.BiomeName(WorldLayout.BiomeAt(s.Player.transform.position))}" +
                $" (bound: {s.Character.BoundMonolith ?? "nowhere"})");
        }

        void OnLogout(Session s) => OnLogoutSystems(s);

        static void Log(string msg) => Debug.Log("[WaterRoad] " + msg);

        // ---- Messages to players ----

        public void Tell(Session s, string text, ChatKind kind = ChatKind.System)
        {
            if (s?.Conn == null) return;
            networkManager.ServerManager.Broadcast(s.Conn, new ChatMessage { Kind = kind, Text = text });
        }

        public void Toast(Session s, string text)
        {
            if (s?.Actions == null) return;
            s.Actions.TargetToast(s.Conn, text);
            Tell(s, text);
        }

        /// <summary>Floating words over this player's head for something they got: white for loot, gold for experience (Bruce 12-15).</summary>
        public void LootPop(Session s, string text, bool xp = false)
        {
            if (s?.Actions == null || s.Conn == null || string.IsNullOrEmpty(text)) return;
            s.Actions.TargetLootPop(s.Conn, text, xp);
        }

        public void TellAll(string text, ChatKind kind = ChatKind.System, string from = null) =>
            networkManager.ServerManager.Broadcast(new ChatMessage { Kind = kind, From = from, Text = text });

        // ---- Interact ----

        public void Interact(PlayerActions a, string id)
        {
            Session s = SessionOf(a);
            if (s == null || string.IsNullOrEmpty(id)) return;
            if (id == "unstuck") { Teleport(s, RespawnPoint(s), s.Player.transform.eulerAngles.y); return; }
            if (s.Vitals.Dead.Value) return;

            IInteractable target = Interactables.Find(id);
            if (target == null) return;
            if (Flat(target.Position - s.Player.transform.position) > target.Range + 2.5f)
            {
                Tell(s, "That is too far away.");
                return;
            }

            if (id.StartsWith("monolith:")) UseMonolith(s, (Monolith)target);
            else InteractSystems(s, target);
        }

        void UseMonolith(Session s, Monolith m)
        {
            if (s.Character.BoundMonolith == m.id)
            {
                if (!HasClass(s) || (Flag(s, "kit") == null && !m.underground)) { GiveWelcomeKit(s, m); return; }
                if (GiveLateSnack(s, m)) return;
                if (!TryCollectRation(s, m)) Tell(s, $"You are already bound to {m.displayName}. It hums under your hand.");
                return;
            }
            bool first = s.Character.BoundMonolith == null;
            s.Character.BoundMonolith = m.id;
            s.Pc.BoundMonolith.Value = m.id;
            Toast(s, $"You are bound to {m.displayName}. You will wake here.");
            if (m.held) Tell(s, $"{m.heldBy} hold this stone. It takes you all the same: a stone never refuses anyone. You will wake among them.", ChatKind.Story);
            Log($"{s.Name} bound to {m.id}");
            PlaytestBind(s, m);
            OnBound(s, m, first);
            Save(s, "bind");
        }

        // ---- Sit, fall ----

        public void Sit(PlayerActions a, bool sit)
        {
            Session s = SessionOf(a);
            if (s == null) return;
            s.Vitals.SetSitting(sit);
        }

        public void Landed(PlayerActions a, float fallSpeed)
        {
            Session s = SessionOf(a);
            if (s == null || s.Vitals.Dead.Value || Monolith.InSafeZone(s.Player.transform.position)) return;
            // Owner-reported, so clamp it: a hard landing (above 14 m/s, about a 5.5 m drop) costs
            // 4% of max health per m/s over, at most 90% from one fall.
            fallSpeed = Mathf.Clamp(fallSpeed, 0f, 60f);
            if (fallSpeed <= 14f) return;
            // Into deep enough water (the plunge pool under Watch Hill's cliff): no harm done.
            Terrain land = Terrain.activeTerrain;
            if (land != null && WorldLayout.WaterLevel - land.SampleHeight(s.Player.transform.position) > 1.0f)
            {
                Tell(s, "You hit the water hard and come up gasping, but whole.", ChatKind.Story);
                return;
            }
            int dmg = Mathf.RoundToInt(s.Vitals.MaxHealth.Value * Mathf.Min(0.9f, (fallSpeed - 14f) * 0.04f));
            lastDeathCause[s] = "a fall";   // before the blow: it may be the one that kills
            s.Vitals.TakeDamage(dmg, null);
            lastDeathCause.Remove(s);
            Tell(s, $"You land hard and lose {dmg} health.", ChatKind.Combat);
        }

        readonly System.Collections.Generic.Dictionary<Session, string> lastDeathCause = new System.Collections.Generic.Dictionary<Session, string>();

        // ---- Death ----

        void OnPlayerDied(Session s, GameObject killer)
        {
            if (s.Player == null) return;
            // Under the hill is its own place for deaths and flashes, not the forest above it.
            string zone = DungeonLayout.Inside(s.Player.transform.position) ? "underground" : WorldLayout.BiomeAt(s.Player.transform.position);
            string cause = killer != null ? DisplayName(killer) : lastDeathCause.TryGetValue(s, out string c) ? c : "the world";
            lastDeathCause.Remove(s);
            PlaytestDeath(s, killer, cause);

            OnPlayerDiedSystems(s, killer);
            CrawlDeath(s, zone);
            (string flashTitle, string flashText) = RollFlash(s, zone);
            db.RecordDeath(s.Character.Id, zone, flashText != null);

            // Rebirth Sickness: -20% to all stats for level + 10 seconds, -40% if already sick.
            float sick = s.Effects.Has(EffectIds.Rebirth) ? 0.4f : 0.2f;
            Log($"{s.Name} died in {zone} to {cause}; flash: {(flashTitle ?? "none")}; sickness {sick:P0}");
            foreach (Npc g in gregs.Keys) if (g != null && g.Vitals != null && !g.Vitals.Dead.Value) Log($"  {g.DisplayName} stands at {g.Vitals.Health.Value}/{g.Vitals.MaxHealth.Value}");
            s.Actions.TargetDied(s.Conn, flashTitle ?? "", flashText ?? "");
            Tell(s, $"You were killed by {cause}.", ChatKind.Combat);
            StartCoroutine(Respawn(s, sick));
        }

        IEnumerator Respawn(Session s, float sickness)
        {
            yield return new WaitForSeconds(RespawnDelay);
            if (s.Player == null) yield break;
            // Combat effects go; rations and the sickness stay.
            s.Effects.ClearAll(e => e.Id == EffectIds.Rebirth || e.Id.StartsWith("ration_"));
            s.Effects.Add(EffectIds.Rebirth, sickness, WaterRoad.Data.Rules.RebirthSeconds(s.Character.Level));
            s.Pc.Recompute(true);
            s.Vitals.Revive(1f);
            Vector3 p = RespawnPoint(s);
            Teleport(s, p, Random.Range(0f, 360f));
            s.Vitals.RpcStoneWake();   // everyone nearby (you too) sees the body download at the stone
            Log($"{s.Name} wakes at {s.Character.BoundMonolith ?? "the riverbank"} ({p.x:F0},{p.z:F0})");
            GreetTheDead(s, p);
            CompanionStoriesOnRespawn(s);
        }

        Vector3 RespawnPoint(Session s)
        {
            Monolith m = Monolith.Find(s.Character.BoundMonolith);
            if (m != null) return m.RespawnPoint();
            NextSpawn(out Vector3 pos, out _);
            return pos;
        }

        public void Teleport(Session s, Vector3 pos, float yaw)
        {
            PlaytestMoved(s);
            string from = ZoneOf(s.Player.transform.position);
            s.Player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            s.Actions.TargetTeleport(s.Conn, pos, yaw);
            if (ZoneOf(pos) != from) ChangedZone(s);
        }

        /// <summary>The surface, or which floor under the hill.</summary>
        static string ZoneOf(Vector3 p) => WaterRoad.World.DungeonLayout.FloorAt(p)?.id ?? "surface";

        /// <summary>Stairs up or down, the hill door, the way out (Bruce 12-14): everything you left behind forgets
        /// you. Hate lists drop you (they walk home and heal), you stop fighting, and for a few seconds nothing
        /// at the other end notices you, so the guards at a stair foot don't come running the moment you appear.</summary>
        void ChangedZone(Session s)
        {
            Combatant c = CombatantOf(s);
            if (c == null) return;
            foreach (Npc n in Npc.All.ToList()) n.RemoveHate(c);
            if (c.IsServerInitialized) { c.SetTarget(null); c.Attacking.Value = false; }
            Npc.GiveArrivalGrace(c, 4f);
            Log($"{s.Name} changes zone: enemies forget them");
        }

        public static string DisplayName(GameObject go)
        {
            if (go == null) return "something";
            var pc = go.GetComponent<PlayerCharacter>();
            if (pc != null) return pc.CharacterName.Value;
            var npc = go.GetComponent<Npc>();
            if (npc != null) return string.IsNullOrEmpty(npc.NameOverride.Value) && !npc.DisplayName.StartsWith("the ") ? "a " + npc.DisplayName : npc.DisplayName;
            return go.name;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        /// <summary>Ground height under a point (terrain or anything solid).</summary>
        public static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.1f;
            return new Vector3(p.x, WorldLayout.GroundBase + 1f, p.z);
        }

        // ---- Saved effects (rations survive a logout; so does sickness) ----

        void RestoreEffects(Session s)
        {
            string saved = s.Character.SavedEffects;
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string part in saved.Split(';'))
            {
                string[] f = part.Split(':');
                if (f.Length != 3) continue;
                if (!float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float mag)) continue;
                if (!float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float secs)) continue;
                // Sickness saved under an older, longer rule never outlasts what a death gives now.
                if (f[0] == EffectIds.Rebirth) secs = Mathf.Min(secs, WaterRoad.Data.Rules.RebirthSeconds(s.Character.Level));
                if (secs > 1f) s.Effects.Add(f[0], mag, secs);
            }
        }

        void BeforeSave(Session s)
        {
            if (s.Effects == null) return;
            s.Character.SavedEffects = string.Join(";", s.Effects.All()
                .Where(e => e.Id == EffectIds.Rebirth || e.Id.StartsWith("ration_"))
                .Select(e => $"{e.Id}:{e.Magnitude.ToString(CultureInfo.InvariantCulture)}:{s.Effects.Remaining(e).ToString(CultureInfo.InvariantCulture)}"));
            BeforeSaveSystems(s);
        }

        // ---- Chat and commands ----

        public void Chat(PlayerActions a, string text)
        {
            Session s = SessionOf(a);
            if (s == null || string.IsNullOrWhiteSpace(text)) return;
            text = text.Trim();
            if (text.Length > 240) text = text.Substring(0, 240);
            if (text.StartsWith("/")) { Command(s, text); return; }
            Log($"chat {s.Name}: {text}");
            TellAll(text, ChatKind.Say, s.Name);
        }

        void Command(Session s, string line)
        {
            string[] p = line.Substring(1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) return;
            string cmd = p[0].ToLowerInvariant();
            Vector3 pos = s.Player.transform.position;
            switch (cmd)
            {
                case "help":
                    Tell(s, "Commands: /who, /where, /status, /sit, /invite name, /leave" + (devMode ? ". Test: /hurt n, /die, /heal, /tp x z, /tpm n, /level n, /xp n, /give item [n], /spawn enemy [level], /flash, /dawn, /time hh, /quest id, /kill. More: /devhelp" : "") + ". Group chat: /p text");
                    return;
                case "who":
                    Tell(s, "Playing: " + string.Join(", ", Playing.Select(x => $"{x.Name} ({x.Pc.Level.Value})")));
                    return;
                case "where":
                    Tell(s, $"({pos.x:F0}, {pos.z:F0}) in {DungeonLayout.RoomAt(pos)?.name ?? WorldLayout.BiomeName(WorldLayout.BiomeAt(pos))}");
                    return;
                case "status":
                    string fx = string.Join(", ", s.Effects.All().Select(e => $"{e.Id} {e.Magnitude:0.##} {s.Effects.Remaining(e):F0}s"));
                    string st = $"{s.Name} L{s.Pc.Level.Value} xp {s.Pc.Xp.Value} hp {s.Vitals.Health.Value}/{s.Vitals.MaxHealth.Value} en {s.Vitals.Energy.Value}/{s.Vitals.MaxEnergy.Value} " +
                                $"sit {s.Vitals.Sitting.Value} combat {s.Vitals.InCombat.Value} bound {s.Character.BoundMonolith ?? "-"} at ({pos.x:F1},{pos.y:F1},{pos.z:F1}) effects [{fx}]";
                    Log("status " + st);
                    Tell(s, st);
                    return;
                case "sit":
                    s.Vitals.SetSitting(!s.Vitals.Sitting.Value);
                    return;
            }
            if (CommandSystems(s, cmd, p)) return;
            if (!devMode) { Tell(s, "Unknown command. Try /help."); return; }

            switch (cmd)
            {
                case "hurt":
                    int n = p.Length > 1 && int.TryParse(p[1], out int v) ? v : 10;
                    lastDeathCause[s] = "a test command";
                    s.Vitals.TakeDamage(n, null);
                    lastDeathCause.Remove(s);
                    return;
                case "die":
                    lastDeathCause[s] = "a test command";
                    s.Vitals.Die(null);
                    return;
                case "heal":
                    s.Vitals.Heal(99999);
                    s.Vitals.RestoreEnergy(99999);
                    return;
                case "drain":   // /drain [n]: spend n energy (all of it without a number), e.g. to test Recharge
                {
                    int want = p.Length > 1 && int.TryParse(p[1], out int dv) ? dv : s.Vitals.Energy.Value;
                    s.Vitals.SpendEnergy(Mathf.Clamp(want, 0, s.Vitals.Energy.Value));
                    return;
                }
                case "tp":
                    if (p.Length >= 3 && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                        && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                        Teleport(s, Ground(new Vector3(x, 0, z)), s.Player.transform.eulerAngles.y);
                    return;
                case "tpto":
                {
                    Session other = sessions.Values.FirstOrDefault(o => o.Player != null && p.Length > 1 && o.Name == p[1]);
                    if (other != null) Teleport(s, other.Player.transform.position + other.Player.transform.right * 2f, 0);
                    return;
                }
                case "tpm":
                    // The free stones by number along the river (1 = the Waking Stone); a held one by id (/tpm quiet).
                    int i = p.Length > 1 && int.TryParse(p[1], out int mi) ? mi : 1;
                    var mono = p.Length > 1 && !int.TryParse(p[1], out _) ? Monolith.Find(p[1])
                        : Monolith.All.Where(m => !m.held && !m.underground).OrderBy(m => m.transform.position.x).ElementAtOrDefault(i - 1);
                    if (mono != null) Teleport(s, mono.RespawnPoint(), 0);
                    return;
            }
            Tell(s, "Unknown command. Try /help.");
        }

        // ---- Per-frame ----

        void ServerTick()
        {
            ServerTickSystems();
        }
    }
}
