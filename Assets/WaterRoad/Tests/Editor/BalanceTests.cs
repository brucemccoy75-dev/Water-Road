using System.Linq;
using NUnit.Framework;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.Tests
{
    /// <summary>
    /// The power curve and item budget as tests (docs/BALANCE.md). Run from Window > General >
    /// Test Runner (EditMode), or Tools\test-balance.ps1. If one fails after a content change,
    /// either fix the item or change the budget on purpose and say why in docs/BALANCE.md.
    /// </summary>
    public class BalanceTests
    {
        // Assumptions behind the curve: an on-level common weapon, half of the stat points in the
        // weapon's stat and half in CON, an on-level common armour set, 75% of swings landing.
        const float Hit = 0.75f;
        const float EnemyAvgHit = 4.5f, EnemyDelay = 2.5f;   // a standard white-con enemy at level 1

        static float SecondsToKill(int L)
        {
            int stat = 10 + (L - 1) / 2;
            float dps = Balance.WeaponDps(L) * Balance.PlayerLevelScale(L) * (1f + 0.03f * Balance.EffectiveStat(stat, L)) * Hit;
            return 28f * Balance.NpcHealthFactor(L) / dps;
        }

        static float SecondsToDie(int L)
        {
            float armour = Balance.SetArmour(L);
            float mit = Mathf.Min(0.6f, armour / (armour + 40f + 12f * L));
            float dps = EnemyAvgHit / EnemyDelay * Balance.NpcDamageScale(L) * Hit * (1f - mit);
            return Balance.PlayerHealth(L, 10 + (L - 1) / 2) / dps;
        }

        [Test]
        public void FightsTake13To23SecondsAtEveryLevel()
        {
            for (int L = 1; L <= 50; L++)
                Assert.That(SecondsToKill(L), Is.InRange(13f, 23f), $"level {L}");
        }

        [Test]
        public void EnemiesNeedAboutThreeAndAHalfTimesAsLongToKillYou()
        {
            for (int L = 1; L <= 50; L++)
                Assert.That(SecondsToDie(L) / SecondsToKill(L), Is.InRange(2.8f, 4.5f), $"level {L}");
        }

        [Test]
        public void HealthAndBudgetsGrowEveryLevel()
        {
            for (int L = 2; L <= 50; L++)
            {
                Assert.Greater(Balance.PlayerHealth(L, 10), Balance.PlayerHealth(L - 1, 10), $"player health at {L}");
                Assert.Greater(Balance.NpcHealthFactor(L), Balance.NpcHealthFactor(L - 1), $"enemy health at {L}");
                Assert.Greater(Balance.WeaponDps(L), Balance.WeaponDps(L - 1), $"weapon budget at {L}");
            }
        }

        [Test]
        public void StatCapsStayOutOfReachAtFifty()
        {
            // Every stat point plus a generous 20 from gear, all in one stat.
            int stat = 10 + 49 + 20;
            float eff = Balance.EffectiveStat(stat, 50);
            Assert.Less(0.02f + 0.004f * eff, 0.15f, "dodge cap");
            Assert.Less(0.05f + 0.005f * eff, 0.4f, "crit cap");
        }

        [Test]
        public void RebirthSicknessLastsLevelPlusTenSeconds()
        {
            Assert.AreEqual(11f, Rules.RebirthSeconds(1), 0.001f);
            Assert.AreEqual(20f, Rules.RebirthSeconds(10), 0.001f);
            Assert.AreEqual(60f, Rules.RebirthSeconds(50), 0.001f);
        }

        [Test]
        public void LevelsOneToTenKeepTheirXp()
        {
            for (int L = 1; L <= 10; L++) Assert.AreEqual(10f * L, Balance.KillXpBase(L), 0.001f);
        }

        [Test]
        public void GatheringGivesAFifthOfAnEvenKill()
        {
            for (int L = 1; L <= 10; L++)
            {
                Assert.AreEqual(Balance.KillXpBase(L) / 5f, Rules.GatherXp(L, false), 0.001f);
                Assert.Less(Rules.GatherXp(L, true), Balance.KillXpBase(L), "a first gather is still less than a kill");
            }
        }

        [Test]
        public void EveryItemIsWithinBudget()
        {
            GameData data = GameData.Get();
            Assert.IsNotNull(data, "no GameData: run Water Road > Build Game Data");
            var issues = data.items.Where(i => i.Equippable).SelectMany(Balance.Check).ToList();
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }
    }
}
