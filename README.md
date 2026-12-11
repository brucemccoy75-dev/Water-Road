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
