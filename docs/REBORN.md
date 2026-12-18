# The Reborn (the R-Cult)

Design notes from Bruce, 2026-12-13. **Everything under "Hidden" is for us, not for players**: no NPC
line, item text or log entry may state it outright. Players can only piece it together (Ezra's capture,
the dungeon, clues).

## What players hear

- The far side of the river belongs to the R-Cult. The R is for **Reborn**: they think they are blessed,
  and some of them think they are gods.
- Mostly modern-era people who banded together early and found they could do things nobody should be
  able to do.
- **Purple robes, glowing red eyes** in the dark.
- They **build in metal**: homes and fences that look welded, or made of one piece. Everyone else assumes
  they found mines and advanced metalsmithing.
- **Skeletons** roam their side of the river.
- Rumour: they can raise the dead in the time between dying and waking at a stone.
- Their leader is **Ezra**, one of the very first to arrive.
- Ruth says all this in the opening (`GameServer.Opening.cs`, topic `cross`).

## Hidden

- **Ezra is not human.** She is one of a few AI NPCs in charge of the world, with access to the
  simulation. Her "magic" teachings are code in the sim.
- The red eyes are her night-vision "magic". The metal is not mined: Ezra materialises whatever is needed.
- Ezra can appear in any form and move between bodies, so it is never clear where she is.
- **Capturing Ezra** unlocks some "magic" and clues for the player.

## In the game (built 12-13)

- The far side is a **level 3 to 7 area**: acolytes, adepts and wardens on the road, at the gates and in the
  houses, and skeletons roaming the whole bank. A Reborn of level 4 or more may have a **bound skeleton** at its
  heel (Summon Corpse).
- **The town** is welded iron under the southern mountains, with the Quiet Stone (a held stone) in its square and
  the Stair Keeper guarding the stairs into the hill at the back.
- **The dungeon** under the hill has three floors (levels 6 to 10): the Cellars, the Stacks with the Librarian and
  the lab door, and the Basement, where the cat turns into Ezra. Capturing her at 5% lets each player choose Life,
  Death or Pain. Only the choice is recorded so far; the magic itself is still to be designed.
- Details and code paths: the README sections "The Reborn bank" and "The Reborn dungeon".
- **12-18 (beat 3)**: the Reborn raid the Waking Stone at the player's level 4; their tall one reads every new
  arrival's note, hunting for one. Caught, Ezra greets the player by name, quotes their note, knows how they died
  and asks about Mom's snack: strong hints, never a statement. See the README, "The story up to Ezra".
