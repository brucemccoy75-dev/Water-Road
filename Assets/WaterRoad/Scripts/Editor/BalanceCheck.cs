using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using WaterRoad.Data;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Water Road > Check Balance: every equippable item against the item budget (Balance,
    /// docs/BALANCE.md), and the power curve at a few levels. The same check runs as an EditMode
    /// test (Tests/Editor/BalanceTests.cs), so new items cannot drift off the curve unnoticed.
    /// </summary>
    public static class BalanceCheck
    {
        [MenuItem("Water Road/Check Balance")]
        public static void Run()
        {
            GameData data = GameData.Get();
            if (data == null) { Debug.LogError("[WaterRoad] no GameData: run Water Road > Build Game Data first"); return; }
            var sb = new StringBuilder("[WaterRoad] balance report\n");
            var issues = data.items.Where(i => i.Equippable).SelectMany(Balance.Check).ToList();
            foreach (ItemDef i in data.items.Where(i => i.Equippable).OrderBy(i => i.itemLevel).ThenBy(i => i.slot))
                sb.AppendLine(Balance.Line(i));
            sb.AppendLine();
            sb.AppendLine("Level  weapon DPS  set armour  player HP  enemy HP  enemy dmg x");
            foreach (int L in new[] { 1, 5, 10, 15, 20, 30, 40, 50 })
                sb.AppendLine($"{L,5}  {Balance.WeaponDps(L),10:0.0}  {Balance.SetArmour(L),10:0}  {Balance.PlayerHealth(L, 10 + (L - 1) / 2),9}  {28f * Balance.NpcHealthFactor(L),8:0}  {Balance.NpcDamageScale(L),11:0.00}");
            Debug.Log(sb.ToString());
            if (issues.Count == 0) Debug.Log("[WaterRoad] balance: every item is within budget");
            else Debug.LogWarning("[WaterRoad] balance: " + issues.Count + " item(s) off budget\n" + string.Join("\n", issues));
        }
    }
}
