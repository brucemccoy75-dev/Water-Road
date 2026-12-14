# Balance: the power curve and the item budget

Agreed with Bruce on 2026-12-12 (proposal page: "Water Road gear and power curve"). The numbers live in
`Assets/WaterRoad/Scripts/Runtime/Data/Balance.cs`; combat, health and XP read them from there.

## The goal

An even-level solo fight takes **15 to 21 seconds at every level from 1 to 50**, and the enemy would need about
**3.5 times as long** to kill you. Groups and harder pulls stay meaningful, and level 50 feels like level 5.

Assumptions behind the curve: an on-level common weapon, half of the stat points in the weapon's stat and half in
CON, an on-level common armour set, 75% of swings landing.

## The curve (L = level)

| Number | Formula |
|---|---|
| Enemy health | 28 x health scale x (1 + 0.45(L-1) + 0.017(L-1)^2) |
| Enemy damage | x (1 + 0.2(L-1) + 0.006(L-1)^2) |
| Player health | 60 + 15(L-1) + 0.2(L-1)^2 + (5 + 0.5(L-1)) per effective CON |
| Player swing damage | x (1 + 0.08(L-1)) x (1 + 3% per effective point of STR; INT for shock and other typed weapons) |
| Effective stat | (stat - 10) / (1 + (L-1)/20): a point is worth half as much at 21, a third at 41. Used for damage, health, hit, dodge, parry, crit and resist checks, so caps stay out of reach at 50 |
| Kill XP (white con) | 10 x L x (1 + 0.06 per level past 10); levels 1 to 10 unchanged |
| XP to next level | 100 x L^2 (unchanged). About 5,700 kills from 1 to 50 |
| Max level | still 10 (`Rules.MaxLevel`); raise it when the next zone lands. Ezra (10) and Greg (12) are the top bosses, and Greg's drops are item level 12 |

## The item budget

Every equippable item has an **item level**: where a player can first get it, meaning the level of the enemy that
drops it, or the level its crafting rank becomes affordable (rank r at level r(r+1)/2: rank 1 at 1, 2 at 3,
3 at 6, 4 at 10, 5 at 15, 6 at 21, 7 at 28, 8 at 36, 9 at 45). Set it in `ItemLevels` in `ContentTables.Items.cs`.

| What | On-level common | Rare |
|---|---|---|
| Weapon damage per second (average roll / delay) | 2.5 + 0.42(L-1) | x1.25 (boss drop x1.3); bows x0.8 |
| Armour, full set | 13 + 4L, split: chest 26%, legs 18%, off hand 15%, head 12%, feet 10%, hands 9%, arms 8%, back 5% | x1.3 |
| Stat points, armour and weapons | L / 6 | 1 + L / 4 |
| Stat points, neck, ring, waist, charm, implant | 1 + L / 6 | 2 + L / 4 |

**Ultra rares** (`ItemDef.ultra`, added 12-13): a few per boss at a few percent a kill. Damage and armour x1.5 of
the common budget, and 2 stat points over the rare budget. They show orange.

Every 8 points of resist count as 1 stat point. Crafts from rank 3 up (item level 6+) get the rare stat budget:
crafting them is the reward. Items may sit **20% either side** of the budget; armour budgets under 3 points are
not checked.

## Naming

Commons have plain, generic names: cloth pants, leather boots, canvas jacket, iron bar. Only rares and boss drops
get names of their own (Wolf-tooth club, Sampling arm). The world should feel mysterious, not full of named gear.

## Checking it

- **Water Road > Check Balance** logs every item against its budget and the curve at a few levels.
- **EditMode tests** (`Assets/WaterRoad/Tests/Editor/BalanceTests.cs`): the curve's fight length and survival
  ratio at every level 1 to 50, stat caps at 50, unchanged XP for 1 to 10, and every item within budget. Run them
  in Window > General > Test Runner, or `Tools\test-balance.ps1` with the project closed in the editor.

If a test fails after a content change, fix the item, or change the budget on purpose and record why here.

## Content to 50

Eight more five-level zones after the Forest (1-5), the Reborn bank (3-7), the dungeon (6-10) and the Plains (6-10), each with about 25 items: roughly 14
commons, 6 rares and a 5-piece boss set. Every slot type should get an item at least every 5 levels; Implant has
none yet, and Back, Arms and Waist are still thin (three or four items each, 12-14).
