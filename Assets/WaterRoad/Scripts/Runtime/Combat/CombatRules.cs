using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.Combat
{
    public enum Con { Grey, Green, Blue, White, Yellow, Red }
    public enum ResistResult { Landed, Partial, Resisted }

    /// <summary>
    /// The design doc's formulas, used by players and NPCs alike. Roll order for a swing:
    /// miss, dodge, parry, block, hit; then crit. All server-side.
    /// </summary>
    public static class CombatRules
    {
        public const float BaseHit = 0.75f;
        public const float ArmourCap = 0.6f;
        public const int NpcBaseHealth = 28;

        // ---- Numbers that scale with level ----

        // The curve itself lives in Balance (docs/BALANCE.md); these are the combat-side names for it.
        public static int NpcHealth(EnemyDef def, int level) => Mathf.Max(5, Mathf.RoundToInt(NpcBaseHealth * def.healthScale * Balance.NpcHealthFactor(level)));
        public static float NpcDamageScale(int level) => Balance.NpcDamageScale(level);
        /// <summary>Player swing multiplier: level, then 3% per effective point of the weapon's stat (STR, or INT for shock and other typed weapons).</summary>
        public static float PlayerDamageScale(int level, int stat) => Balance.PlayerLevelScale(level) * (1f + 0.03f * Balance.EffectiveStat(stat, level));

        /// <summary>Effective stat bonus over 10 for any combatant (NPC stats are scaled the same way, by their level).</summary>
        public static float Eff(Combatant c, int stat) => Balance.EffectiveStat(stat, c.Level);

        public static float HitChance(Combatant a, Combatant d)
        {
            float h = BaseHit + 0.03f * (a.Level - d.Level) + 0.005f * (Eff(a, a.Stats.DEX) - Eff(d, d.Stats.DEX));
            return Mathf.Clamp(h, 0.05f, 0.95f);
        }

        public static float DodgeChance(Combatant d) => Mathf.Clamp(0.02f + 0.004f * Eff(d, d.Stats.DEX), 0f, 0.15f);
        public static float CritChance(Combatant a) => Mathf.Clamp(0.05f + 0.005f * Eff(a, a.Stats.LUCK), 0.01f, 0.4f);

        public static float Mitigation(int armour, int attackerLevel)
        {
            if (armour <= 0) return 0f;
            return Mathf.Min(ArmourCap, armour / (armour + 40f + 12f * attackerLevel));
        }

        public static int EffectiveArmour(Combatant d)
        {
            float a = d.Gear.Armour;
            if (d.Fx != null)
            {
                if (d.Fx.Has(EffectIds.Fortify)) a *= 1.25f;
                if (d.Fx.Has(EffectIds.Warcry)) a *= 0.8f;
                a *= 1f + d.Fx.Magnitude(EffectIds.FoodDefence);
            }
            return Mathf.RoundToInt(a);
        }

        public static float BlockChance(Combatant d)
        {
            float b = d.Gear.Block;
            if (d.Fx != null)
            {
                if (d.Fx.Has(EffectIds.Brace)) b += 0.15f;
                if (d.Fx.Has(EffectIds.Warcry)) b *= 0.8f;
            }
            return Mathf.Clamp01(b);
        }

        // ---- Dual Wield (Bruce 12-15, approved math) ----

        /// <summary>The off hand's own timer is 20% slower than the weapon's delay.</summary>
        public const float OffhandDelayFactor = 1.2f;
        /// <summary>The off hand misses 10% more often.</summary>
        public const float OffhandHitPenalty = 0.10f;
        /// <summary>The off-hand weapon's stats count at half.</summary>
        public const float OffhandStatShare = 0.5f;

        /// <summary>An off-hand hit's share of a normal hit: 50%, plus 1% per 2 DEX over 10, up to +10%.</summary>
        public static float OffhandScale(int dex) => 0.5f + Mathf.Clamp(Mathf.Floor((dex - 10) / 2f) * 0.01f, 0f, 0.10f);

        // ---- Hits from behind (Bruce 12-15) ----

        /// <summary>Any melee hit from behind (the back third) lands harder, both ways: an enemy hitting a player's
        /// back, or a player hitting the back of an enemy that is busy with someone else. Backstabbers (Greg's
        /// bandits and Commanders) use their own bigger bonus instead of this one.</summary>
        public const float BehindBonus = 0.25f;

        /// <summary>Set by Swing: was the last swing a hit from behind (the server's chat lines read it)?</summary>
        public static bool LastFromBehind;

        /// <summary>The bonus for where the attacker stands: a backstabber's own (EnemyDef.backstab) or the plain
        /// from-behind bonus, whichever is bigger; 0 from the front or the sides, and for anything ranged.</summary>
        public static float BehindScale(Combatant a, Combatant d)
        {
            if (a.Gear.Ranged || !IsBehind(a.transform.position, d.transform)) return 0f;
            return Mathf.Max(BehindBonus, Backstab(a, d));
        }

        /// <summary>One auto-attack swing, resolved and applied; returns its outcome (miss, dodge, parry, block, hit, crit).
        /// offhand: the Dual Wield off-hand weapon.</summary>
        public static string Swing(Combatant a, Combatant d, bool offhand = false)
        {
            LastFromBehind = false;
            float hitChance = HitChance(a, d) - (offhand ? OffhandHitPenalty : 0f);
            if (Random.value > hitChance) return Report(a, d, "miss", 0);
            if (Random.value < DodgeChance(d)) return Report(a, d, "dodge", 0);
            if (!a.Gear.Ranged && d.Gear.Parry && Random.value < 0.04f + 0.002f * Eff(d, d.Stats.DEX)) return Report(a, d, "parry", 0);
            if (Random.value < BlockChance(d)) return Report(a, d, "block", 0);

            DamageType type = offhand ? a.Gear.OffType : a.Gear.Type;
            float roll = offhand ? Random.Range(a.Gear.OffMin, a.Gear.OffMax + 1) : Random.Range(a.Gear.Min, a.Gear.Max + 1);
            float scale = a.IsPlayer ? PlayerDamageScale(a.Level, type == DamageType.Physical ? a.Stats.STR : a.Stats.INT) : NpcDamageScale(a.Level);
            if (offhand) scale *= a.IsPlayer ? OffhandScale(a.Stats.DEX) : a.Gear.OffScale > 0f ? a.Gear.OffScale : 0.5f;
            if (a.Fx != null && a.Fx.Has(EffectIds.Warcry)) scale *= 1.3f;
            if (a.Fx != null) scale *= 1f + a.Fx.Magnitude(EffectIds.Howl);   // Pack Howl: +20 % while it lasts
            if (a.Fx != null) scale *= 1f + a.Fx.Magnitude(EffectIds.FoodAttack);
            // From behind: anyone's melee hit lands 25% harder; Greg's bandits' backstab (a knife finding the gaps) more.
            bool backstab = Backstab(a, d) > 0f;
            float behind = BehindScale(a, d);
            if (behind > 0f) scale *= 1f + behind;
            LastFromBehind = behind > 0f && !backstab;
            float dmg = roll * scale;
            bool crit = !backstab && Random.value < CritChance(a);   // a backstab is its own big hit: it never crits too
            if (crit) dmg *= 2f;
            if (type == DamageType.Physical) dmg *= 1f - Mitigation(EffectiveArmour(d), a.Level);
            else dmg = ResistedDamage(a, d, dmg, type, false);
            int taken = d.ReceiveDamage(a, Mathf.Max(1, Mathf.RoundToInt(dmg)), type);
            if (backstab && taken > 0 && d.IsPlayer) CombatEvents.Tell?.Invoke(d, $"{a.Npc.TheName} gets behind you and stabs you in the back!");
            if (LogHits && taken > 0 && d.IsPlayer && a.Npc != null)   // for the play tests (dev servers only): who hurt whom, and how hard
                Debug.Log($"[WaterRoad] hit {a.DisplayName} -> {d.DisplayName} {taken}{(crit ? " crit" : "")}{(backstab ? " BACKSTAB" : "")}, {d.Vitals.Health.Value}/{d.Vitals.MaxHealth.Value} left");
            return Report(a, d, crit ? "crit" : "hit", taken);
        }

        /// <summary>Dev servers log every NPC hit on a player (the play tests read them). Set by GameServer.</summary>
        public static bool LogHits;

        /// <summary>How much a backstabber adds from where it stands: its bonus when it is behind the
        /// defender (in its back third, IsBehind), else 0.</summary>
        public static float Backstab(Combatant a, Combatant d)
        {
            if (a.Npc == null || a.Npc.Def == null || a.Npc.Def.backstab <= 0f || a.Gear.Ranged) return 0f;
            return IsBehind(a.transform.position, d.transform) ? a.Npc.Def.backstab : 0f;
        }

        /// <summary>Is a point behind someone (more than 120 degrees off the way they face: the back third)?</summary>
        public static bool IsBehind(Vector3 p, Transform who)
        {
            Vector3 to = p - who.position; to.y = 0f;
            Vector3 fwd = who.forward; fwd.y = 0f;
            if (to.sqrMagnitude < 0.01f || fwd.sqrMagnitude < 0.01f) return false;
            return Vector3.Dot(to.normalized, fwd.normalized) < -0.5f;
        }

        static string Report(Combatant a, Combatant d, string outcome, int dmg)
        {
            if (outcome != "hit" && outcome != "crit")
            {
                if (a.Vitals != null) a.Vitals.MarkCombat();
                if (d.Vitals != null) d.Vitals.MarkCombat();
                if (d.Npc != null) d.Npc.AddHate(a, 0.5f);   // a miss still tells it who is attacking
            }
            CombatEvents.Swung?.Invoke(a, d, outcome, dmg);
            return outcome;
        }

        // ---- Resists (abilities, Echoes, typed weapons) ----

        public static int ResistValue(Combatant d, DamageType t)
        {
            int r = d.Gear.Resist(t);
            if (d.Npc != null && d.Npc.Def != null) r += d.Npc.Def.Resist(t);
            if (d.Fx != null)
            {
                if (d.Fx.Has(EffectIds.Fortify)) r = Mathf.RoundToInt(r * 1.25f) + 10;
                if (t == DamageType.Shock && d.Fx.Has(EffectIds.Lamp)) r += 15;
            }
            return r;
        }

        /// <summary>Resist check: target's resist against the attacker's level and INT (WIS for Echoes).</summary>
        public static ResistResult CheckResist(Combatant a, Combatant d, DamageType t, bool echo)
        {
            if (t == DamageType.Physical) return ResistResult.Landed;
            int mind = echo ? a.Stats.WIS : a.Stats.INT;
            float score = ResistValue(d, t) - 3f * a.Level - Balance.EffectiveStat(mind, a.Level) + 3f * d.Level;
            float full = Mathf.Clamp(score * 0.006f, 0f, 0.3f);
            float part = Mathf.Clamp(score * 0.012f, 0f, 0.5f);
            float r = Random.value;
            if (r < full) return ResistResult.Resisted;
            if (r < full + part) return ResistResult.Partial;
            return ResistResult.Landed;
        }

        public static float ResistedDamage(Combatant a, Combatant d, float dmg, DamageType t, bool echo)
        {
            if (d.Npc != null && d.Npc.Def != null && d.Npc.Def.weakTo == t && t != DamageType.Physical) dmg *= 1.5f;
            return CheckResist(a, d, t, echo) switch
            {
                ResistResult.Resisted => 0f,
                ResistResult.Partial => dmg * 0.5f,
                _ => dmg,
            };
        }

        // ---- Con colours and XP ----

        public static Con Consider(int playerLevel, int enemyLevel)
        {
            int d = enemyLevel - playerLevel;
            if (d >= 3) return Con.Red;
            if (d >= 1) return Con.Yellow;
            if (d == 0) return Con.White;
            if (d == -1) return Con.Blue;
            // Low levels have a narrow grey band, like the classics: at level 1 to 4 only far below is grey.
            int greyAt = playerLevel <= 4 ? -4 : -3;
            return d <= greyAt ? Con.Grey : Con.Green;
        }

        public static float XpMultiplier(Con c) => c switch
        {
            Con.Grey => 0f,
            Con.Green => 0.5f,
            Con.Blue => 0.8f,
            Con.White => 1f,
            Con.Yellow => 1.2f,
            _ => 1.5f,
        };

        public static Color ConColor(Con c) => c switch
        {
            Con.Grey => new Color(0.6f, 0.6f, 0.6f),
            Con.Green => new Color(0.45f, 0.85f, 0.4f),
            Con.Blue => new Color(0.4f, 0.65f, 1f),
            Con.White => new Color(0.93f, 0.95f, 0.92f),
            Con.Yellow => new Color(0.95f, 0.85f, 0.3f),
            _ => new Color32(0xB5, 0x43, 0x2F, 255),
        };

        public static string ConText(Con c) => c switch
        {
            Con.Grey => "would hardly be worth your time",
            Con.Green => "looks like an easy fight",
            Con.Blue => "looks like you would win",
            Con.White => "looks like an even fight",
            Con.Yellow => "looks like a tough fight",
            _ => "would wipe the floor with you",
        };

        public static int KillXp(int playerLevel, int enemyLevel, float xpScale) =>
            Mathf.RoundToInt(Balance.KillXpBase(enemyLevel) * XpMultiplier(Consider(playerLevel, enemyLevel)) * xpScale);
    }
}
