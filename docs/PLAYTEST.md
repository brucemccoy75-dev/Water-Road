# Water Road playtest

How to host a session with friends and what to look at. Updated 12-14: the game now has the opening with Ruth,
Warrior and Inventor classes, the Reborn town and dungeon across the river, and Greg at the broken site. The
README has the details of each part.

## Setting up (Bruce's PC hosts)

1. Double-click **Water Road - Start** on the desktop: it starts the server minimised and one client (full
   screen; F11 switches to a window). It restarts a server that is older than the build on disk.
2. For friends on the home network, run `Tools\package-client.ps1`. It zips the client to
   `Builds\WaterRoad-Client.zip` and prints this PC's address (192.168.x.x).
3. Each friend unzips it and runs `WaterRoad.exe`. On the login screen, **Change server**, type that address,
   then type a name and password and press **Enter**. A new name makes an account on the spot.
4. **Windows Firewall** will ask the first time the server runs whether to allow it on private networks.
   Say yes (it needs UDP port 7770). If nobody can connect, that prompt was missed: allow
   `WaterRoadServer.exe` in Windows Security > Firewall > Allow an app.
5. A red banner in a client means it and the server are different builds: give the friend the new zip.
6. **Water Road - Stop** closes the server and every client. Characters save every minute and on logout.

Up to 10 players. Groups hold 5: `/invite name`, `/join`, `/leave`, `/p text` for group chat.
The login is prefilled with the test account (ggg / gggg); friends should clear it and use their own.

## Keys

WASD move, mouse look (hold the right button), Space jump, Shift run, Tab target, Q auto-attack, Esc drops the
target or closes windows, 1-6 hotbar (hover a slot for its tooltip, drag to swap), E use/talk, X sit,
C character, I gear and bag, B crafting, K skills, L Discovery Log, O interface options, Enter chat,
F11 full screen, F8 bug report. With a `-dev` server: F10 dev panel, F9 kill target, F7 heal, F6 fly.

**Something wrong? Press F8.** It takes the screenshot, asks for a note (optional), and saves your place, gear, target,
quests and the last 30 seconds of log. The game does not pause while you type.

## A suggested first session (about 90 minutes)

1. Everyone makes a character on the era timeline (mix Stone Age and Modern) and watches the intro.
2. Talk to Ruth at the Waking Stone, touch the stone, and pick a class (Warrior or Inventor; the era's suited
   one is marked). The welcome kit follows: compass, discovery book, a sealed note, clothes and a stick.
3. Hunt boars, rabbits and deer on the calm fields, collect 3 boar hides, and follow the compass to the Ford.
4. Group up for wolves and the wolf den, gather and craft, die at least once.
5. Cross at the Ford to the Reborn bank (levels 3 to 7) and look at the town from outside the gate.
6. If time allows, jump everyone to level 7-10 for the dungeon (Ezra) or 10 for Greg (normal play takes several
   sessions): start the server with `-dev` in `Water Road - Start.bat` and use `/level 10`, then `/dng 0` for the
   dungeon or `/tp 1790 612` for Greg's site.

## What to watch for (please note it down)

- After the session, open `Tools\Playtest Heatmap.bat`: where everyone died, lingered, got stuck and fought.
- **Fun first.** When was it boring? When was it confusing in a bad way (the doc wants "a little hectic", not lost)?
- Combat pace: an even-level fight should take 15-21 s and feel winnable. Wolves in packs, and their howl,
  should be scary.
- The opening: did Ruth and the compass get people moving? Did the class choice make sense?
- Deaths: did the dreams land? Did anyone want to die to see the next one? Rebirth Sickness is short now
  (level + 10 s): is it still felt?
- Were the hints enough without markers? Where did people get stuck?
- Did anyone notice a slip, or a greeter saying the same welcome twice, without being told?
- The dungeon: is it light enough to work in? Never more than two enemies on you at once (no crowd control
  yet). Did anyone find the words for the lab door? Did Ezra's forms read clearly?
- Greg: tuned only by bots. Say if he is too easy or too hard, and whether breaking his hold on the stone was clear.
- Anything that looks broken: falling through the ground, stuck enemies, windows that don't close, a nameplate
  or spell that sees through a wall.
- **The woods**: did the trails feel like exploring or like rails? Too dark under the canopy? Did the river
  sound or the minimap trails help people back? Walk up Watch Hill and try the cliff jump into the pool.

## Known gaps (on purpose, for now)

Max level is 10. Only Stone Age and Modern are playable. Little sound (the river and the dungeon only). No
quest markers, no vendors, no corpse runs, no crowd control. The Implant slot is locked, languages are not in,
Ezra's magic choice is recorded but does nothing yet, and play is home network only.
