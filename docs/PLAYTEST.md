# Water Road MVP playtest

Everything in the design doc's MVP is in: the valley, five monoliths, death and clue flashes, combat,
both expertises, items and crafting, the "Where Are We?" line, the Plains and the Warden.
None of it has been played by a person yet; this page is for the first session with friends.

## Setting up (Bruce's PC hosts)

1. Double-click **Water Road - Start** on the desktop: it starts the server minimised and one client.
2. For friends on the home network, run `Tools\package-client.ps1`. It zips the client to
   `Builds\WaterRoad-Client.zip` and prints this PC's address (192.168.x.x).
3. Each friend unzips it, runs `WaterRoad.exe`, types that address in "Server address" and presses Join.
4. **Windows Firewall** will ask the first time the server runs whether to allow it on private networks.
   Say yes (it needs UDP port 7770). If nobody can connect, that prompt was missed: allow
   `WaterRoadServer.exe` in Windows Security > Firewall > Allow an app.
5. **Water Road - Stop** closes the server and every client. Characters save every minute and on logout.

Up to 10 players. Groups hold 5: `/invite name`, `/join`, `/leave`.

## Keys

WASD move, mouse look, Space jump, Tab target, Q auto-attack, 1-6 hotbar, E use/talk, X sit,
C character, I bag, B make (crafting), K expertise, L Discovery Log, Enter chat, Esc closes windows.

## A suggested first session (about 90 minutes)

1. Everyone makes a character (mix Stone Age and Modern, Building and Electronics) and watches the intro.
2. Do the waking steps, bind at the Waking Stone, talk to Maud, Tomas, Oru and Dana.
3. Fight boars and wolves along the bank in a group; gather, craft a weapon; die at least once.
4. Push to the Pine Stone and the wolf den; try the Den Mother as a group.
5. If time allows, jump everyone to level 10 to try the Warden (it is the end of the line, and normal
   play to level 10 takes several sessions): the host can start the server with `-dev` in
   `Water Road - Start.bat` and use `/level 10`, `/quest where_carvings`, `/tp 1790 612`.

## What to watch for (please note it down)

- **Fun first.** When was it boring? When was it confusing in a bad way (the doc wants "a little hectic", not lost)?
- Combat pace: white-con fights should take 20-30 s and feel winnable. Wolves in packs should be scary.
- Deaths: did the dreams land? Did anyone want to die to see the next one?
- Were the hints enough without markers? Where did people get stuck?
- Did anyone notice an NPC slip without being told?
- The Warden: tuned only by bots. Three bots with no add control reach about 55% before wiping;
  a coordinated group of 4-5 level 10s should win. Say if it is too easy or too hard.
- Anything that looks broken: falling through the ground, stuck enemies, windows that don't close.
- **The woods**: did the trails feel like exploring or like rails? Too dark under the canopy? Did
  anyone get lost, and did the river sound or the minimap trails help them back? Walk up Watch Hill
  and say if the climb is worth it. Try the cliff jump into the pool.

## Known gaps (on purpose, for the MVP)

Blocked-out art (primitives), no sound, no animations, no map or quest markers, no vendors,
no corpse runs, the Implant slot is locked, languages are not in, and play is home network only.
