# Water Road

Unity 6000.4.9f1 (URP) + FishNet 4.7.4. Design: the "Water Road MVP core mechanics" doc.

## Milestone 1: network skeleton

- **Water Road > Build Test Plane** rebuilds `Assets/WaterRoad/Scenes/TestPlane.unity` and the player prefab from code.
- **Water Road > Build Server and Client** writes `Builds/Server/WaterRoadServer.exe` (headless) and `Builds/Client/WaterRoad.exe`.
- `Tools/run-local-test.ps1` starts the server and two auto-walking clients, then prints what each saw.

Playing by hand: start `WaterRoadServer.exe` (or click **Host** in a client), then run `WaterRoad.exe`, type the
server PC's address and click **Join**. WASD moves, Shift runs, Space jumps, hold the right mouse button to look.
Command line: `-connect <address>`, `-port <n>` (default 7770), `-server`, `-autowalk`, `-shot <png>`.

Movement is owner-authoritative for now (NetworkTransform, client authoritative); everything that decides
outcomes (damage, XP, loot, death rolls) will be server-side, per the design doc.

## Milestone 2: character and save

- Connect, then **log in** or **create account**; pick or create a character (name, Era, Expertise).
- The server keeps everything in SQLite: `ServerData/waterroad.db` next to the server exe (in the editor, in the
  project folder; `-db=<path>` overrides). Tables follow the design doc. Passwords are PBKDF2-SHA256 hashed.
- Characters save on logout/disconnect, every 60 s, and when the server shuts down; you come back where you left.
- Eras and Expertises are assets in `Assets/WaterRoad/Data` (**Water Road > Build Game Data** writes the doc's numbers).
- `Tools/test-save.ps1 -Fresh`: two players log in, create characters, walk, quit, then log back in.
  Test switches: `-login user:pass`, `-character Name:era:expertise`, `-quitafter <s>`.

## Milestone 3: the valley, monoliths and death (first playable loop)

- **Water Road > Build World** generates `Assets/WaterRoad/Scenes/World.unity` from code and a seed: a 2000 x 800 m
  Unity Terrain with the river down the middle, the Starting Forest (west) and the Plains (east), mountains and
  invisible walls on every side, palette-coloured ground, ~4,400 trees plus shrubs and rocks, five monoliths on the
  north bank, the forest village, and a baked NavMesh. The scene, terrain and navmesh are generated, not committed;
  the build menu makes them if they are missing.
- **Monoliths**: E to bind (one bind point; binding again moves it). 30 m safe zone with fast regeneration.
- **Health and energy** (Grit or Charge by expertise), slow regen in combat, faster out of it, x3 while sitting (X).
- **Death**: the screen fades white, you wake by your bound monolith (or the riverbank if unbound) with nothing lost,
  and **Rebirth Sickness** takes 20% off every stat for 3 minutes (40% after a second death inside that window).
  Hard landings hurt. Deaths are recorded in the save file (zone, time, flash rolled) for the clue flash rules.
- **Chat**: Enter. `/help`, `/who`, `/where`, `/status`, `/sit`. A server started with `-dev` (or the editor)
  also takes test commands: `/hurt n`, `/die`, `/heal`, `/tp x z`, `/tpm n` (to monolith n).
- `Tools/test-play.ps1 -Test m3`: a dev server and two scripted bots (`-script "wait 1; say /status; walk x z; interact; ..."`)
  bind, sit, die twice, and respawn; the server log shows each step.

Design calls made where the doc is silent: health 60 + 15/level + 5 per CON over 10; energy 100 + 8/level + 2 per WIS
over 10; regen 0.85%/s out of combat, 0.15%/s in combat, 5%/s inside a safe zone; fall damage 4% of max health per m/s
over 14 m/s; a respawn restores full health and energy; rations and Rebirth Sickness survive a logout.

## Milestone 4: combat and XP

- **Enemies** are `EnemyDef` assets (Build Game Data writes them from `Editor/ContentTables.cs`): feral boar, grey wolf and river eel for the Forest; raider, raider archer, plains stalker, Husk and the Warden are defined for milestone 8. Each has stats, disposition, temperament (aggression, courage, social, cunning), immunities, resists and a consider line.
- **One NPC prefab** (`Npc`) with a server-run mind: notice range 6 + 1.5 x aggression; Wary animals warn first (boars snort) and attack at half range; grey-con players are ignored. Hate list with the doc's +10% (melee) / +30% (ranged) switch rule, Taunt forcing, cunning enemies sometimes picking the weakest. Leash at 60 m from home or 8 s without reaching the target; resets heal to full and are immune while walking home; camps (wolf packs, the den) share hate and reset together. Never enters a monolith safe zone; an unreachable target resets it in 3 s. Packs call kin at 50% health, wolves flank (sides, then the back), cowards flee to kin and come back with them. Eels never leave the river.
- **Combat** (`CombatRules`): auto-attack on the weapon delay; miss, dodge, parry, block, hit, crit in that order; armour mitigation capped at 60%; con colours from level difference. Bodies are blocked out from primitives per shape until the art pass.
- **XP**: 10 x level x con multiplier; a group splits it by level with +10% per extra member, members must be alive and within 100 m. Level up refills, gives a stat point (spend with + in the C window). Groups: `/invite Name`, `/join`, `/leave`, `/group`.
- **Spawns** in the Forest: seven boar spawners levels 1-5 rising eastward, three wolf packs levels 3-5, the wolf den (level 5 pack and the Den Mother, level 6) under the north slope at x 760, eels in the river.
- **HUD**: target frame with con colour, Tab cycles the nearest enemies in front, click to target, Q toggles auto-attack, Esc drops the target, C character window.
- Dev commands: `/xp n`, `/level n`, `/spawn id level`, `/kill`, `/npcs`.

Design calls where the doc was silent: bare hands hit 3-7 every 2.4 s (everyone starts with a real weapon from milestone 6, so this only matters unarmed); NPC health 28 x (1 + 0.85 per level), NPC damage x (1 + 0.25 per level); a dead player drops off every hate list at once.

Test: `Tools\test-play.ps1 -Test m4` - two bots group up, fight boars (XP split 6/6 for a shared kill), level up, spend stats, one fights a wolf and wins at 25/90, the other gets surrounded by a wolf pack and dies.
