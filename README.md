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
