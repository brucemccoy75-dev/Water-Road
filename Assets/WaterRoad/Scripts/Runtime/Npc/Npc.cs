using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.Combat;
using WaterRoad.Data;
using WaterRoad.World;

namespace WaterRoad
{
    /// <summary>
    /// An enemy (or any fighting NPC). The server runs its mind four times a second: notice,
    /// warn, attack, flank, call for help, flee to kin, leash home. Clients only draw it.
    /// Rules from the design doc: hate list (1 per damage point, switch at +10% melee / +30%
    /// ranged, Taunt forces it), leash at 60 m or 8 s without progress, full reset and immune
    /// while returning, unreachable targets reset within 3 s, never enters a monolith safe zone,
    /// camps share hate and reset together.
    /// </summary>
    public sealed partial class Npc : NetworkBehaviour
    {
        public readonly SyncVar<string> DefId = new SyncVar<string>();
        public readonly SyncVar<int> Level = new SyncVar<int>(1);
        public readonly SyncVar<string> NameOverride = new SyncVar<string>();
        /// <summary>A body other than its def's (Ezra: "cat", "robe", "golem", "woman"); null for the usual one.</summary>
        public readonly SyncVar<string> Form = new SyncVar<string>();
        /// <summary>The weapons and shield it rolled at spawn, '|'-separated item ids (see Carry).</summary>
        public readonly SyncVar<string> Carried = new SyncVar<string>("");

        public const float LeashDistance = 60f;
        public const float LeashSeconds = 8f;
        public const float UnreachableSeconds = 1.5f;

        public static readonly List<Npc> All = new List<Npc>();

        EnemyDef def;
        public EnemyDef Def => def != null ? def : (def = GameData.Get().Enemy(DefId.Value));
        public string DisplayName => !string.IsNullOrEmpty(NameOverride.Value) ? NameOverride.Value : Def != null ? Def.displayName : "something";
        public float Radius => 0.45f * (Def != null ? Def.size : 1f);
        public Stats Stats => new Stats { STR = 10 + Level.Value, CON = 10 + Level.Value, DEX = 10 + Level.Value, INT = 10, WIS = 10, LUCK = 10 };
        public Combatant Combatant { get; private set; }
        public Vitals Vitals { get; private set; }
        public StatusEffects Fx { get; private set; }

        // ---- Server state ----
        public enum State { Idle, Engaged, Fleeing, Returning, Dead }
        public State Mind { get; private set; } = State.Idle;
        public Vector3 Home;
        public NpcSpawner Spawner;
        /// <summary>From a calm spawner (the newcomers' boars): fights alone and never runs away.</summary>
        public bool Calm => Spawner != null && Spawner.calm;
        /// <summary>Low animals anywhere (level 3 and under) behave like calm ones in a fight (Bruce 12-14: running
        /// off and fetching friends is too much for a weak solo newcomer): no kin join in, no call for help,
        /// no fleeing. Wolves still hunt them (that stays on Calm, the newcomers' ground only).</summary>
        public const int MeekLevel = 3;
        public bool Meek => Calm || (Def != null && Def.animal && Level.Value <= MeekLevel);
        /// <summary>Under the hill (the Reborn dungeon): nothing there runs away (Bruce 12-14) - no fleeing when
        /// hurt, no shying from a player, no shooters backing off to keep their range.</summary>
        public bool StandsGround => DungeonLayout.Inside(Home);
        public string Camp;
        /// <summary>Summon Corpse: the Reborn's bound skeleton follows its master, fights beside it (same camp),
        /// and falls apart when the master dies. Null for everyone else.</summary>
        public Npc Master, Pet;
        /// <summary>This one learned Summon Corpse (it was given a pet once), so it raises another when its pet falls.</summary>
        public bool HadPet { get; private set; }
        /// <summary>A custom brain (the Warden) runs before the normal one; return true to skip it.</summary>
        public Func<Npc, bool> Brain;
        /// <summary>"The grey wolf", but "Greg": a named person takes no article.</summary>
        public string TheName => !string.IsNullOrEmpty(NameOverride.Value) ? DisplayName : "The " + DisplayName;

        readonly Dictionary<Combatant, float> hate = new Dictionary<Combatant, float>();
        NavMeshAgent agent;
        float nextThink, nextWander, lastProgress, unreachableSince = -1f, engagedAt;
        bool calledHelp, fled;
        Npc fleeTo;
        readonly HashSet<Combatant> warned = new HashSet<Combatant>();

        /// <summary>Server: hate snapshot when it died (for XP and loot).</summary>
        public IReadOnlyDictionary<Combatant, float> Hate => hate;

        private void Awake()
        {
            Combatant = GetComponent<Combatant>();
            Vitals = GetComponent<Vitals>();
            Fx = GetComponent<StatusEffects>();
            agent = GetComponent<NavMeshAgent>();
        }

        /// <summary>Server, before Spawn.</summary>
        /// <summary>Health multiplier set before spawning (a dungeon crawl: +10%).</summary>
        [NonSerialized] public float HealthScale = 1f;

        public void ServerSetup(EnemyDef d, int level, Vector3 home, NpcSpawner spawner, string camp, string nameOverride = null)
        {
            def = d;
            DefId.Value = d.id;
            Level.Value = level;
            NameOverride.Value = nameOverride;
            Form.Value = null;
            Brain = null;
            Home = home;
            walkingHome = false;
            patrolAt = -1;   // bodies are pooled: not the last one's beat
            Spawner = spawner;
            Camp = camp;
            Master = Pet = null;
            HadPet = false;
            nextSummon = 0f;
            howled = false;
            nextHunt = Time.time + UnityEngine.Random.Range(5f, 20f);
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            var cap = GetComponent<CapsuleCollider>();
            if (cap != null && Def != null)
            {
                float s = Def.size;
                cap.radius = 0.45f * s;
                cap.height = Def.UprightShape ? 1.8f * s : 1.1f * s;
                cap.center = new Vector3(0, cap.height / 2f, 0);
            }
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            All.Add(this);
            EnemyDef d = Def;
            RollCarried();
            ItemDef weapon = CarriedWeapon, shield = CarriedShield;
            float power = GearPower(weapon, shield);
            Combatant.Gear = new CombatGear
            {
                WeaponName = SkeletonWeapon(d)?.weapon ?? (weapon != null ? weapon.displayName.ToLowerInvariant() : Shoots ? (d.shape == EnemyShape.Robed ? "ember" : "bow")
                    : NeedsWeapon ? "fists" : d.shape == EnemyShape.Husk || d.shape == EnemyShape.Skeleton ? "hands" : "claws"),
                Min = Mathf.Max(1, Mathf.RoundToInt(d.damageMin * power)), Max = Mathf.Max(1, Mathf.RoundToInt(d.damageMax * power)), Delay = d.attackDelay,
                Range = Shoots ? d.rangedRange + 5f : 2.6f + 0.3f * d.size,
                Ranged = Shoots, Type = d.damageType,
                Armour = d.armour + (shield != null ? shield.armour : 0), Parry = d.canParry || shield != null,
                Block = shield != null ? shield.block : 0f,
            };
            Vitals.SetPools(Mathf.RoundToInt(CombatRules.NpcHealth(d, Level.Value) * HealthScale), 100, true);
            // Pooled NPCs come through here every time they are reused: subscribe once, or every kill of a reused
            // body fires Killed again (double XP, double loot: Bruce 12-16 saw two XP lines per kill).
            Vitals.OnDied -= OnDied;
            Vitals.OnDied += OnDied;
            agent.enabled = true;
            agent.Warp(transform.position);
            agent.speed = d.walkSpeed;
            agent.radius = Radius;
            agent.stoppingDistance = 0.4f;
            agent.angularSpeed = 540f;
            agent.acceleration = 20f;
            // Deep water is its own NavMesh area (World/Water.cs): eels live in it, everyone else keeps out.
            agent.areaMask = d.waterOnly ? NavMesh.AllAreas : Water.LandMask;
            nextWander = Time.time + UnityEngine.Random.Range(2f, 8f);
            NpcTalk.Attach(this);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            All.Remove(this);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (NetworkBootstrap.IsHeadless) return;
            if (!IsServerInitialized && agent != null) agent.enabled = false;
            NpcVisual.Build(this);
            NpcTalk.Attach(this);
        }

        // ---- Hate ----

        [Server]
        public void AddHate(Combatant who, float amount, bool shareWithCamp = true)
        {
            if (who == null || !who.Alive || Mind == State.Dead || Mind == State.Returning) return;
            if (who.Vitals.Protected) return;   // watching a cutscene
            if (IsCompanion) return;   // companions choose their own fights (GameServer.Companions.cs)
            // Beasts fight each other only when one hunts the other; anyone fights a player's companion that hits it.
            if (!who.IsPlayer && (who.Npc == null || !(who.Npc.IsCompanion || Feud(Def, who.Npc.Def)))) return;
            hate.TryGetValue(who, out float h);
            hate[who] = h + Mathf.Max(0.01f, amount);
            if (Mind == State.Idle) BeginFight();
            if (shareWithCamp && !Lured && !string.IsNullOrEmpty(Camp))
                foreach (Npc n in All)
                    if (n != this && n.Camp == Camp && n.Mind != State.Dead) n.AddHate(who, amount * 0.5f, false);
        }

        /// <summary>Taunt: straight to the top of the hate list plus 10%, and it must attack you for 3 s.</summary>
        [Server]
        public void Taunt(Combatant who)
        {
            float top = hate.Count > 0 ? hate.Values.Max() : 1f;
            AddHate(who, 0f);
            hate[who] = top * 1.1f + 1f;
            Fx.Add(EffectIds.Taunted, 0f, 3f, who.NetworkObject.ObjectId);
            Combatant.Engage(who);
        }

        [Server]
        public void RemoveHate(Combatant who)
        {
            if (!hate.Remove(who)) return;
            if (Combatant.TargetCombatant == who) Combatant.SetTarget(null);
        }

        /// <summary>Everyone it is fighting.</summary>
        public ICollection<Combatant> Haters => hate.Keys;

        public float HateOf(Combatant who) => hate.TryGetValue(who, out float h) ? h : 0f;

        void BeginFight()
        {
            Mind = State.Engaged;
            engagedAt = Time.time;
            balkedSince = Time.time;
            howled = false;
            lastProgress = Time.time;
            calledHelp = false;
            fled = false;
            agent.speed = Def.runSpeed;
            // Social: nearby kin join in.
            float joinRadius = Meek || Lured ? 0f : Def.social * 2f;
            if (joinRadius > 0)
                foreach (Npc n in All)
                    if (n != this && n.Mind == State.Idle && !n.Meek && n.Def != null && n.Def.group == Def.group &&
                        (n.transform.position - transform.position).sqrMagnitude < joinRadius * joinRadius)
                    {
                        Combatant top = TopHate();
                        if (top != null) n.AddHate(top, 0.5f, false);
                    }
        }

        Combatant TopHate()
        {
            Combatant best = null; float bh = -1f;
            foreach (var kv in hate) if (kv.Key != null && kv.Value > bh) { bh = kv.Value; best = kv.Key; }
            return best;
        }

        // ---- The mind ----

        private void Update()
        {
            if (!IsServerInitialized || Mind == State.Dead) return;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 0.25f;
                Think();
            }
            if (Mind == State.Engaged && agent.enabled && agent.isOnNavMesh)
            {
                Combatant t = Combatant.TargetCombatant;
                // Checked every frame, not just each think: a fast runner (a rabbit at 6.5 m/s) covers 1.6 m between
                // thinks and then slid on into the player and shoved them backwards (Bruce 12-20). It stops dead.
                if (t != null && chasingStraight && agent.hasPath && Combatant.DistanceTo(t) <= CloseIn) StopMoving();
                if (t != null && agent.remainingDistance < 0.5f)
                {
                    Vector3 to = t.transform.position - transform.position; to.y = 0;
                    if (to.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
                }
            }
        }

        /// <summary>Dev (/spawn x n root): never moves, whatever happens to it - a still target for effect looks.</summary>
        public bool DevHeld;

        void Think()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            bool held = DevHeld || Fx.Stunned || Fx.Rooted;
            agent.isStopped = held;
            // A hurt thing running away limps: 60 % of its run and never faster than 4.2 m/s, so a player
            // (7 m/s at a run) can always catch it.
            float pace = Mind == State.Idle ? Def.walkSpeed : Mind == State.Fleeing ? Mathf.Min(Def.runSpeed * FleePace, FleeTopSpeed) : Def.runSpeed;
            agent.speed = pace * (1f - Mathf.Clamp01(Def.immuneSlow ? 0f : Fx.Magnitude(EffectIds.Slow)));
            if (Brain != null && Brain(this)) return;

            switch (Mind)
            {
                case State.Returning: ThinkReturning(); break;
                case State.Idle: ThinkIdle(); break;
                case State.Fleeing: ThinkFleeing(); break;
                case State.Engaged: ThinkEngaged(held); break;
            }
        }

        void ThinkReturning()
        {
            agent.speed = Def.runSpeed;
            agent.SetDestination(Home);
            if ((transform.position - Home).sqrMagnitude < 4f || (!agent.pathPending && agent.remainingDistance < 1.5f))
            {
                Fx.Remove(EffectIds.Returning);
                Vitals.Heal(99999);
                Mind = State.Idle;
            }
        }

        void ThinkIdle()
        {
            if (Hunt()) return;
            Combatant seen = NoticePlayer(out bool warnOnly);
            if (seen != null)
            {
                if (Def.disposition == Disposition.Fearful) { if (!StandsGround) FleeFrom(seen.transform.position); return; }
                if (warnOnly)
                {
                    if (warned.Add(seen)) CombatEvents.Tell?.Invoke(seen, $"{TheName} {WarnVerb()} a warning at you.");
                }
                else
                {
                    AddHate(seen, 1f);
                    return;
                }
            }
            if (lureUntil >= 0f)
            {
                ThinkLured();
                return;
            }
            if (Lured && (transform.position - Home).sqrMagnitude < 16f) Lured = false;   // home again: one of the camp once more
            if (Master != null)
            {
                FollowMaster();
                return;
            }
            if (Pet == null && Spawner != null && Spawner.CanResummon(this) && Time.time >= nextSummon)
            {
                // Its bound dead was put down: it calls another up out of the ground.
                nextSummon = Time.time + 45f;
                Spawner.Summon(this);
            }
            if (walkingHome)
            {
                // Still idle, so they notice you on the way; but they are going somewhere.
                if (Time.time < walkHomeAfter) return;   // standing at the stone while the download plays
                agent.speed = Def.runSpeed * 0.7f;
                if (!agent.hasPath && !agent.pathPending) agent.SetDestination(Home);
                if ((transform.position - Home).sqrMagnitude < 64f) walkingHome = false;
                return;
            }
            if (Spawner != null && Spawner.patrol != null && Spawner.patrol.Length > 1)
            {
                if (!Spawner.pack || !KeepWithPack()) Patrol(Spawner.patrol);
                return;
            }
            if (Time.time >= nextWander)
            {
                nextWander = Time.time + UnityEngine.Random.Range(6f, 14f);
                // Underground they keep to their room (3 m): the dungeon's 16 m spacing only holds if a
                // wander cannot carry one into the hall a player is walking down (Bruce 12-13).
                float roam = Spawner != null && Spawner.wander >= 0f ? Spawner.wander : DungeonLayout.Inside(Home) ? 3f : 9f;
                if (roam < 0.5f)
                {
                    // A post they keep (Greg's town, the Reborn's guards): back to it, and stand.
                    if ((transform.position - Home).sqrMagnitude > 2.25f && NavMesh.SamplePosition(Home, out NavMeshHit back, 3f, Mask)) agent.SetDestination(back.position);
                    return;
                }
                Vector2 r = UnityEngine.Random.insideUnitCircle * roam;
                Vector3 p = Home + new Vector3(r.x, 0, r.y);
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, Mask) && !Monolith.InSafeZone(hit.position) && (!Def.waterOnly || InRiver(hit.position, 0f)))
                    agent.SetDestination(hit.position);
            }
        }

        // ---- A beat (Bruce 12-14) ----
        // A patroller walks its spawner's points in order, round and round. Its home moves with it (the last
        // point it passed), so a fight anywhere on the beat leashes from there and it picks the beat up again.

        int patrolAt = -1;

        void Patrol(Vector3[] beat)
        {
            agent.speed = Def.walkSpeed;
            if (patrolAt < 0 || patrolAt >= beat.Length)
            {
                // Start at the point nearest where it stands, heading on to the next.
                float best = float.MaxValue;
                for (int i = 0; i < beat.Length; i++)
                {
                    float d = (beat[i] - transform.position).sqrMagnitude;
                    if (d < best) { best = d; patrolAt = i; }
                }
            }
            Vector3 to = beat[patrolAt];
            Vector3 flat = to - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude < 4f)
            {
                Home = to;
                patrolAt = (patrolAt + 1) % beat.Length;
                to = beat[patrolAt];
                if (NavMesh.SamplePosition(to, out NavMeshHit next, 3f, Mask)) agent.SetDestination(next.position);
                return;
            }
            Vector3 dest = agent.destination; dest.y = to.y;
            if ((!agent.hasPath && !agent.pathPending) || (dest - to).sqrMagnitude > 16f)
                if (NavMesh.SamplePosition(to, out NavMeshHit hit, 3f, Mask)) agent.SetDestination(hit.position);
        }

        // ---- What it carries (Bruce 12-14) ----
        // Weapons and shields are rolled when it spawns, from its own loot table at the loot chances: what it
        // rolled it shows, fights with and always drops; what it did not, it has not got, and it fights with
        // its hands. The gear powers it: an armed one hits harder than a bare-handed one, a rare or ultra
        // weapon harder still, a shield adds its armour and lets it parry. So a well-armed enemy you can see
        // coming is a harder fight with a sure prize.

        /// <summary>Kinds that fight with something in their hands (people and skeletons). Beasts don't.</summary>
        public bool NeedsWeapon => Def != null && (Def.shape == EnemyShape.Humanoid || Def.shape == EnemyShape.Robed || Def.shape == EnemyShape.Skeleton);

        /// <summary>The loot entries it may carry: a skeleton body the weapons its model holds; anyone else who
        /// needs a weapon any weapon or shield in its loot.</summary>
        public static IEnumerable<LootEntry> GearCandidates(EnemyDef d)
        {
            if (d == null || d.loot == null) yield break;
            string[] held = ModelHolds(d.model);
            GameData gd = GameData.Get();
            foreach (LootEntry e in d.loot)
            {
                if (e.chance <= 0f || string.IsNullOrEmpty(e.itemId)) continue;
                if (held != null) { if (Array.IndexOf(held, e.itemId) >= 0) yield return e; continue; }
                if (!(d.shape == EnemyShape.Humanoid || d.shape == EnemyShape.Robed || d.shape == EnemyShape.Skeleton)) continue;
                ItemDef it = gd != null ? gd.Item(e.itemId) : null;
                if (it != null && (it.slot == EquipSlot.MainHand || it.slot == EquipSlot.OffHand)) yield return e;
            }
        }

        /// <summary>The items a skeleton model can be seen holding (WorldBuilder.Dungeon); null: not one of those.</summary>
        static string[] ModelHolds(string model) => model switch
        {
            "Skeleton_Minion" => new[] { "rusted_mace" },
            "Skeleton_Warrior" => new[] { "rusted_mace", "iron_shield" },
            "Skeleton_Rogue" => new[] { "old_bow" },
            "Skeleton_Mage" => new[] { "burnt_staff" },
            "Skeleton_Town" => new[] { "rusty_sword" },
            "Skeleton_Bare" or "Skeleton_Bound" => new string[0],
            _ => null,
        };

        /// <summary>Server, at spawn: roll each weapon and shield in its loot (at most one of each hand).</summary>
        void RollCarried()
        {
            var got = new List<string>();
            bool main = false, off = false;
            GameData gd = GameData.Get();
            foreach (LootEntry e in GearCandidates(Def))
            {
                if (Level.Value < e.minLevel || UnityEngine.Random.value >= e.chance) continue;
                ItemDef it = gd.Item(e.itemId);
                bool isOff = it != null && it.slot == EquipSlot.OffHand;
                if (isOff ? off : main) continue;
                if (isOff) off = true; else main = true;
                got.Add(e.itemId);
            }
            Carried.Value = string.Join("|", got);
        }

        public bool Carries(string item) => !string.IsNullOrEmpty(item) && !string.IsNullOrEmpty(Carried.Value) && Array.IndexOf(Carried.Value.Split('|'), item) >= 0;

        IEnumerable<ItemDef> CarriedItems()
        {
            if (string.IsNullOrEmpty(Carried.Value)) yield break;
            GameData gd = GameData.Get();
            foreach (string id in Carried.Value.Split('|')) { ItemDef it = gd != null ? gd.Item(id) : null; if (it != null) yield return it; }
        }

        public ItemDef CarriedWeapon => CarriedItems().FirstOrDefault(i => i.slot == EquipSlot.MainHand);
        public ItemDef CarriedShield => CarriedItems().FirstOrDefault(i => i.slot == EquipSlot.OffHand);

        /// <summary>Server, for the loot roll: the carried items (always dropped) and whether an entry was
        /// already decided at spawn (so it is not rolled twice).</summary>
        public IEnumerable<string> CarriedIds => string.IsNullOrEmpty(Carried.Value) ? Array.Empty<string>() : Carried.Value.Split('|');
        public bool DecidedAtSpawn(LootEntry e) => GearCandidates(Def).Any(c => c.itemId == e.itemId);

        /// <summary>Shooters need a weapon in hand (an archer without its bow closes in and fights hand to hand);
        /// casters (robed ones, the skeleton mage) cast with or without one.</summary>
        public bool Shoots => Def != null && Def.behaviour == Tactic.Ranged &&
            (Def.shape == EnemyShape.Robed || Def.model == "Skeleton_Mage" || !NeedsWeapon || CarriedWeapon != null);

        /// <summary>Damage multiplier from what it carries, read off the weapon itself (Bruce 12-14: its real stats,
        /// not a flat bonus for holding one): the weapon's damage per second against an on-level common weapon's
        /// (Balance.WeaponDps at the enemy's level), held between 0.75 and 1.6. A rare is better because its numbers
        /// are. Bare hands 0.8 for a kind that needs a weapon. The shield's armour and block go in as they are.</summary>
        public float GearPower(ItemDef weapon, ItemDef shield)
        {
            if (!NeedsWeapon) return 1f;
            if (weapon == null) return Def.behaviour == Tactic.Ranged && Shoots ? 0.9f : 0.8f;
            float onLevel = Balance.WeaponDps(Mathf.Max(1, Level.Value));
            return Mathf.Clamp(weapon.Dps / Mathf.Max(0.5f, onLevel), 0.75f, 1.6f);
        }

        /// <summary>Its carried gear is a rare (or an ultra): worth a second look (the nameplate says so).</summary>
        public bool CarriesRare => CarriedItems().Any(i => i.rare || i.ultra);

        /// <summary>What a skeleton holds, as the gear name and the combat line's verb: "The skeleton guard clubs
        /// you for 5." Null for the rest.</summary>
        public (string weapon, string hits)? SkeletonWeapon(EnemyDef d)
        {
            if (d == null) return null;
            (string weapon, string hits, string item)? w = d.model switch
            {
                "Skeleton_Minion" or "Skeleton_Warrior" => ("rusted mace", "clubs you", "rusted_mace"),
                "Skeleton_Rogue" => ("old bow", "shoots you", "old_bow"),
                "Skeleton_Mage" => ("burnt staff", "sears you with its staff", "burnt_staff"),
                "Skeleton_Town" => ("rusty sword", "slashes you", "rusty_sword"),
                "Skeleton_Bare" or "Skeleton_Bound" => ("claws", "claws you", null),
                _ => null,
            };
            if (w == null) return null;
            // Bruce 12-14: armed only with what it carries (and will drop). Without it, bare bones.
            if (w.Value.item != null && !Carries(w.Value.item)) return ("claws", "claws you");
            return (w.Value.weapon, w.Value.hits);
        }

        /// <summary>Weapons the skeleton bodies hold, by the held object's name (WorldBuilder.Dungeon), as the
        /// item they stand for. Null: a stand-in nobody drops (KayKit's axe and crossbow).</summary>
        public static string HeldItem(string objectName) => objectName switch
        {
            "mace" => "rusted_mace",
            "bow" => "old_bow",
            "Skeleton_Staff" => "burnt_staff",
            "Skeleton_Blade" => "rusty_sword",
            "Skeleton_Shield_Small_A" => "iron_shield",
            "Skeleton_Axe" or "Skeleton_Crossbow" => "",
            _ => null,   // not a weapon
        };

        /// <summary>The verb of a landed hit on a player, if this kind has its own ("clubs you").</summary>
        public string HitPhrase => SkeletonWeapon(Def)?.hits;

        string WarnVerb() => Def.shape switch
        {
            EnemyShape.Boar => "snorts",
            EnemyShape.Wolf or EnemyShape.Stalker or EnemyShape.Bear => "growls",
            EnemyShape.Deer => "stamps",
            EnemyShape.Rabbit => "thumps",
            EnemyShape.Humanoid => "shouts",
            EnemyShape.Skeleton => "rattles",
            _ => "hisses",
        };

        /// <summary>Hostile: attack inside the notice range. Wary: warn there, attack at half of it.</summary>
        /// <summary>Players who just came up or down the stairs, unnoticed until the time given (GameServer.ChangedZone).</summary>
        static readonly Dictionary<Combatant, float> arrivalGrace = new Dictionary<Combatant, float>();
        public static void GiveArrivalGrace(Combatant who, float seconds) { if (who != null) arrivalGrace[who] = Time.time + seconds; }
        static bool InArrivalGrace(Combatant c) => c != null && arrivalGrace.TryGetValue(c, out float until) && Time.time < until;

        Combatant NoticePlayer(out bool warnOnly)
        {
            warnOnly = false;
            if (Def.disposition == Disposition.Neutral || Def.disposition == Disposition.Friendly) return null;
            float range = 6f + Def.aggression * 1.5f;
            Combatant best = null; float bestD = float.MaxValue;
            foreach (Combatant c in PlayerCombatants())
            {
                if (!c.Alive || c.Vitals.Protected || Monolith.InSafeZone(c.transform.position) || InArrivalGrace(c)) continue;
                // Far weaker players are beneath notice (grey con), unless it is fearful.
                if (Def.disposition != Disposition.Fearful && CombatRules.Consider(c.Level, Level.Value) == Con.Grey) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (d >= range || d >= bestD || Combatant.WallBetween(Combatant, c)) continue;   // not through the wall of the next room
                { bestD = d; best = c; }
            }
            if (best != null && Def.disposition == Disposition.Wary) warnOnly = bestD > range * 0.5f;
            if (best != null && (WildHunter || Spawner != null && Spawner.peaceful)) warnOnly = true;   // it growls; it has easier meat
            return best;
        }

        static readonly List<Combatant> players = new List<Combatant>();
        static int playersFrame = -1;
        static List<Combatant> PlayerCombatants()
        {
            if (playersFrame == Time.frameCount) return players;
            playersFrame = Time.frameCount;
            players.Clear();
            foreach (PlayerCharacter pc in FindObjectsByType<PlayerCharacter>())
            {
                var c = pc.GetComponent<Combatant>();
                if (c != null) players.Add(c);
            }
            return players;
        }

        void ThinkEngaged(bool held)
        {
            // Forget the dead and the departed.
            foreach (Combatant c in hate.Keys.ToList())
                if (c == null || !c.Alive)
                {
                    if (c != null && !c.IsPlayer && Def.huntsAnimals) Sated();   // the kill is down: fed for a while
                    hate.Remove(c);
                }
            if (hate.Count == 0) { ResetCamp("nobody left"); return; }

            Combatant current = Combatant.TargetCombatant;
            Combatant top = TopHate();
            Combatant target = current != null && hate.ContainsKey(current) ? current : top;
            if (Fx.Has(EffectIds.Taunted))
            {
                foreach (var e in Fx.All())
                    if (e.Id == EffectIds.Taunted && NetworkManager.ServerManager.Objects.Spawned.TryGetValue(e.CasterId, out NetworkObject tn))
                    { var tc = tn.GetComponent<Combatant>(); if (tc != null && hate.ContainsKey(tc)) target = tc; }
            }
            else if (top != null && target != top)
            {
                float threshold = Shoots ? 1.3f : 1.1f;
                if (hate[top] > hate[target] * threshold) target = top;
            }
            // High cunning sometimes goes for the weakest instead (a caster or the wounded).
            if (Def.cunning >= 7 && UnityEngine.Random.value < 0.04f)
            {
                Combatant weak = hate.Keys.OrderBy(c => c.Vitals.HealthFraction).FirstOrDefault();
                if (weak != null) target = weak;
            }
            if (target != current) Combatant.Engage(target);
            else if (!Combatant.Attacking.Value) Combatant.Attacking.Value = true;

            // Leash: dragged too far from home, or no progress for too long.
            if ((transform.position - Home).magnitude > LeashDistance) { ResetCamp("leashed"); return; }
            float reach = Combatant.Gear.Range;
            // Shooters and casters need a clear line too: behind a wall they close in instead.
            bool inReach = Combatant.InReach(target, reach) && (Combatant.Gear.Ranged ? Combatant.Sees(Combatant, target) : !Combatant.WallBetween(Combatant, target));
            // Underground the halls are narrow: one waiting behind another at a door is still in the fight, so
            // close by counts as progress there (it gave up, healed and ran off home, which reads as fleeing).
            if (inReach || StandsGround && Combatant.DistanceTo(target) < 10f) lastProgress = Time.time;
            if (Time.time - lastProgress > (Feuding ? LeashSeconds * 2.5f : LeashSeconds)) { ResetCamp("gave up"); return; }

            // Never into a safe zone; an unreachable target resets it within 3 s (no free kills from a rock).
            bool unreachable = Monolith.InSafeZone(target.transform.position) || (Def.waterOnly && !InRiver(target.transform.position, 4f));
            if (!unreachable && !inReach && !Shoots) unreachable = !CanGetAt(target, reach);
            // Standing still below someone it can't hit is the same thing, whatever the path says (Bruce 12-23: a boar
            // shot from a rock just stood there).
            // Only on a height: on the level, one waiting its turn behind the others stands still too.
            if (inReach || held || StandsGround || agent.velocity.sqrMagnitude > 0.2f || Mathf.Abs(target.transform.position.y - transform.position.y) < 1.2f) balkedSince = Time.time;
            else if (Time.time - balkedSince > 1f) unreachable = true;
            if (unreachable)
            {
                if (unreachableSince < 0) unreachableSince = Time.time;
                if (Time.time - unreachableSince > UnreachableSeconds)
                {
                    // Up onto the rock after them if there is footing beside them; else home, healed.
                    if (!Def.waterOnly && !Monolith.InSafeZone(target.transform.position) && ClimbTo(target, reach)) { unreachableSince = -1f; balkedSince = lastProgress = Time.time; return; }
                    ResetCamp("could not reach");
                    return;
                }
            }
            else unreachableSince = -1f;

            // Courage: flee to kin when badly hurt (once), then come back with them.
            float fleeAt = (10 - Def.courage) * 0.03f;
            if (!fled && !Meek && !Feuding && !StandsGround && Def.courage < 10 && Vitals.HealthFraction < fleeAt)
            {
                fled = true;
                fleeTo = NearestKin(40f);
                Mind = State.Fleeing;
                Combatant.Attacking.Value = false;
                CombatEvents.Tell?.Invoke(target, $"{TheName} turns to flee!");
                Debug.Log($"[WaterRoad] npc: {DisplayName} (lv {Level.Value}) flees at {Vitals.HealthFraction:P0}");
                return;
            }
            if (Def.howl && !howled && Time.time - engagedAt > 1.5f) Howl(target);
            // Pack: call nearby allies at 50% health.
            if (!calledHelp && !Meek && !Lured && Vitals.HealthFraction < 0.5f && (Def.behaviour == Tactic.Pack || Def.social >= 6))
            {
                calledHelp = true;
                float r = 12f + Def.social * 3f;
                int n = 0;
                foreach (Npc k in All)
                    if (k != this && k.Mind != State.Dead && !k.Meek && k.Def != null && k.Def.group == Def.group &&
                        (k.transform.position - transform.position).sqrMagnitude < r * r)
                    { k.AddHate(target, 1f, false); n++; }
                if (n > 0) CombatEvents.Tell?.Invoke(target, $"{TheName} howls for help!");
            }

            if (held || unreachable && Monolith.InSafeZone(target.transform.position)) { agent.ResetPath(); return; }
            Move(target, inReach);
        }

        void Move(Combatant target, bool inReach)
        {
            Vector3 tp = Reachable(target);
            if (Shoots)
            {
                float d = Vector3.Distance(transform.position, tp);
                if (d < 9f && !StandsGround)
                {
                    // Step back to regain range when it can; fight in melee if cornered.
                    Vector3 away = (transform.position - tp); away.y = 0;
                    Vector3 p = transform.position + away.normalized * 6f;
                    if (NavMesh.SamplePosition(p, out NavMeshHit h, 3f, Mask) && !Monolith.InSafeZone(h.position) &&
                        (h.position - Home).magnitude < LeashDistance - 5f)
                    {
                        agent.SetDestination(h.position);
                        Combatant.Gear.Range = 2.6f;
                        return;
                    }
                    Combatant.Gear.Range = 2.6f;   // cornered: melee
                }
                else Combatant.Gear.Range = Def.rangedRange + 5f;
                if (d > Def.rangedRange || !inReach) agent.SetDestination(tp);
                else agent.ResetPath();
                return;
            }

            Vector3 goal = tp;
            if (Def.behaviour == Tactic.Pack && Def.cunning >= 5)
            {
                // Circle and flank: each extra attacker takes a side or the back.
                int slot = 0;
                foreach (Npc n in All)
                {
                    if (n == this) break;
                    if (n.Mind == State.Engaged && n.Combatant.TargetCombatant == target) slot++;
                }
                if (slot > 0)
                {
                    float ang = slot % 2 == 1 ? 110f : -110f;
                    if (slot >= 3) ang = 180f;
                    Vector3 fwd = target.transform.forward; fwd.y = 0;
                    goal = tp + Quaternion.Euler(0, ang, 0) * fwd.normalized * 1.8f;
                }
            }
            if (Def.backstab > 0f && target.IsPlayer)
            {
                // Backstabbers (Greg's bandits) work round behind you, but only while you are busy with someone
                // else: face the one you fight and it stays in front (m8 tuning 12-14: Commanders that never
                // stopped circling killed a level-10 tank in about 6 s).
                bool watched = target.TargetCombatant == Combatant;
                if (!watched)
                {
                    Vector3 fwd = target.transform.forward; fwd.y = 0;
                    if (fwd.sqrMagnitude > 0.01f) goal = tp - fwd.normalized * 1.7f;
                }
            }
            chasingStraight = (goal - tp).sqrMagnitude < 0.01f;
            // Straight at the target: stop at a comfortable melee distance, never in its face. Already standing
            // within reach it stays put until the target steps out of reach (no shuffling after every step).
            if (chasingStraight && inReach && (Combatant.DistanceTo(target) <= CloseIn || !agent.hasPath)) { StopMoving(); return; }
            if (NavMesh.SamplePosition(goal, out NavMeshHit gh, 4f, Mask) && !Monolith.InSafeZone(gh.position) && (!Def.waterOnly || InRiver(gh.position, 0f)))
                agent.SetDestination(gh.position);
        }

        /// <summary>Running straight at its target (not flanking or working round behind).</summary>
        bool chasingStraight;

        /// <summary>
        /// Where a melee attacker stops, in reach terms (Combatant.DistanceTo): inside every melee reach (2.6 m+)
        /// and a player's (2.8 m+) so both can hit, with a clear gap between the bodies so nothing pushes anyone.
        /// </summary>
        float CloseIn => Mathf.Min(Combatant.Gear.Range, 2.2f);

        /// <summary>Stop now: ResetPath alone lets the agent brake over a metre or more, into whoever it chased.</summary>
        void StopMoving()
        {
            agent.ResetPath();
            agent.velocity = Vector3.zero;
        }

        /// <summary>Where to go to get at a target. For an eel that is the bed under it: aimed at someone on a jetty, the
        /// nearest ground was the jetty, and the way there was over the bank, so it left the water and gave up.</summary>
        Vector3 Reachable(Combatant target)
        {
            Vector3 p = target.transform.position;
            if (Def.waterOnly && Terrain.activeTerrain is Terrain t && InRiver(p, 0f)) p.y = Mathf.Min(p.y, t.SampleHeight(p) + t.transform.position.y);
            return p;
        }

        /// <summary>
        /// Can it walk to somewhere it can hit the target from? A partial path still counts when it ends within
        /// reach: in the woods a player often stands where the NavMesh has a hole (between trunks, on a root,
        /// against a thicket), and demanding a complete path to that exact spot made the Reborn in the east woods
        /// "give up and head home" three seconds into every fight, which looks like running away (Bruce 12-14).
        /// </summary>
        bool CanGetAt(Combatant target, float reach)
        {
            Vector3 tp = Reachable(target);
            if (!NavMesh.SamplePosition(tp, out NavMeshHit th, 4f, Mask)) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(th.position, path) || path.status == NavMeshPathStatus.PathInvalid) return false;
            if (path.status == NavMeshPathStatus.PathComplete && (th.position - tp).sqrMagnitude < 2.5f * 2.5f) return true;
            if (path.corners.Length == 0) return false;
            Vector3 end = path.corners[path.corners.Length - 1];
            Vector3 gap = tp - end; gap.y *= 0.5f;
            return gap.magnitude - target.Radius - Radius + 0.7f <= reach + 0.3f;
        }

        float balkedSince;

        /// <summary>A scramble up: to footing within reach of the target that no path leads to (the top of a rock).</summary>
        bool ClimbTo(Combatant target, float reach)
        {
            Vector3 tp = target.transform.position;
            Vector3 toMe = transform.position - tp; toMe.y = 0f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = tp + Quaternion.Euler(0f, i * 60f, 0f) * toMe.normalized * Mathf.Max(1f, reach * 0.6f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit h, 0.9f, Mask)) continue;
                if (Mathf.Abs(h.position.y - tp.y) > 1.3f || (h.position - Home).magnitude > LeashDistance - 2f) continue;
                if (!agent.Warp(h.position)) continue;
                Debug.Log($"[WaterRoad] npc: {DisplayName} (lv {Level.Value}) climbs to {h.position:F0}");
                return true;
            }
            return false;
        }

        /// <summary>Server: knocked along the ground, without taking a step (the first Spark, GameServer.Tutorial.cs).</summary>
        public void Shove(Vector3 by)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(by);
        }

        // ---- Bait (the Warrior's skill, Bruce 12-14) ----
        // A coin tossed near an idle enemy: it walks over alone to look, stands over it a few seconds and goes
        // home. While lured it fights alone: no camp shares its hate, no kin join, no call for help, and a reset
        // takes only it home. That is the split: pull one of a pair while the other stays at its post.

        /// <summary>Walking to a bait, or come away from its camp after one: fights on its own.</summary>
        public bool Lured { get; private set; }
        Vector3 lureSpot;
        float lureUntil = -1f, lureLookUntil = -1f;

        /// <summary>Can it be baited now (idle, its own mind, not a pet)?</summary>
        public bool CanBeLured => Mind == State.Idle && Brain == null && Master == null && !Def.waterOnly;

        /// <summary>Server: send it to look at `spot`. False when it cannot be.</summary>
        public bool Lure(Vector3 spot)
        {
            if (!CanBeLured || !agent.enabled || !agent.isOnNavMesh) return false;
            if (!NavMesh.SamplePosition(spot, out NavMeshHit h, 3f, Mask)) return false;
            lureSpot = h.position;
            Lured = true;
            walkingHome = false;
            lureUntil = Time.time + 14f;
            lureLookUntil = -1f;
            agent.speed = Def.walkSpeed * 1.3f;
            agent.SetDestination(lureSpot);
            return true;
        }

        void ThinkLured()
        {
            agent.speed = Def.walkSpeed * 1.3f;
            bool there = (transform.position - lureSpot).sqrMagnitude < 2.25f || (!agent.pathPending && agent.remainingDistance < 1f);
            if (there && lureLookUntil < 0f) { lureLookUntil = Time.time + 4f; agent.ResetPath(); }
            if (lureLookUntil >= 0f)
            {
                // Looking at the coin: turn about a little.
                transform.rotation *= Quaternion.Euler(0f, 40f * 0.25f * Mathf.Sin(Time.time * 1.3f), 0f);
            }
            if (Time.time > lureUntil || (lureLookUntil >= 0f && Time.time > lureLookUntil))
            {
                // Nothing there worth having: back to its post (still alone until it gets there).
                lureUntil = -1f;
                lureLookUntil = -1f;
                walkingHome = true;
                agent.SetDestination(Home);
            }
        }

        /// <summary>Inside the river channel (eels never leave it); margin widens it for reaching onto the bank.</summary>
        int Mask => agent != null ? agent.areaMask : NavMesh.AllAreas;
        static bool InRiver(Vector3 p, float margin) => Mathf.Abs(p.z - WorldLayout.RiverZ(p.x)) < 12.5f + margin || Wilds.InPond(p, margin);

        /// <summary>Fleeing pace: a share of the run speed, capped (m/s).</summary>
        public const float FleePace = 0.6f, FleeTopSpeed = 4.2f;

        void ThinkFleeing()
        {
            Combatant target = Combatant.TargetCombatant;
            if (fleeTo != null && fleeTo.Mind != State.Dead)
            {
                agent.SetDestination(fleeTo.transform.position);
                if ((fleeTo.transform.position - transform.position).sqrMagnitude < 25f)
                {
                    // Back with friends.
                    foreach (var kv in hate) fleeTo.AddHate(kv.Key, kv.Value * 0.5f, true);
                    Mind = State.Engaged;
                    lastProgress = Time.time;
                    return;
                }
            }
            else if (target != null)
            {
                FleeFrom(target.transform.position);
                if (Vector3.Distance(target.transform.position, transform.position) > 22f || Time.time - lastProgress > LeashSeconds)
                {
                    Mind = State.Engaged;
                    lastProgress = Time.time;
                }
            }
            if ((transform.position - Home).magnitude > LeashDistance) ResetCamp("fled too far");
        }

        void FleeFrom(Vector3 threat)
        {
            Vector3 away = transform.position - threat; away.y = 0;
            Vector3 p = transform.position + away.normalized * 10f;
            if (NavMesh.SamplePosition(p, out NavMeshHit h, 5f, Mask) && !Monolith.InSafeZone(h.position)) agent.SetDestination(h.position);
        }

        Npc NearestKin(float r)
        {
            Npc best = null; float bd = r * r;
            foreach (Npc n in All)
            {
                if (n == this || n.Mind == State.Dead || n.Def == null || n.Def.group != Def.group) continue;
                float d = (n.transform.position - transform.position).sqrMagnitude;
                if (d < bd && d > 36f) { bd = d; best = n; }
            }
            return best;
        }

        /// <summary>Full reset: forget all hate, heal to full, immune until home. The whole camp goes with it.</summary>
        [Server]
        /// <summary>Stay in the fight without moving (Greg speaking the Creed, or down).</summary>
        public void Hold()
        {
            lastProgress = Time.time;
            unreachableSince = -1f;
            if (agent.enabled && agent.isOnNavMesh) agent.ResetPath();
        }

        /// <summary>One of the Chosen who woke at their stone: walk back to the camp you belong to.</summary>
        public void WalkHome(Vector3 home)
        {
            Home = home;
            walkingHome = true;
            walkHomeAfter = Time.time + 1.8f;
        }
        bool walkingHome;
        float walkHomeAfter;
        float nextSummon;

        /// <summary>A bound skeleton keeps a step behind its master's shoulder, and goes home with it.</summary>
        void FollowMaster()
        {
            if (Master == null || Master.Mind == State.Dead) return;
            Home = Master.Home;
            Vector3 mp = Master.transform.position;
            Vector3 spot = mp - Master.transform.forward * 1.6f + Master.transform.right * 1.2f;
            if ((transform.position - spot).sqrMagnitude > 2.5f * 2.5f)
            {
                agent.speed = Mathf.Max(Def.walkSpeed, Master.agent != null ? Master.agent.speed : Def.walkSpeed) * 1.15f;
                if (NavMesh.SamplePosition(spot, out NavMeshHit h, 2f, Mask)) agent.SetDestination(h.position);
            }
        }

        /// <summary>Server: a fresh pet for this master (Summon Corpse), on the same camp so they share hate.</summary>
        public void Bind(Npc pet)
        {
            if (string.IsNullOrEmpty(Camp)) Camp = "bound:" + GetInstanceID();
            pet.Camp = Camp;
            pet.Master = this;
            pet.Home = Home;
            Pet = pet;
            HadPet = true;
        }

        public void ResetCamp(string why)
        {
            bool alone = Lured;
            ResetSelf(why);
            if (alone || string.IsNullOrEmpty(Camp)) return;
            foreach (Npc n in All)
                if (n != this && n.Camp == Camp && n.Mind != State.Dead && n.Mind != State.Returning) n.ResetSelf(why);
        }

        void ResetSelf(string why)
        {
            if (hate.Count > 0) Debug.Log($"[WaterRoad] npc: {DisplayName} (lv {Level.Value}) resets: {why} at {transform.position:F0}");
            foreach (Combatant c in hate.Keys) if (c != null) CombatEvents.Tell?.Invoke(c, $"{TheName} {(why == "nobody left" ? "loses interest" : "gives up")} and heads home.");
            hate.Clear();
            warned.Clear();
            Lured = false;
            lureUntil = -1f;
            Combatant.SetTarget(null);
            Mind = State.Returning;
            Fx.ClearAll();
            Fx.Add(EffectIds.Returning, 0f, 0f);
            Vitals.Heal(99999);
            unreachableSince = -1f;
            agent.isStopped = false;
            agent.SetDestination(Home);
        }

        // ---- Death ----

        public static event Action<Npc, Combatant> Killed;   // npc, killer (top hate, may be null)

        void OnDied(Vitals v, GameObject killerGo)
        {
            Mind = State.Dead;
            Combatant.Attacking.Value = false;
            if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
            Combatant killer = killerGo != null ? killerGo.GetComponent<Combatant>() : null;
            Killed?.Invoke(this, killer);
            if (Spawner != null && Master == null) Spawner.OnDied(this);
            if (Master != null) { if (Master.Pet == this) Master.Pet = null; Master.nextSummon = Time.time + 45f; Master = null; }
            if (Pet != null)
            {
                Npc pet = Pet;
                Pet = null;
                pet.Master = null;
                if (pet.Mind != State.Dead)
                {
                    foreach (Combatant c in hate.Keys) if (c != null) CombatEvents.Tell?.Invoke(c, $"With its master dead, the {pet.DisplayName} falls apart.");
                    pet.Vitals.Die(null);
                }
            }
            // Now and then the stones take a corpse back in cyan sweeps (Bruce 12-20), a few seconds before it goes.
            // The longest sweep runs about 5 s, so a swept corpse stays a little longer before it is removed.
            bool sweep = !IsCompanion && UnityEngine.Random.value < CorpseSweepChance;
            if (sweep) Invoke(nameof(CorpseSweep), UnityEngine.Random.Range(2.4f, 3.1f));
            Invoke(nameof(Remove), sweep ? 9.5f : 8f);
        }

        /// <summary>Share of dead enemies whose corpse goes in cyan sweeps (dev: /sweeps 1 for every one).</summary>
        public static float CorpseSweepChance = 0.1f;

        void CorpseSweep()
        {
            if (IsServerInitialized && Vitals != null && Vitals.Dead.Value) Vitals.RpcCorpseSweep(UnityEngine.Random.Range(1, int.MaxValue));
        }

        void Remove()
        {
            CancelInvoke(nameof(CorpseSweep));
            if (IsServerInitialized) Despawn();
        }
    }
}
