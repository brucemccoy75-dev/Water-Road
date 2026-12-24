# Water Road

Unity 6000.4.9f1 (URP) + FishNet 4.7.4. Design: the "Water Road MVP core mechanics" doc.

This file grew milestone by milestone, so later sections change earlier ones. Where a section has been
replaced it says so at the top. In short, as of 12-14: classes are Warrior and Inventor with skills by level
(no trainers); Greg replaces the Warden, and his people are Bandits with a town on a rock past Watch Hill; the game opens with Ruth at the Waking Stone; the Reborn town and its
dungeon sit across the river. Other docs: `docs/PLAYTEST.md` (hosting a session), `docs/BALANCE.md` (the power
curve and item budget), `docs/REBORN.md` (the Reborn and Ezra, including what players are never told).

## Milestone 1: network skeleton

- **Water Road > Build Test Plane** rebuilds `Assets/WaterRoad/Scenes/TestPlane.unity` and the player prefab from code.
- **Water Road > Build Server and Client** writes `Builds/Server/WaterRoadServer.exe` (headless) and `Builds/Client/WaterRoad.exe`.
  The launcher server's save lives in `Builds/Server/ServerData/waterroad.db`: never mirror a build over `Builds/Server`. To install builds made elsewhere (a worktree), use `Tools/install-launcher-builds.ps1 -From <worktree>\Builds`, which backs the save up to `Builds/SaveBackups` and leaves `ServerData` alone.
- `Tools/run-local-test.ps1` starts the server and two auto-walking clients, then prints what each saw.

Playing by hand: start `WaterRoadServer.exe` (or click **Host** in a client), then run `WaterRoad.exe`, type the
server PC's address and click **Join**. WASD moves, Shift runs, Space jumps, hold the right mouse button to look.
Command line: `-connect <address>`, `-port <n>` (default 7770), `-server`, `-autowalk`, `-shot <png>`.

Movement is owner-authoritative for now (NetworkTransform, client authoritative); everything that decides
outcomes (damage, XP, loot, death rolls) will be server-side, per the design doc.

## Milestone 2: character and save

- Log in, pick or create a character. (Reworked 12-13: see "Login, eras and classes" below.)
- The server keeps everything in SQLite: `ServerData/waterroad.db` next to the server exe (in the editor, in the
  project folder; `-db=<path>` overrides). Tables follow the design doc. Passwords are PBKDF2-SHA256 hashed.
- Characters save on logout/disconnect, every 60 s, and when the server shuts down; you come back where you left.
- Eras and Expertises are assets in `Assets/WaterRoad/Data` (**Water Road > Build Game Data** writes the doc's numbers).
- `Tools/test-save.ps1 -Fresh`: two players log in, create characters, walk, quit, then log back in.
  Test switches: `-login user:pass`, `-character Name:era[:class]`, `-quitafter <s>`.

## Login, eras and classes (12-13 rework)

- **Login** is one screen: name and password (prefilled with the test account ggg / gggg, `ClientFlow.TestName`;
  clear before a public release) and **Enter**. It connects (this PC by default; Change server / Host here
  underneath) and logs in; a name the server doesn't know gets an account made on the spot.
- **Characters**: your people as cards; Play, or New character.
- **New character**: a name and a point on the **era timeline** (Stone Age, Bronze Age, Classical, Medieval,
  Industrial, Modern). Older is stronger, newer is smarter; every era adds +2 or +3 in total. Each stat has a
  coloured line saying what it feeds. Only Stone Age and Modern are open; the middle four show faded ("not yet
  woken") until they have death flashes. Set `playable` on the era asset to open one.
- **Classes**: Warrior (guard skills, Grit; saved id `building`) and Inventor (shock skills, Charge; saved id
  `electronics`). A new character has no class until the **first touch of a stone**, which shows both, marks the
  one their era suits (`Classes.Suits`) and lets them take either; the welcome kit follows the choice.
- **Skills come with levels**: Warrior Taunt 1, Kick 1 (instant melee hit, STR, 10 s), Brace 2, Warcry 3, Quick Wall 5, Fortify 7; Inventor Spark 1,
  Galvanic Snare 2, Lamp of Clarity 4, Arc Chain 6 (`Classes.SkillLevel`, `AbilityDef.level`). No points, no
  trainers. K shows what you know and what comes when.
- **Crafting** is open to both classes; recipes unlock at levels 1, 3 and 6 (old ranks 1, 2, 3).
- Maud and Tomas no longer train. Their old learning tasks are quests: "Hides for the Wall" and "Current in the Eels".
- **Hotbar**: hover a slot for its tooltip (what it does, cost, readying, cooldown, range); drag a slot onto another
  to swap them, like the bag (Hud.Hotbar.cs, both HUDs). Test scripts: `hover hot1`..`hover hot6`.
- **Buffs and debuffs** show as tiles above the hotbar (skill icon or two letters, time left, red edge if harmful,
  tooltip on hover): Hud.Buffs.cs.
- Dev: `/skills`, `/class building|electronics|none`. Test: `Tools\test-play.ps1 -Test classes`.

## Milestone 3: the valley, monoliths and death (first playable loop)

- **Water Road > Build World** generates `Assets/WaterRoad/Scenes/World.unity` from code and a seed: a 2000 x 800 m
  Unity Terrain with the river down the middle, the Starting Forest (west) and the Plains (east), mountains and
  invisible walls on every side, palette-coloured ground, ~4,400 trees plus shrubs and rocks, five monoliths on the
  north bank, the forest village, and a baked NavMesh. The scene, terrain and navmesh are generated, not committed;
  the build menu makes them if they are missing.
- **Monoliths**: E to bind (one bind point; binding again moves it). 30 m safe zone with fast regeneration.
- **Health and energy** (Grit or Charge by expertise), slow regen in combat, faster out of it, x3 while sitting (X).
- **Death**: the screen fades white, you wake by your bound monolith (or the riverbank if unbound) with nothing lost,
  and **Rebirth Sickness** takes 20% off every stat for level + 10 seconds (11 s at level 1, 60 s at 50) (40% after a second death inside that window).
  Hard landings hurt. Deaths are recorded in the save file (zone, time, flash rolled) for the clue flash rules.
- **Chat**: Enter. `/help`, `/who`, `/where`, `/status`, `/sit`. A server started with `-dev` (or the editor)
  also takes test commands: `/hurt n`, `/die`, `/heal`, `/tp x z`, `/tpm n` (to monolith n).
- `Tools/test-play.ps1 -Test m3`: a dev server and two scripted bots (`-script "wait 1; say /status; walk x z; interact; ..."`)
  bind, sit, die twice, and respawn; the server log shows each step.

Design calls made where the doc is silent: health 60 + 15/level + 5 per CON over 10 (since replaced by the power curve, docs/BALANCE.md); energy 100 + 8/level + 2 per WIS
over 10; regen 0.85%/s out of combat, 0.15%/s in combat, 5%/s inside a safe zone; fall damage 4% of max health per m/s
over 14 m/s; a respawn restores full health and energy; rations and Rebirth Sickness survive a logout.

## Milestone 4: combat and XP

- **Enemies** are `EnemyDef` assets (Build Game Data writes them from `Editor/ContentTables*.cs`): feral boar, grey wolf and river eel for the Forest; raider, raider archer, plains stalker and Husk for the Plains (the Warden was replaced by Greg; see the story build). Later sections add the Reborn, the dungeon's dead and the other animals. Each has stats, disposition, temperament (aggression, courage, social, cunning), immunities, resists and a consider line.
- **One NPC prefab** (`Npc`) with a server-run mind: notice range 6 + 1.5 x aggression; Wary animals warn first (boars snort) and attack at half range; grey-con players are ignored. Hate list with the doc's +10% (melee) / +30% (ranged) switch rule, Taunt forcing, cunning enemies sometimes picking the weakest. Leash at 60 m from home or 8 s without reaching the target; resets heal to full and are immune while walking home; camps (wolf packs, the den) share hate and reset together. Never enters a monolith safe zone; an unreachable target resets it in 3 s. Packs call kin at 50% health, wolves flank (sides, then the back), cowards flee to kin and come back with them. Eels never leave the river.
- **Combat** (`CombatRules`): auto-attack on the weapon delay; miss, dodge, parry, block, hit, crit in that order; armour mitigation capped at 60%; con colours from level difference. Bodies are blocked out from primitives per shape until the art pass.
- **XP**: 10 x level x con multiplier; a group splits it by level with +10% per extra member, members must be alive and within 100 m. Level up refills, gives a stat point (spend with + in the C window). Groups: `/invite Name`, `/join`, `/leave`, `/group`.
- **Spawns** in the Forest (levels since changed: boars 1-3, wolves 2-5; see "Animals"): seven boar spawners rising eastward, three wolf packs levels 3-5, the wolf den (level 5 pack and the Den Mother, level 6) under the north slope at x 760, eels in the river.
- **HUD**: target frame with con colour, Tab cycles the nearest enemies in front, click to target, Q toggles auto-attack, Esc drops the target, C character window.
- Dev commands: `/xp n`, `/level n`, `/spawn id level`, `/kill`, `/npcs`.

Design calls where the doc was silent: bare hands hit 3-7 every 2.4 s (everyone starts with a real weapon from milestone 6, so this only matters unarmed); NPC health 28 x (1 + 0.85 per level), NPC damage x (1 + 0.25 per level) (since replaced by the power curve, docs/BALANCE.md); a dead player drops off every hate list at once.

Test: `Tools\test-play.ps1 -Test m4` - two bots group up, fight boars (XP split 6/6 for a shared kill), level up, spend stats, one fights a wolf and wins at 25/90, the other gets surrounded by a wolf pack and dies.

## Milestone 5: expertise, abilities and trainers

> **Replaced 12-13** by "Login, eras and classes" above: Building is now the Warrior and Electronics the Inventor,
> skills come with levels, and there are no ranks, points or trainers. The ability mechanics below (cooldowns,
> readying, resists, Quick Wall, the Lamp) still hold.

- **Abilities** are `AbilityDef` assets with the design doc's table (cost as a share of the pool, readying, cooldown): Building has Taunt, Brace (rank 1), Warcry, Quick Wall (rank 2), Fortify (rank 3); Electronics has Spark, Galvanic Snare (rank 1), Lamp of Clarity (rank 2), Arc Chain (rank 3). The server does each one (`GameServer.Abilities.cs`): the 1.2 s global cooldown, cooldowns, readying with a CON interrupt check when hit, resist checks and immunities on control effects (full, half duration, resisted), hate bursts, Snare breaking on damage after 2 s. Quick Wall puts down a barricade that carves the navmesh for 10 s; the Lamp is a placed light that doubles energy regen and adds shock resist within 8 m for 15 s.
- **Ranks**: one expertise point per level. Ranks 1, 2, 3 cost 1, 2, 3 points and are trained at the trainer of that expertise. A level 10 character has 10 points: master one expertise (6) and reach rank 2 in the other (3), with one to spare.
- **Trainers** in the village: Maud Ashby the Builder (west, by a half-built wall) and Tomas Reyes the Tinkerer (east, at a bench of salvaged copper). Talk with E; they explain their abilities, train ranks, and teach the other expertise.
- **Learning the other expertise**: the trainer's task first (Builder: kill four feral boars; Tinkerer: kill three river eels), then it starts at rank 0 and rank 1 costs a point. Milestone 6 adds materials to the task.
- **HUD**: hotbar of six (keys 1-6, click to use), cooldown shading, a readying bar, the expertise window (K: ranks, points, put abilities on slots), the talk window.
- Dev commands: `/ranks`, `/rank expertise n`, `/energy`.

Design calls: your starting expertise is rank 1 from the start (the level 1 point), so everyone has two abilities on waking; moving more than a metre while readying cancels it; a failed readying locks that ability for 2 s; the hotbar fills itself with new abilities until you clear a slot; the trainers' learning tasks are kills until items exist.

Test: `Tools\test-play.ps1 -Test m5` - a Builder taunts and braces through a boar fight, trains rank 2, does the Tinkerer's eel task, learns Electronics and trains rank 1; an Electronics bot snares and sparks a boar, trains to rank 3, sets down a lamp and arc-chains three wolves.

## Milestone 6: loot, gear, rations, gathering and crafting

- **Items** are `ItemDef` assets (`ContentTables.Items.cs`), each unique with fixed stats (no tiers, no random rolls): 13 weapons from a sharpened stick (4-8) to the bone glaive (13-23) and a hunting bow (25 m), shields, armour for every visible slot, neck/ring/waist/charm pieces, materials, three rations, eel cells and batteries, the lean-to and the braced wall. Rare items carry a teal name and are announced to everyone when they drop.
- **Bag and gear**: 24 bag slots; 15 equipment slots (Head, Neck, Chest, Back, Arms, Hands, Waist, Legs, Feet, Main hand, Off hand, two Rings, Charm, Implant - the Implant slot stays locked). Gear feeds combat: weapon damage, delay and reach, armour, block, resists and stats. Main hand, off hand, head and chest show on your body (blocked out until the art pass). Window: I.
- **Loot** goes straight into the bag of the killer, or round robin in a group. Each enemy has a loot table (`Loot` in ContentTables), LUCK raises the chances, and the Den Mother has her own drop (two pelts and a 40% wolf-tooth club, else a talisman).
- **Dawn rations**: dawn comes every two real hours (one shared clock, `dawn_offset` in the save). Bind or touch your monolith after dawn to collect one ration; the kind rotates by dawn (XP +25%, Speed +15%, Recovery +50%, 30 minutes each). Your first bind gives one.
- **Gathering**: driftwood on the banks, reeds at the water, flint outcrops through both biomes, copper at the foot of the mountains, architect salvage at the far edge of the Plains. A node you take from is spent for you for 5 minutes and disappears on your screen; others still see it.
- **Crafting** (B): 22 recipes, unlocked by expertise rank (Building: tools, weapons, armour, the lean-to, the braced wall; Electronics: eel cells, batteries, rings, the copper baton). First craft of a recipe gives triple XP. The trainers' learning tasks now also take materials (Builder: 4 wood and 2 flint; Tinkerer: 2 copper ore and 2 eel organs).
- **Trade by hand**: target a player within 6 m and give a stack. No currency, no vendors.
- **Lean-to**: lasts 10 minutes; sitting under it heals and restores like a monolith, but does not keep enemies out.
- Dev commands: `/bag`, `/give item [n]`, `/dawn`, `/gear`, `/tpto name`.

Design calls (the doc is silent on these): loot goes straight to the bag, no corpse window; throwing an item away destroys it (no ground items); crafting works anywhere; the ration kind rotates rather than letting you choose; gather depletion lives in memory and resets on a server restart; there is no tool belt, so you gather bare-handed.

Test: `Tools\test-play.ps1 -Test m6` - a Builder gathers wood, reeds and flint, crafts and equips a sharpened stick and hide cap, collects and uses an XP ration at the monolith, gets the next dawn's speed ration, fights a boar for loot, equips a rusty sword and hands boar hides to an Electronics player, who crafts an eel cell and puts up a lean-to.

## Milestone 7: the story layer

> Parts of this were changed by the story build and the opening below: the village became three settlements (one town again since 12-24),
> Maud and Tomas no longer train, and "Where Are We?" now starts with Ruth.

- **The Earth-death intro**: a new character sees how they died, by Era (a mountain road and an invention that would not wait; the ice on the big river), then white, then the hum, then wakes on the riverbank among panicking strangers from both Eras who shout at anyone near. Space skips it.
- **Clue flashes**: 5 per Era (3 Forest, 2 Plains), played in tier order. Each death rolls 10% + 1% per LUCK over 10; after 6 deaths without one the next is a flash. A flash is a short text dream with a nod to the machine (the quilt's spiral pulses, the cake hums, the fire never flickers) and opens a Memory Thread.
- **"Where Are We?"**: find water, follow the crowd, touch the stone; then three Forest threads in any order (the Spiral from the first dream, the Hum in the Stones from Elder Oru and Dana Whitfield, the Scorched Shard from the wolf den); then the carvings on the Plains, read with Sight of the Makers. The last two steps (the broken site and the Warden) land in milestone 8.
- **Memory Threads**: 12 quests of 1 to 4 steps (go somewhere, touch a stone, collect, bring to a place, defeat, talk, see hidden markings). Hints only, no markers. Groupmates on the same step get it too.
- **Echoes**: Recall (to your bound stone), Mend (heal over time) and Sight of the Makers (see hidden architect glyphs), learned from threads; WIS makes them stronger. A Lamp of Clarity also shows glyphs.
- **Curious objects**: the scorched shard (in the wolf den's ashes, or on the Den Mother) and a carved bone (wolves, 4%) start threads when examined.
- **The Discovery Log** (L): threads with their current step and hint, finished threads with their lore, the dreams, and "things that were wrong".
- **Slips**: Maud, Tomas, Oru and Dana sometimes say something the person under the role didn't mean to. Each one noticed is logged; the number noticed is your suspicion, which unlocks deeper slips and more nervous greetings. More likely out on the Plains.
- Dev commands: `/log`, `/quest id [done|step|reset]`, `/flash`, `/slip`, `/echo id`, `/intro`.

Design calls: the quilt (or the woven mat, for the Stone Age) is always the first flash, so the line always has its spiral; the flash text stays on screen until you wake (Enter); "bake the cake" and "build the fire" are done by bringing the materials to the village hearth; Echoes don't cost expertise points; slips are rolled once per conversation; quests and the Discovery Log are saved in the character's flags.

Test: `Tools\test-play.ps1 -Test m7` - a Modern Builder watches the intro, walks the waking steps, notices two slips, does the hum with Oru and Dana, dies into the quilt flash, finds the burned tree and the Ford Stone (learns Sight), examines the shard, finishes the three threads, and reads the Plains carvings with Sight; a Stone Age Tinkerer dies into the woven mat, builds the fire (learns Recall), recalls home, heals with Mend and follows the carved bone to the Waking Stone.

## The story build: who lives here, and Greg

This replaces parts of Milestones 5, 7 and 8 below (the village trainers, "follow the crowd", the raiders and the Warden). The design is in the doc "Water Road: how the new world explains itself".

- **One town, the Landing** (Bruce 12-24; three settlements until then). Ruth keeps the **Waking Camp** by the Waking Stone; everyone else lives in the **Landing**, 200 m east of it at x 330, where the meadow meets the woods (`WorldLayout.VillageX`). Every era builds its own house round one hearth: a timbered house, a Roman villa, a brick house, a cottage, a lean-to of doors, tin and tarpaulin, hide tents and a thatched roundhouse, with a gate toward Ruth, a watch tower toward the woods, market stalls, strung lamps, and the dock at the end of the lane. Maud, Tomas, Nkem, Oru, Dana, Ilse and Sela live there; Tak, Halloran and Amos are gone. The Ford has its bridge and its stone, and nobody lives there. Built in `Editor/WorldBuilder.Town.cs` from `Art/Blender/town.py`; lines and barter are in `Server/GameServer.People.cs`. The **Empty Camp** in the deep wood inside the Bone Tree loop (800, 555) has open graves and nobody; the carved bone goes there.
- **Ruth** is the only greeter (`Talker.role == "Greeter"`); she meets you when you die at her stone ("Back already? It gets easier. It shouldn't, but it does."). Maud says Ruth's welcome to a newcomer word for word; hearing it from both logs a slip (Suspicion). The Plains stones have a cold fire and the same note at both.
- **The first fifteen minutes**: find water, talk to Ruth, touch the stone, follow the river to the Landing. Oru's hum then sends you on to the Ford Stone.
- **Greg's Chosen** are the old raiders, renamed (since 12-14 they are **Bandits**: see "Greg's Bandits" below). They are people. They say one creed when they fight, word for word. A Chosen that dies comes back at the **Broken Stone** (a sixth monolith under the north mountains, id `broken`, `held` by them) and walks home to its camp (`NpcSpawner`, `Npc.WalkHome`). A held stone has no safe ring; anyone can still bind there and will wake inside the Chosen's wall.
- **Greg** (level 12, a group; `Server/GameServer.Greg.cs`) replaced the Warden at the broken site, now walled in. (12-14: he fights in his tent in the bandit town instead, with his two Commanders, and the stone phases are gone; see "Greg's Bandits" below. What follows is the old fight.) Phase 1: every 20 s he Readies the Creed for 4 s; an Electronics snare or stun breaks it, otherwise he and every Chosen near him hit faster and harder for 15 s. Phase 2 (under 60%): every 35 s a Chosen and a Husk wake at the stone and run in, unless a player is standing in the stone's ring (6 m). Phase 3: Greg cannot die while the stone is his (`Vitals.Floor`). At 1 health he falls for 10 s; press E on the Broken Stone three times while he is down to break his hold (strikes carry over between falls), or he wakes at the stone with 40% health back. With the hold broken he gets up once more and can be finished. Then put your hand on the stone for the last flash. He is back in 30 minutes.
- Dev commands for tests: `/fell` (take Greg down; `/strike` is gone with the stone phases). Tests: `-Test story` (a tour of every new place with screenshots), `-Test greg` (one bot: fall, three strikes, kill, the ending, bind at the Broken Stone and wake there), `-Test m8` (three bots fight him).

## The opening terminal (12-19, Beat 1)

Replaces the Earth-death cards of milestone 7. A new character's first login plays about 27 s of an Architect
terminal before they wake at the Waking Stone (once per character: the server's `intro_seen`; `/intro` resets it).
Code: `UI/TerminalIntro.cs`, shaders in `Resources/Intro/`. Started from `Hud.IntroUpdate`.

- The terminal types `INSERT NEW SUBJECT? Y`, the character's name, a subject code (a GUID made from the name with
  `TerminalIntro.SubjectCode`, so it is always the same and can be shown again later), the record (deceased, cause by
  era: the mountain road and the device, or the ice on the big river) and `COMMIT? Y`.
- A security feed builds the subject on a dark stage: a cyan lattice from the feet up, then skin; a flicker rolls it
  back ("REVERTING TO AGE 25 BASELINE"). The lights slam on, the test pass runs and the subject wakes.
- The panic (12.4 to 18 s): the feed fills the screen, the subject whips round and flinches, hard cuts between three
  cameras, the heartbeat climbs to 196 BPM under an alarm, the vitals rise in the corner, the monitor judders, and
  the red warning flashes. It turns, stares into the lens, and the picture freezes on its eyes.
- `ANOMALY COUNT: 1,204,887`, `SCRUB MEMORY? Y/N` hangs, and an N types itself with no key sound
  (`INPUT SOURCE: [NONE]`). `INSERT SUBJECT? Y`, a cut to white and the river's roar, and the game fades in.
- The body is the player's own look (`HumanBodies.Create`) on layer 31 at y 4000 with its own camera into a render
  texture; every sound is synthesised. Esc or Space aborts. Not Timeline yet: it is a full-screen UI sequence driven
  by a cue table; the in-world scenes will bring Timeline and Cinemachine.
- Test: `Tools\test-play.ps1 -Test intro -Builds Test -Width 1280 -Height 720`. Nova records it at a fixed 30 fps
  (`-introvideo <folder>`: a PNG per frame and `audio.wav` from `AudioRenderer`; join them with ffmpeg), Rook skips
  it like any bot. `-introshots <folder>` takes 14 stills instead.

## The car crash before the terminal (12-24)

A new Modern character first sees how they died: 22 s through their own eyes (`UI/CrashIntro.cs`), then black, and the
terminal types `INSERT NEW SUBJECT` over it. Stone Age characters go straight to the terminal. Every Modern character
gets it, because Warrior or Inventor is only chosen later, at the stone.

- Shots: the road and the busy hand; a glimpse of their own face in the mirror (under a second); the sign for a sharp
  turn; the invention sparks and the eyes go down; it works; a moose, the eyes come up, the barrier; slow motion through
  the glass; the car leaving the cliff from outside, fading out.
- The set (`Resources/Intro/CrashSet.bytes`, read by `UI/CrashSet.cs`) and the sound (`CrashSound.ogg`) are made from the
  approved mock-up by the scripts in `Tools/crash-intro` (README there). The timing, the looks and the poses are in
  `CrashIntro.cs`; every frame is worked out from the clock alone.
- It has its own light, fog and tone curve (`CrashSet.shader`) and stands at y 1000 on layer 31 with its own cameras, so
  the world's weather and hour never touch it. The driver is the player's own look (`HumanBodies.Create`), posed in code.
- Esc or Space skips to the terminal. Bots do not play it unless `-introvideo` or `-introshots` asks.
- Test: `Tools\test-play.ps1 -Test crash -Builds Test -Width 1280 -Height 720` films the crash alone; `-Test intro`
  films all of the opening.

## Ruth's welcome and the Inventor's first hour (12-20)

Ruth speaks first, as soon as the arrival flight hands over: "Welcome, <name>. Breathe. Remain calm."
You ask where you are or about the computer, she tells you what this place is, then asks for three words:
"Strength. Aggression. Loyalty." makes a Warrior, "Wisdom. Curiosity. Tinkering." an Inventor. The stone
then gives the kit without asking (the stone's class pick is still there for anyone who skipped her).
An Inventor goes on through her tutorial, steps of "Where Are We?" marked `only = "tut"`
(`GameServer.Tutorial.cs`):

1. **Gear up**: she follows you from the stone and tells you to open the bag (I) and right click what fits.
   Until every kit piece is worn, the client holds you within 18 m of the stone ("Not yet, love. Gear first.").
2. **The battery**: she hands over her battery; only then do the Inventor's skills appear (Spark on key 1).
   One tame wild boar per player stands 44 m out, past the stone's 30 m calm. It never fights back and
   nothing hurts it but its owner's Spark, which kills it (`Combatant.Adjust`). The first Spark gets a
   camera (`SparkCam`, client): over the shoulder, then the bolt in slow motion, round the smoking boar, back.
3. **The hunt**: "Oh my... You, <name>, are something." 3 deer and 3 boar; past x 455, short of the Ford,
   you stop: "I need to find out what else Ruth has for me first."
4. **The gift**: back at her fire, the Reborn warning, a wire baton and XP to the next level. Then the
   compass to the village, as before.

The Warrior path keeps the old boar-hide step for now. `Tools\test-play.ps1 -Test ruth` walks the whole of it.

## The arrival flight (12-20, Beat 2, every class)

Straight after the terminal says INSERT SUBJECT, `ArrivalFlight` (about 12 s, client only)
carries the camera from the PC to the Waking Stone: a ride down a glowing network cord
(`Resources/Intro/IntroCord.shader` on a procedural tube buried under Greg's rock, mouth on
the riverbed at x 1616), a white burst into the river, up through the surface facing Greg's
temple, a banking flight down the river (x 1480 to 560, nose dipping so the wall at the mouth
stays out of frame), down onto the camp, and the player's body downloads beside the stone
(cyan lattice, then skin, with voxels and a flash) with Ruth in frame. The camera then glides
into the normal play view. Typed routing lines run in the letterbox ("ROUTING SUBJECT ...",
"DOWNSTREAM n M TO DELIVERY", "DOWNLOADING SUBJECT... n%", "DELIVERED."). All sound is
synthesised. Esc or Space skips; a skipped terminal skips the flight too.

- It drives the real camera through `PlayerMotor.Director`, a hook called at the end of
  `FollowCamera` (the underwater check runs after it, so the river looks like water).
- `-arrivalonly` plays the flight without the terminal; `-introvideo <folder>` records the
  opening frame by frame with sound (`IntroRecorder`), for the `intro` and `arrival` tests.

## The opening: Ruth, the welcome kit and the compass

This replaces the start of "Where Are We?" and the Waking Camp's layout. Code: `Server/GameServer.Opening.cs`.

- **You wake right by the Waking Stone** (spawns at x 146), with the panicking strangers around you. Beside the stone: Ruth's small hut and firepit (`WorldBuilder.Settlements.cs`).
- **Ruth** greets you ("Welcome. I know you're new. This stone is only ever used for new arrivals.") and answers what she knows: who she is, where we are (people from every age started arriving a few years ago; settlements, research and exploring since; the river becomes impassable further on, so everyone is stuck in the same loop), new arrivals, crossing the river (the far side belongs to the **R-Cult**, who call themselves the Reborn: mostly modern-era people in purple robes with red-glowing eyes, metal buildings, skeletons on their bank, led by Ezra; some say they raise the dead between death and the stone), and death. "What do I do now?" sends you to the stone.
- **The welcome kit**, on your first touch of any stone (characters made before this get it at their next touch): a compass (turns on the minimap and the compass strip at the top of the screen, whose gold marker points to the village until you have been there), a discovery book, a sealed note addressed to your character, cloth shirt, pants and wraps, and a sharpened stick. Using the note reads it; using it again destroys it.
- **"Where Are We?"** now runs: talk to Ruth, touch the stone, collect 3 boar hides, follow the compass to the Landing.
- Test: `Tools\test-play.ps1 -Test opening`.

## The Reborn bank: the estate across the river

The south side of the river past the Ford (levels 3 to 5) belongs to the Reborn. Since 12-23 their town is a walled estate: a hedge maze, a yard, and an iron-grown house that is the dungeon. Code: `Runtime/World/EstateLayout.cs` (the shape), `Editor/WorldBuilder.Reborn.cs` (the build), `Runtime/World/EstateGate.cs`, `StaticStone.cs`, `NamedStone.cs`, `WatchfulFlowers.cs`, `Undertaker.cs` (gates, flowers, the undertaker, the static stone), `Server/GameServer.Estate.cs`, `Editor/ContentTables.Reborn.cs` (enemies, items, loot), `Server/GameServer.Reborn.cs` (curios, the Stair Keeper's drop).

- **Measurements live in one file**, `Art/Blender/estate_data.py`. `estate.py` makes the models from it (`Art/Estate.fbx`, kept out of LFS) and `estate_layout.py` writes `EstateLayout.Data.cs` (hedges, fences, places). Run both after a change; they need only `pip install bpy`. A plan point (x, y) is world (870 - x, 198 + y). The gate, huts, cages and braziers still come from `reborn.py` -> `Reborn.fbx`.
- **Where:** x 680 to 870, z 198 to 398, right on the river. The River Road (`trail_e`) runs from the Ford bridge along the bank to the great gate (x 700, z 398). The South Woods trail goes round the back by the mast.
- **The tower** (53 m) shows from the Waking Stone, 650 m away over the water: `EstateLayout.InTowerView` keeps trees off that line.
- **The hedges** (12-24) are `Art/Blender/hedges.py`: bodies in place, leaf sets placed by `HedgeLayout.Data.cs` (drawn near by only), iron ribs, canes and roses; `Editor/WorldBuilder.Hedges.cs` builds them. The boxes you bump into still come from `EstateLayout.Hedges`.
- **The maze** is 20 by 11 cells of 6 m with 4.8 m between hedges. It is blank on the map, the camera stays within 5 m in it, and Wendz follows instead of leading. From the yard a character can lift the bar on the **yew walk** once; both its gates are then open for that character only.
- **The yard:** huts and the Quiet Stone, a black pond (**screaming eels**, packs of 3 to 5: very little health, a bite a second), a graveyard, a glasshouse (**botanists**; the flowers turn to you), an orchard of one tree repeated, a carriage house, cages. The front door is in the court between the wings and leads down to the dungeon.
- **The undertaker** answers one question and is gone for that character. **One tombstone** has cyan static on it.
- **The tombstone's cutscene** (`Runtime/Cutscene/EstateScene.cs`, 30 s, once per character) takes the real estate off and
  downloads it again, on that client only: the Stylized shader leaves out everything past a moving plane (`_WRArrive`) on
  materials marked `_Arrive`, with a cyan lattice just ahead of it. Tests: `estatescene`, `estatescenevideo`.
- Dev: `/estate gate|maze|sundial|out|yard|court|graves|glass|pond|orchard|walk|front|huts`, `/estate <x> <y>` on the plan, `/estate forget`.
- `Shaders/Stylized.shader` `_Pattern` draws stone courses, shingles, clipped leaves or boards in world space, so big plain models need no textures.
- **The Quiet Stone** (`Monolith` id `quiet`, held by the Reborn) stands in the yard. Its glyphs are red. You can bind there, and you wake among them. Reborn who die wake there and walk home, the same rule as Greg's Chosen (`NpcSpawner` uses `GameServer.HeldStoneOf(group)`). `ChosenStone` is now found by id `broken`, and `/tpm n` counts only the free stones (`/tpm quiet` goes to a held one).
- **Who walks there:** Reborn acolytes (levels 3 to 5), adepts (ranged fire, 4 to 5) and wardens (5 to 6) on the river road, at the gate, one or two in the maze and round the yard. **The Stair Keeper** (level 5, named, about a 2.4x enemy) guards the front door with a warden. Skeletons (3 to 5) wander the bank, the maze's dead ends and the lawns. Now and then a **Reborn penitent** stands at one of five posts instead of its usual owner (`NpcSpawner.rareEnemyId`/`rareChance`), and in two rooms of the dungeon.
- **What they wear** (12-23): the Reborn are the same modular people as the players, in a suit by rank (`EnemyDef.model`): `suit_robe` (acolytes, adepts, surgeons, the Librarian), `suit_iron` (wardens, the Keeper: a one-piece iron face and breastplate), `suit_bound` (the penitent: a grey body wound in rope, rope over the eyes), and Ezra's robed form (`risen`). All have the lit red eyes. Shapes: `Art/Blender/reborn_wear.py` builds them on a standing body, weights them and writes `Resources/Reborn/*.bytes` (no FBX); `RebornWear.cs` reads them, gives them materials and dresses the body; `NpcVisual.Reborn.cs` puts them on the NPC with the weapon and shield it really carries. With the parts missing, the old blocked-out robes come back.
- **The cyan slip** (`World/Fx/GearZapFx.cs`): once in 25 to 80 seconds, and on one swing in twenty, a weapon or shield a Reborn holds turns to the terminal's lattice for under a second, like the corpse sweeps. Each client sees its own. `/arm item` arms your target, `/zap` sets off every one near you. Test: `-Test rebornlook`.
- **Summon Corpse:** a Reborn of level 4 or higher may have a **bound skeleton** at its heel (`NpcSpawner.petEnemyId`/`petChance`). The pet follows its master, shares its camp (and so its fights), falls apart when the master dies, and is raised again about 45 s after it is put down if the master is at peace.
- **Loot** (all within budget; `Check Balance`): purple robe and hood, iron bracers, iron ring, iron cleaver, iron staff; rares from the Stair Keeper (Grave hook, Ember eye); bones and the old bone and iron commons from skeletons; and **stamped tin**, the one thing the Reborn write down.
- **Curios:** the Reborn gate, seamless iron (the fence), the Quiet Stone, the house, the sundial, the black pond, the glasshouse, the orchard, the graveyard, the open grave, the cages.
- **Mood:** a local post-processing volume over the estate makes it darker, colder and a little red.
- Test: `Tools\test-play.ps1 -Test reborn` (three bots, screenshots `estate-*.png`).

## The Reborn house: the dungeon, room by room, and Ezra

Since 12-23 the dungeon is the inside of the house itself (levels 4 to 7). The rooms stand off the map, south of the
valley, one floor beside the other, at 1.25 times the size on the plan so a fight fits in them.

- **One plan**, `Art/Blender/house.py`: rooms, doors, furniture, lamps, pictures and boards. It writes the model
  (`Art/House.fbx`, not in LFS), and `house_layout.py` writes `HouseLayout.Data.cs` from the same numbers. After a change:
  run both, then Build World (`Editor/WorldBuilder.House.cs`). `Runtime/World/DungeonLayout.cs` turns plan metres into
  world ones; `DungeonLayout.In("library", 0.5f, 0.2f)` is a point in a room.
- **The way through:** the entrance hall (4-5), up to the **portrait gallery** (5, the main fight), the back stair, the
  top floor (5-6): the **Librarian** has the words for the iron door, the **Clock Warden** has the key to the hearth. The
  clock room's hatch drops you in the chapel; the drawing room's fireplace opens to the key; under the house (6) are the
  wine cellar, the workroom, the iron door, the **still water** (only boards with a reflection hold) and **Ezra** (7). The
  well is the way out once she is caught. `Server/GameServer.House.cs` keeps it, in flags `estate:hearth_key`, `estate:hearth`.
- **The rooms that notice you:** a place card with your name, a piano that stops when you come in, portraits of people you
  have met, a locked closet that knocks back, one nursery on two floors (what you move in one has moved in the other), a
  room where nothing has finished falling.
- **Light:** `HouseLights` keeps only the nearest lamps lit. `DungeonMood` is warm and dry upstairs, cold and dripping
  under the house, and fades up from black between floors (`Hud.Blackout`).
- **The Librarian** Readies a Recital that raises one reader to help him; an Inventor stun or snare
  breaks it. He drops hint books and the phrase list.
- **The lab door** answers "..." when you touch it. Answer "Open up" and it opens, but only once you know the words
  (the phrase list, or flag `phrase:open_up`).
- **The basement**: waves of the dead (one or two more than your group, at most four, the next only when this one is
  down), then a grey cat washing itself. Talk to it, or hurt it, and it becomes **Ezra**: a hooded robe with only
  eyes in it (100-66%, the dead rise to help), a stone golem (66-33%, armour at the cap, half damage taken, a two-fist
  slam on everyone within 5 m every 12 s: step out), the robe again casting (33-5%, a bolt every 4 s and the
  Unmaking every 20 s, which an Inventor stun or snare breaks), and at 5% a woman saying "Stop. Stop." She cannot
  go lower: that is the capture. The group gets the kill, and each player may ask her to teach Life, Death or Pain.
  Only the choice is recorded for now (flag `magic`). The basement wakes again about 30 minutes later.
- Dev: `/dng 0|1|2|3|hill|out|room <id> [u v]|lab|ezra|words|key|forget|waves|cat|phase n|reset`. Test: `Tools\test-play.ps1 -Test dungeon` and `-Test house`.

## Milestone 8: the Plains, the Warden, and the end of the MVP

> **The Warden is gone.** Greg (see the story build) fights at the broken site instead, the raiders are Greg's
> Chosen, and the Warden's drops became Greg's. The Plains layout below still stands.

- **The Plains filled in** (levels 6 to 10): three raider camps with tents, a fire and a palisade (raiders and raider archers, sharing hate per camp), five stalker packs hunting from patches of tall grass, Husks drifting out of the east, eels in the wide river. Copper at the mountains' foot and architect salvage at the far edge were already there.
- **The broken site** at the foot of the northern mountains, east of the Far Stone: a ring of pylons (some snapped), a collapsed dome, four pods, and a huge hidden spiral over it all.
- **The Warden** (level 12 group boss, three phases): heavy sweeps on whoever is in front of it; Sample Beam (3 s wind-up, 35% of max health) on a random non-tank every 20 s; from 60% the pods release two Husks every 35 s; under 30% it attacks 25% faster and winds up Recall Protocol (4 s), which heals it 15% and every Husk fully. Immune to stun, root, slow, poison and bleed, weak to shock: an Electronics Galvanic Snare or Arc Chain does not land, it **breaks a wind-up** instead. A wipe resets it through the normal leash. It respawns after 30 minutes.
- **The finale**: killing it completes "Where Are We?" for every living group member nearby on that step, with the last flash ("Sample restored. Error rate acceptable."), XP, and 2 or 3 of five unique Warden drops rolled need or greed (need if you can wear it and it beats what you have on). The story completion happens once per player; the boss can be farmed for gear.
- **Playtest prep**: `docs/PLAYTEST.md` (hosting, keys, a suggested first session, what to watch for) and `Tools\package-client.ps1` (zips the client for friends and prints this PC's address).

Design calls: "an Electronics stun" interrupts covers both Galvanic Snare and Arc Chain, since the snare is the rank 1 control; the beam never targets the tank (if there is no one else, it doesn't fire); need or greed is rolled automatically rather than with a prompt; the Warden was tuned only by bots (three level 10 bots that ignore the Husks reach about 55% before wiping), so it needs a human pass.

Test: `Tools\test-play.ps1 -Test m8 -QuitAfter 560` - a Stone Age Builder tank and two Modern Tinkerers at level 10 group up, walk the last steps of the line to the broken site and fight the Warden (beams interrupted by snare and arc, phase 2 and its Husks reached), then the finale is checked with a dev kill: the quest completes, the last flash plays and two Warden drops are rolled.

## Art: the monolith (bind stone)

The first model from Blender. `Art/Blender/monolith.py` builds it from code (run it in Blender 5.x, by hand or through the Blender MCP) and exports `Assets/WaterRoad/Art/Monolith.fbx`. It has two meshes, Body and Crown, each using two materials: basalt and signal cyan. In total it is 1,100 triangles: a stepped plinth with a glowing seam, a split pillar with light in the gap, the spiral glyph and counting marks on both faces, and a crown that floats above it (a shard, a double halo and three orbiting shards). `monolith_render.py` renders the preview in `Art/Renders/`. `ArtImport` imports anything under `Assets/WaterRoad/Art` as meshes only; the world builder assigns its own palette materials. In the game the crown bobs and turns (`MonolithCrown`). If the FBX is missing, the builder falls back to the blocked-out stone.

## Art: huts, the dock, rocks and two curios

`Art/Blender/village.py` builds them with the helpers in `artkit.py` and exports four FBX files to `Assets/WaterRoad/Art` (`village_render.py` makes the lineup render in `Art/Renders/village.png`).
- **Huts:** a wattle roundhouse with a hide door, a log longhouse with a drying rack, and an open-fronted workshop with a bench and firewood. The Waking Camp uses the roundhouse; the town has its own houses (town.py). 300 to 900 triangles each.
- **Dock:** below the village, on posts where the bank meets the water, with a dugout canoe tied up at the end.
- **Rocks:** three shapes for the scatter, two of them mossy on top.
- **Curios:** the phone cairn by the Waking Stone (river stones with a ring of dead phones, and a plastic lawn chair facing the water) and the fallen halo in the woods past the village (an arch of architect material half sunk in the forest floor, its inner edge still lit). Walking up to one the first time logs it under **Places** in the Discovery Log and gives a little XP (`GameServer.Curios`).

Materials: every Blender material is named after a game material (`Bark`, `Thatch`, `Rock`, `SignalCyan`...), and `ArtImport` swaps each slot for `Assets/WaterRoad/Materials/<name>.mat` on import, so the art always uses the shared palette. New names (`Plastic`, `Phone`) are created by the world builder. Every placement keeps its blocked-out fallback if an FBX is missing.

## Testing tools: the dev panel, fly, world reset and companion bots

Everything here needs a server started with `-dev` (or the editor). The desktop **Water Road - Start** shortcut starts one.

**The panel.** **F10** opens it (top right). Its buttons and hotkeys come from `StreamingAssets/DevTools/panel.json` (in the build: `Builds/Client/WaterRoad_Data/StreamingAssets/DevTools/`); each button is a label and the chat line(s) it sends, so a new button is one line of JSON. The game re-reads the file within 2 s of a save; `/devreload` forces it. Hotkeys: **F9** kill target, **F7** heal, **F6** fly. `/dev` lists every command.

**Bug reports.** **F8** (`Runtime/Dev/BugReports.cs`) saves a folder per report: `screenshot.png`, `report.md` (for people), `report.json` (the same as data, written last: a folder with one is complete), `log-client.txt` and `log-server.txt` (the last 30 s). The folder is `reportsFolder` in `panel.json`, else `Documents/Water Road/Reports`; `-reports DIR` overrides both. F10 lists the newest eight: **Go** puts you at that place with the report's level, class, gear, bag, quests, health, effects, hour and camera, and an enemy like the one targeted (`Server/GameServer.Report.cs`, `-dev` server). While you visit, nothing about your character is saved; **Put me back**, or logging out, returns the character you left. Bosses, crawls and the other enemies around are not rebuilt. A `status.txt` in a report's folder shows beside it in the list. Chat: `/bug note`, `/reports`, `/reports go 1`, `/reports back`. Builds write `build.txt` (commit and time) beside the exe for the report. Test: `Tools\test-play.ps1 -Test report`, then `report2`.

**Commands.** Typed in chat. Client side (`Runtime/Dev/DevTools.cs`; add one with `DevCommands.Register`): `/fly` (Space up, Ctrl down, Shift faster; landing puts you back on the ground with no fall damage), `/speed [x]`, `/bots ...`, `/devpanel`, `/devreload`. Server side (`GameServer.Dev.cs`): `/god`, `/kill`, `/killall [m]`, `/despawn [m|all]` (clears enemies and stops their spawners), `/respawn [m|all]` (clears and refills every spawner), `/summon`, `/healgroup`, `/p text` (group chat, works without `-dev` too), plus the older `/tp`, `/tpto`, `/tpm`, `/level`, `/xp`, `/give`, `/spawn`, `/heal`, `/hurt`, `/die`, `/dawn`.

**Companion bots.** `/bots add 3` (or the panel's **Add a group of 3**) starts three bots: a tank, a striker and an archer. Each is the game client run again without a window (`-batchmode -nographics -companion <you> -role <role>`), logged in as its own character, so they play through the real network, combat and item code. They take about 10 s to arrive, match your level, gear up, accept your invite (sent for you), then follow in a fan beside you, fight what you fight or whatever attacks the group, use their abilities by rule, sit to recover when you stop, and come back after dying (teleporting if they fall far behind or get stuck). They quit when you do. Orders: `/bots follow | stay | attack | passive | aggressive | come | rest | status | setup | dismiss`, or `/bot Ada stay` for one. Logs: `Builds/Logs/bot-<name>.log`.

Their behaviour lives in `StreamingAssets/DevTools/bots.json`: names, follow distance and positions, assist and chase ranges, when to rest, and four roles (tank, striker, archer, support). A role has an era and expertise, a fighting range, a targeting style (`assist`: the leader's target; `peel`: whatever is attacking someone else; `weakest`), a setup script (the bot-script commands, with `{level}` and `{rank}`; `gear a,b` gives and equips, `spendall CON,STR` spends stat points), and rules read top to bottom, first one that passes fires: `"taunt if fighting and not targetOnMe"`. Rule words: `always, fighting, healthBelow/Above x, energyBelow/Above x, leaderHealthBelow x, groupHealthBelow x, targetHealthAbove/Below x, targetOnMe, targetWindup, enemyOnMe, enemyOnLeader, enemiesNear n, enemiesOnGroup n, chance x`, any of them with `not` in front. New words go in `Companion.CheckWord`. Edits to the roles reach running bots on their next rule check; setup changes on `/bots setup`.

`Tools/test-play.ps1` runs the game's own builds by default; `-Builds Test` uses `Builds\ServerTest` and `Builds\ClientTest` (made by `WaterRoadBuilds.BuildAllTest`), and `-ServerDir`/`-ClientDir` point it at any folder, so tests don't overwrite the copy Bruce plays.

`Tools/test-play.ps1 -Test bots` runs it unattended: a leader adds three bots, walks, fights boars and wolves with them, tries the orders, clears and refills the world, flies, and dismisses them.

## The playtest heatmap (12-22)

The server quietly logs where players die, linger, get stuck, fight and bind (`Server/GameServer.Playtest.cs`; the
kinds of line are listed at its top). Stuck means holding a direction for 2.5 s outside a fight while covering less
than a fifth of the ground it should (`PlayerMotor.Stuck.cs`). There is one `.jsonl` file per server run, in a
`-playtest` folder beside the save: `Builds\Server\ServerData\waterroad-playtest` for the launcher. It never leaves
the PC, and installing new builds keeps it.

Double-click `Tools\Playtest Heatmap.bat` to see it over the valley map, with the dungeon floors below: Deaths,
Lingering, Stuck and Fights, per session or all together, and a table of the busiest spots. It works while the server
is running. `Tools\heatmap.ps1 -Png` also writes all four maps into one picture. Standing still for over 2 minutes,
deaths by `/die` or `/hurt`, and companion bots are left out (bots have a checkbox). Test: `test-play.ps1 -Test heatmap`.

## Art: people (animated low-poly bodies)

Players are no longer capsules. Each one gets a faceted body of about 2,100 triangles in a grail-cloth
kilt, a cord belt and a sash (or a chest wrap). Everyone is hairless, as on the river's first morning.
Body type and colours come from a hash of the character's name, so everyone sees the same person.
The body runs on the rig of the **Human Mega Animations** pack (Kevin Iglesias, Asset Store), so its
animations drive it: idle, walk, run, sprint, jump and fall, sitting down, gathering, death, and on an
arms-only layer sword swings, punches, a bow shot, two casts and a flinch when hit.

- What plays when: speed, sitting, death and flinches are read on every client from what is already
  synced (position, `Vitals`). Swings come from `Combatant.RpcSwung`; abilities and gathering from
  `PlayerActions.RpcAct` ("cast", "castall", "shoot", "swing", "punch", "gather").
- Gear sits on the rig's hand-prop bones and the head bone; worn chest gear colours the wrap.
- **The pack is paid and this repo is public**, so the pack and everything made from it stay out of
  git (`Assets/ThirdParty/`). On a fresh clone:
  1. `python Tools/import_store_assets.py` (needs the pack downloaded in the Package Manager, My Assets).
     It copies the two mannequins and the clips listed in the script.
  2. In Blender: `exec(open(r"<repo>\Art\Blender\people.py").read()); build_all()`. This writes
     `Assets/ThirdParty/People/Human{M,F}.json`.
  3. In Unity: **Water Road > Build People**. This makes the meshes, the prefabs under
     `Assets/ThirdParty/People/Resources/People` and the animator.
  Without these, the game runs as before with capsules (`PersonBody.Available` is false).
- Adding an animation: add the clip to the list in `import_store_assets.py`, re-run it, then add a
  state in `PeopleBuilder.BuildController`.
- `Tools/test-play.ps1 -Test people`: a leader with three companion bots, screenshots of them
  standing, running, sitting and fighting. Bot scripts can now place the camera: `cam <yaw> <dist> <pitch>`,
  where yaw is measured from the character's facing and 180 is in front; `cam off` restores it.

## Art: player bodies (Quaternius modular humans, 12-14)

> Replaces the body in "Art: people" above for players and the people the world builder places; that body is
> now the fallback when the Quaternius parts are missing.

Every player is built from Quaternius' CC0 modular parts (`Assets/WaterRoad/Art/Quaternius`): one skeleton per
sex, the head, hands, eyes and brows cut from the base body, five hair styles and a beard, and the Ranger and
Peasant outfits as pieces. The players' own `Person.controller` drives it through Humanoid retargeting, so every
animation the old body had still plays. Each part is worn at its game and far level from the slimming pass
under a LODGroup (about 3.6-4.7k triangles near, 1.5-2.3k far).

- **Water Road > Build Human Catalog** (`ModularHumansBuilder.Catalog.cs`, batch: `BuildCatalogBatch`) writes
  `Resources/Humans/HumanCatalog.asset` (the bare rigs `Prefabs/Q_Rig_{M,F}`, every part with its bone order and
  levels, the materials) and logs the weapon mounts. `GearShots` (batch, `-shotdir`) renders a lineup of
  gear sets. The animations are the paid Human pack: without them `HumanBodies.Available` is false.
- **The look** (`HumanLook`, saved as the character flag `look`, five characters like `m3214`): body type, hair
  (bald, buzzed, cropped, parted, long, buns), hair colour (six), skin (the five of the people's palette),
  beard for men. Chosen on the New character screen beside a live preview of the body (`HumanPreview`: a lit
  stage under the valley seen into a RenderTexture); the character list shows the selected person too. A
  character made before this gets a look from their name, keeping the sex and skin the old body had.
  `PlayerCharacter.Look` syncs it to everyone.
- **Gear on the body** (`HumanBodies.OutfitFor`): `PlayerCharacter.Appearance` now carries ten slots (main hand,
  off hand, head, chest, arms, hands, legs, feet, back, waist). Each worn item becomes a piece of the Ranger or
  Peasant outfit in one of the three colour textures (picked by the item id), **dyed** to the item's colour:
  the Stylized shader's new `_Dye` recolours the texture's light and shade, scaled so the piece's own mean shade
  comes out as the item colour. An empty slot shows plain peasant clothes (no one is ever bare). Changes show
  live for everyone (the Appearance sync var), and only the pieces that changed are swapped.

| Gear slot | Piece | Notes |
| --- | --- | --- |
| Head | Ranger hood | hides the hair (the beard stays) |
| Chest | Ranger tunic if heavy (armour 9+, or plate, mail, scrap, vest, jacket), else Peasant shirt | plate of armour 12+ and fur add the pauldron when no cloak is worn |
| Back | Ranger pauldron (a mantle) | the free kits have no cloak |
| Arms | Ranger bracers | |
| Hands | Ranger sleeves with gloves | empty: the peasant sleeves (and bare hands) |
| Legs | Ranger trousers at armour 5+, else Peasant | armour 8+, greaves or plate add the kneepads |
| Feet | Ranger boots for boots, else Peasant shoes | |
| Waist | Ranger belt | |
| Main hand / Off hand | the existing weapon and shield shapes | on fixed mounts: blade in the right fist, shield on the left forearm |
| Neck, rings, charm, implant | nothing shown | |

- **Weapons** hang from mounts on `hand_r` and `lowerarm_l` at offsets measured once on the idle pose and kept as
  constants in `HumanBodies` (the shield's back 8.2 cm out from the forearm bone on the man, 5.7 cm on the woman).
- **People in the world**: the villagers, traders and greeters (`Talker`) swap their blocked-out shapes for a
  modular body on the client, in their own shirt and trouser colours, with a fixed look per person. Greg,
  his bandits and the husks wear the same bodies (`NpcVisual.People.cs`, 12-24; see "The fighting" below).
- `Tools/test-play.ps1 -Test bodies`: a man and a woman made with set looks (`-look`), the creation screen shot
  (`-createshot`), gear put on and taken off with every body part checked (`body`, `bodyhas`, `bodylacks`,
  `unequip` bot commands), each checking the other's body, two companions, a fight, and Ruth.

## The fighting: how a blow looks (12-24)

The server settles a swing the moment it starts, as it always did: who, how hard and how often are unchanged. What
changed is what a client shows. `Combatant.Strike` sends one message per blow (`RpcBlow`: target, weapon, which
hand, outcome, damage) instead of a swing and a separate number, and `Combat/Blows.cs` plays it out:

- The attacker's body starts the swing and answers when the weapon arrives (`PersonBody.Move`, measured from the
  clips, 0.1-0.5 s). A longer wind-up starts part-way in, so no blow waits more than half a second.
- Until then the damage is held back (`Vitals.Hold`): bars, the number, the flash and the death all read
  `ShownHealth` / `ShownFraction` / `ShownDead`. Read those for anything a player sees; `Health` and `Dead` are the truth.
- Just before contact a block, parry or dodge goes up. On contact: flinch or fall, sparks, a freeze of 0.07 s (0.13 s
  for a crit or a kill), and a pale trail behind the blade. A crit for over 30% of someone's health knocks a
  standing body down (looks only: they fight on, and moving gets them up).
- Arrows, thrown spears and an adept's coal fly; their damage shows as they arrive.
- The rules' reach is longer than an arm, so the body steps the last of the way into a blow and back (`StepIn`). A staff
  or spear is turned to pass through both fists (`Grip`), and a bow hangs from the left one, its string drawn to the right (`BowString`).

`Person.controller` (Build People) holds the actions twice: "Actions" from the waist up, and "FullBody", which
PersonBody fades in as the feet stop. Standing in a fight blends to a stance by what is held (fists, one hand,
staff, spear, bow). There are eight deaths (away from the blow), a stun, a landing, a swimming stroke, and a pose while a
spell is readied. Animals and blocked-out shapes have no clip for taking a blow, so they lunge and recoil in code
(`NpcVisual.Fight.cs`). New clips come from `python Tools/import_store_assets.py people`; run **Build People** after.

`Tools/test-play.ps1 -Test anim` films every weapon and most enemies frame by frame, then each outcome on its own
(bot command `blow in|out <outcome> [damage] [delay] [kind]`). Bot clients log every blow and when it lands.

## Playtest round 1 (Bruce's notes)

- **Full screen**: F11 switches between borderless full screen and a window, and the choice is
  kept. The desktop launcher starts the client full screen.
- **Jump by DEX**: 1.1 m at 10 DEX, 4 cm more per point (0.9 to 2.2 m).
- **Gathering takes 2.5 s**: the body plays the gather loop facing the node with a progress bar,
  and the item arrives at the end. Moving more than a metre, or being hit, cancels it.
- **Boars near the start**: three small packs within about 50 m of the Waking Stone.
- **Monolith lightning**: purple bolts, a flash light and drifting motes (World/MonolithLightning.cs,
  client only). Purple rather than signal cyan, so it is not mistaken for architect tech.
- **Fog**: exp2 density 0.0105, roughly 150 m of view.
- **The Sea**: at the west end the river's south side opens into deep water with no far shore
  (`WorldLayout.Sea`, full to x 420 and gone by x 580); the mountains sink under it and invisible
  walls keep players out of it.
- **The great wall**: across the river's mouth at x 90 (Art/Blender/mouthwall.py ->
  Art/MouthWall.fbx), basalt with cyan seams and a sluice at the waterline. `MouthFoam` boils
  foam, bubbles and spray along its foot where it stands in water, as if the river pours in
  from under it.
- `Tools/test-play.ps1` uses port 7771 (`-Port`), so a server running on 7770 is left alone.
  `-Test playtest` takes shots of all of the above.

## The look and the HUD (from the look and UI proposal)

- **Light and grade**: a warm sun at about 5200 K and 34 degrees, gradient ambient (warm sky, cool
  ground), and one global Volume (`Assets/WaterRoad/Settings/Look.asset`, built by
  `WorldBuilder.Look.cs`): ACES, contrast, split toning (blue-violet shadows, gold highlights),
  bloom, vignette. SSAO on the PC renderer is stronger.
- **Sky and fog**: `Shaders/GradientSky.shader`; `World/Atmosphere.cs` sets its colours per biome and
  makes the fog the horizon colour, so mountains sink into the sky.
- **Water**: `Shaders/River.shader`, depth-based shallow and deep colour, shore foam, ripples
  flowing east that catch the sun.
- **Architect glow**: signal cyan at HDR 4, pulsing on the monoliths (`MonolithLightning`).
- **Stylized lit shader** (`Shaders/Stylized.shader`, `World/Look.cs`): every palette material,
  people and NPCs. A soft darkening toward each object's base (the gradient-palette shading), a rim
  light (strong on people), and wind sway on trees, shrubs and flowers. Scatter prefabs are not
  static-batched, because the shader reads each object's origin.
- **Ground**: 256 px tiling terrain textures with blades, needles, pebbles and strata; flower
  patches and pebbles in the scatter.
- **HUD** (`UI/Hud.Modern.cs`, `Resources/UI/Hud.uss`, UI Toolkit): unit, party and target frames,
  the target's readying bar, nameplates, minimap (a top-down render made by Build World), zone
  name and zone titles, Discovery Log tracker with Suspicion, hotbar with cooldown sweeps, tabbed
  chat, interact prompt, floating numbers. The windows (bag, character, expertise, log, talk) are
  still IMGUI, restyled to match. Fonts are free (SIL OFL) in `Resources/Fonts`: Barlow Condensed,
  Nunito Sans, Cinzel, Chakra Petch.
- **Two voices**: the architect speaks in cyan Chakra Petch (monolith prompts, slips, Echo
  abilities). As Suspicion rises, frames pick up a cyan edge and labels now and then glitch into
  the system voice.
- **Feel** (`World/Feel.cs`): hit flash, camera shake on big hits, running dust, fireflies in the
  Starting Forest.

## Playtest round 2

- **Server and client must match.** `PlayerView.Build` is sent by the server; a client that hears a
  different number shows a red banner. The desktop Start launcher restarts a server older than the
  build on disk.
- **Interface (O)**: HUD size and opacity, window size and opacity, chat size, saved in PlayerPrefs.
  Every window drags by its top edge and resizes from its bottom-right corner (`Hud.Layout.cs`).
- **Gear and bag (I)** (`Hud.Bag.cs`): a paper doll with a socket per slot beside the 4 by 6 bag.
  Drag to equip, move or take off; right-click or double-click to wear, use or take off; a detailed
  tooltip on every item with a comparison against what is worn.
- **Jump**: the animator goes to Jump only when rising and hands over to Fall by vertical speed.
- **Flashes**: one death in ten; the first-death-in-a-biome guarantee is gone, the pity rule stays.
- **Monoliths**: a low steady glow, and a stir of lightning every 6 to 16 seconds.

## Playtest round 3

- **Monoliths rest neutral**: no glyph glow, no motes and no cyan light at rest; a stir every 8 to
  22 seconds lights them for a second or two.
- **Talking** (`Hud.Talk.cs`): a live portrait of the person (a small camera filming them into a
  texture), name and role, speech in bright type and narration in soft italics, written out
  quickly, and numbered replies (keys 1-6 or click). Every person answers three standing questions
  (`GameServer.Answer`): who are you, what is this place, what should I be doing.

## The woods and Watch Hill (from the forest and plains layout proposal)

All code, seed 1977, rebuilt by **Water Road > Build World**. The shared data is
`Runtime/World/Wilds.cs` (trails, clearings, landmarks, zones, Watch Hill's shape); the building is
`Editor/WorldBuilder.Wilds.cs`.

- **Trails as data**: loops A (the Halo Walk), B (the Bone Tree loop), C (the Charcoal loop), D (the
  South Woods, over a ford at x 590 and a log bridge at x 1010) and H up Watch Hill. Each is a
  Catmull-Rom line; the ground is worn 28 cm into a tread and painted, cairns stand every 40-60 m.
- **Trees by density, not by chance**: dart throwing (3 m apart at the closest) with a density from
  the zone (bank edge, wood, deep wood), walls along the trails, ragged clearing rims, sightline
  wedges from clearings to landmarks and Perlin clumps. About 11,300 trees with LODs; colliders on
  trunks only. Ferns line the trails.
- **Six clearings**: the Stone Ring (wolves come if you linger, `GameServer.Wilds.cs`), the Halo, the
  Too-Perfect Glade (a grid of identical trees), Charcoal (a burnt camp and a wolf pack), the Hollow
  (a pond with the Hollow Mother, a level 7 eel) and the Moss glade (glowing moss, lantern moss).
  Rest fires in some: sitting by one regenerates like a shelter.
- **Landmarks**: the Bone Tree, the architect mast, the summit beacon, cairns and leaning posts.
- **Watch Hill** on the plains (around 1478, 540, 60 m high): a 507 m bench trail at a steady grade
  with five switchbacks, a waystation, seven summit stones and a blinking beacon (a Discovery Log
  entry that points east), a cliff on the east side over a deep pool (landing in deep water does not
  hurt), tors and stalkers. Plains rock outcrops.
- **Mood**: `ForestMood` weights two volumes, Canopy (darker, green, vignette) and Clearing (warm,
  bright), by where you stand; fog greens under the canopy; deepwood mist; light shafts in the
  clearings. Shadow distance 60 m.
- **River as a compass**: `RiverSound` keeps a water sound at the nearest bank.
- **Minimap trails**: `TrailMap` paints a trail onto the minimap once you have walked it, saved per
  character.
- **Ten new curios** (Discovery Log entries) at the clearings and landmarks.
- `Tools/test-terrain.ps1`: a bot walks the stops, takes `terrain-*.png` into `Builds/Logs`, reads
  the frame rate, binds, gathers and wakes the Stone Ring.
- **Trees and plants from a CC0 pack**: Quaternius' Stylized Nature MegaKit, free Standard tier
  (`Art/Nature`, licence beside it), rebuilt by `Editor/WorldBuilder.Nature.cs` onto the stylized
  shader: pines, broadleaves, gnarled twisted trees for the trail roofs and the deep woods, dead trees,
  ferns, plants, mushrooms, leaf litter, bushes, clearing grass and flowers, mossy rocks. The leaf
  atlases are the pack's white cuts coloured from the palette (no autumn reds); the shader gained a
  `_Cull` switch for the leaf cards. One LOD that culls in the fog plus the importer's generated mesh
  LODs. Without the pack the procedural kit is used. `Builds/Logs/terrain-packs-compare.png` shows
  the two side by side.

## Balance: the power curve to level 50

- `Runtime/Data/Balance.cs` holds the curve (enemy health and damage, player health, effective stats, kill XP) and
  the item budget (weapon DPS, set armour, stat points by item level). Rules are in `docs/BALANCE.md`.
- Every equippable item has an item level (`ItemLevels` in `ContentTables.Items.cs`). Commons have plain names.
- **Water Road > Check Balance** reports every item against its budget; the EditMode tests in
  `Assets/WaterRoad/Tests/Editor` fail if the curve or an item drifts. `Tools\test-balance.ps1` runs them in batch mode.

## Items: the Reborn, the dungeon, Greg's camp, and ultra rares

- **Reborn town and dungeon gear** leans Inventor (INT and WIS, iron, purple cloth); **Greg's Chosen** drop gear
  that leans Warrior. Commons keep plain names; the named rares come from bosses and named enemies (the Stair
  Keeper, the Librarian, Greg, Ezra) and, rarely, their followers.
- **Ultra rares** (`ItemDef.ultra`): a third tier above rare, with an orange name and tile frame and a world
  announcement. Budget x1.5 and 2 stat points over the rare budget (docs/BALANCE.md). One roll per boss kill,
  shared by the group like rares: The Index (Librarian, 5%), the Catching Rod and the First Eye (Ezra, 8%),
  The Splinter and Greg's Tally (Greg, 10%).
- Named items keep their name in loot messages.

## Greg's Bandits, his town on the rock, and the Light slot (12-14)

Code: `Editor/WorldBuilder.Bandits.cs` (the rock, the bridge, the town, the tent), `Editor/ContentTables.Bandits.cs`
(the Commanders, lights, spears and knives, Greg's stores, the G-Spear), `Runtime/World/Wilds.cs` (the rock's shape),
`Server/GameServer.Greg.cs` (the fight).

- **Bandits** (ids still `raider` and `raider_archer`, so saves and spawners keep working): rogues with spears and
  knives, low health (0.7), hard hits, and a **backstab** (`EnemyDef.backstab`, +80% from more than 100 degrees behind
  you, "gets behind you and stabs you in the back!"). A bandit works round behind you while you are busy with someone
  else (`Npc.Move`). Skirmishers throw short spears. They all wear a red sash, and they still say the creed.
- **Greg's town**: a sheer rock east of Watch Hill (`Wilds.Rock`, top at 66 m) that only **Greg's bridge** reaches,
  from just east of the summit stones, over the plunge pool, on two trestles. On top: a rim fence, a gate with torches,
  sheet-metal sheds (forge with a chimney, stores, bunkhouse, workshop), a water tower, stacked crates and tins, and a
  crane whose cable goes down over the south edge. Curios: the bridge, the stores, the crane.
- **No hordes**: one or two bandits to a spot, 16 m and more apart, standing their posts (`NpcSpawner.wander = 0`;
  -1 keeps the old 9 m roam). The three Plains camps are spread the same way. Bandits who die wake at the broken stone
  and walk home only if the navmesh has a whole path (`NpcSpawner.WalkableBetween`), else they come back at their post.
- **Greg's tent** at the back: Greg (12) and **Commander Hask** and **Commander Dell** (11, `bandit_commander`), one
  camp. Ordinary fight mechanics plus the Creed (Readying every 20 s, an Inventor snare or stun breaks it; under 40%
  he comes on faster). The Commanders' backstab is +160% (bandits +80%), landing from your back third; any
  backstabber you are not facing circles behind you: keep them in front, snare them, or kill them first.
  (First pass had +220% and Commanders that circled even when watched: three level-10 bots died in ~6 s.) Greg's drops: as before, plus the rare **G-Spear** (shock spear, 15%, its
  own roll). Then put your hand on the broken stone for the ending, as before.
- **Greg's stores** (bandit loot, `ItemKind.Ration`, stack 5, ten minutes): tinned meat (+8% damage), hard biscuit
  (+10% armour), black coffee (+8% move speed), small beer (+20% health and energy regen).
- **The Light slot** (`EquipSlot.Light`, socket `eq:Light`, under the figure beside the off hand): `ItemDef.light`
  1 to 3. A dim candle (+1) comes with the welcome kit, torches (+2) drop from bandits, glass orbs (+3) from the
  Reborn (the Stair Keeper 25%). `GearVisual` hangs it at your hip with a point light over your shoulder (6, 9.5,
  13 m; candles and torches flicker); everyone sees everyone's.
- Test: `Tools\test-play.ps1 -Test bandits` (food buffs, a torch, the bridge, the town, a bandit and a Commander,
  the rock from below, the Reborn square); `-Test greg`, `-Test m8` and `-Test story` go to the tent.

## Seeing: nameplates, the target ring and line of sight

- **Nameplates**, bars and damage numbers hide behind walls and terrain. Your own target keeps its plate.
- **Target ring** (`Hud.TargetRing.cs`): a see-through coral ring under your target that breathes, with swells
  running round it and soft ripples rolling out. It is sized from the body, not the weapon, and reads through grass.
- **Line of sight** for spells and ranged attacks, players and enemies alike: walls, buildings and terrain block;
  people and creatures don't. "You can't see your target." Ranged enemies without a clear shot move in. Arc Chain
  only jumps between enemies that can see each other.
- Dev: `/spawnhidden enemy [lv]`, `/sees` (names what blocks the view). Tests: `-Test plates`, `-Test ring`.

## Floating combat text

- Numbers are bigger, slower, outlined, fan out, and start clear of the nameplate (`Hud.Floats.cs`).
- Colour by who hit whom: **yellow** damage you deal, **red** damage you take, **green** healing, **white** your
  group's or anyone's damage on an enemy you are fighting. Regen ticks don't pop.
- Interface window (O): number size, number speed, a toggle per kind, and a sample button. Test: `-Test floats`.

## Dialog: questions already asked

Replies you have already picked come back below the new ones in gray italics with an ASKED tag, still pickable.
Remembered per character (flag `asked:<talker>/<option>`). Only plain questions with fixed answers are marked.
Test: `-Test asked`.

## A gentler start

- **Rebirth Sickness** lasts level + 10 seconds (`Rules.RebirthSeconds`).
- **Calm spawners** (`NpcSpawner.calm`): the level 1-2 boars, rabbits and deer between the Waking Stone and the Ford
  fight alone (no kin joining, no call for help) and never flee. Wolves leave calm ground alone.

## Animals and ambient critters

- **New animals**: rabbits (1-2, fearful) and deer (2-4, neutral, some stags) on the boar fields; brown bears (6-7,
  wary) in the far woods by the Plains. Boars are now levels 1-3, wolves 2-5 (the Den Mother stays 6).
- **Wolves hunt** any other animal within 24 m, and both fight to the death; wolves rest 1-2 minutes after a kill.
  **Pack Howl**: once a fight, a wolf howls and wolves within 18 m deal 20% more damage for 15 s.
- **Ambient critters** (client only, `World/Critters.cs`): fish in the water, crabs on the shore, butterflies over
  the fields, scorpions and snails on the Plains. Never fought, a handful near the player.
- Bodies come from the paid Animal pack deluxe, kept out of git: `python Tools/import_store_assets.py animals`,
  then **Water Road > Build Animals**. Without it, blocked-out bodies are used. Test: `-Test animals`.

## The skeleton model

Skeletons use a free CGTrader model that may be used but **not redistributed, so it is never committed**
(`Assets/ThirdParty/Skeleton` is git-ignored). `python Tools/import_store_assets.py skeleton` copies it from
`C:\Users\bruce\water-road-skeleton-src`; Build World makes the dungeon's skeletons and the bank's from it, each
holding only what it can drop (mace, shield, bow, staff, rusty sword; the bound fight bare-handed), and their
hits say so ("clubs", "slashes", "shoots", "sears", "claws"). Without the model, the dungeon uses KayKit's
skeletons and the bank's skeletons are blocked out. Test: `-Test skeleton`.

## Ground and grass

`Editor/WorldBuilder.Ground.cs`, run by Build World: structured ground textures with real height and relief, a
noise-roughened paint map so edges wander, the `WaterRoad/Ground` terrain shader (frayed edges, damp rims at living
edges, anti-tiling, fade with distance), tuned by a `GroundProfile` per biome. Knee-high grass and ground cover as
GPU-instanced terrain details placed by zone (short turf openings in tall Plains grass, lush glades, flower drifts,
reeds, moss), small props (pebbles, stones, twigs), weathered bedrock on slopes, and cloud shadows. `GroundLife`
and `AmbientLife` run the wind and the critters. Test: `Tools\test-ground.ps1 -Tag <name>`.

## Painted icons and face plates

Item and skill icons and NPC face plates are painted on Bruce's PC with ComfyUI (Juggernaut XL v9) from a locked
style prompt: `Tools/icons/gen_icons.py`, `manifest.json`, `picks.json` (the best of three per id). The results live
in `Resources/Icons/{Items,Skills,Faces}`; raw paintings go to the git-ignored `IconsRaw/`. The HUD draws icons by
id in the bag, tooltips, hotbars and crafting; the talk window shows the painted face if there is one, the live
portrait otherwise. Test: `Tools\test-icons.ps1`.

## Dungeon crawls and the Cloakroom Stone (12-14)

- **The front door** asks: **Normal** (the dungeon as always) or **Crawl**. A crawl can only begin when nobody is
  in the house; it wakes the whole house fresh. Rules: nothing killed respawns until the crawl ends, everything
  under the hill has +10% health, kills give 10% less XP, and a tally (killed / total, %, time) shows top centre
  (Hud.Crawl.cs). Counted: everything the dungeon's spawners place (the Librarian too) plus Ezra if she is home;
  raised dead and the basement waves are not.
- **One dungeon, shared state**: whoever goes down while a crawl runs is in it (the door offers to join; waking at
  the Cloakroom Stone counts too). Five minutes with nobody below ends it and normal respawns resume. A character may
  start a crawl once an hour (joining is free), so a fresh dungeon can't skip boss timers.
- **Rewards**: at 50% each crawler gets 3% of a level in XP; at 100% 10% of a level, a crawler's cache (one
  Librarian/Ezra rare each, 5% chance of an ultra instead), a server-wide line with the time, flags `crawl_clears`
  and `crawl_best` (seconds).
- **The Cloakroom Stone** (`cellar_stone`; the Cellar Stone until 12-23): a bindable monolith in the cloakroom off the hall, scaled to fit under
  the ceiling. Its safe ring is only the room (`Monolith.safeRadius` 11 m, same floor only); `underground` keeps it
  out of `/tpm n` and place names. Since 12-14 it stands in the landing room's north-east nook by the stairs with a 6 m
  ring, so the guard fights in the room are not inside its safe zone.
- Code: GameServer.Crawl.cs. Dev: `/crawl [start|end|kill n]`, `/tpm cellar_stone`. Test: `Tools\test-play.ps1 -Test crawl`
  (needs Build World: the stone is new scenery).

## Stamina, swimming, the river and bridges, and the camera (12-14)

- **Stamina** (PlayerMotor.Swim.cs, Hud.Stamina.cs): one pool for anything that takes breath. Size and refill
  come from STR and DEX (`Rules.MaxStamina`: 100 at 10/10, +2 a STR point, +3 a DEX point; `Rules.StaminaRegen`:
  12/s at 10/10). Shift running costs 10/s; walking or standing refills it after 0.8 s. Run it dry and you are
  winded (no running until it is back to 30%). A small bar under your character shows only while it is in use
  or filling. Scripted bots run free on land unless their script says `tire on`.
- **Swimming**: past waist deep (1.1 m, `Water.SwimDepth`) you swim with head and shoulders out; Space rises,
  Ctrl dives. Treading water costs 1.5/s, swimming 3.5/s, Shift swimming 8/s, diving 2/s more. At zero you swim
  at half speed and **drown**: the server takes 10% of max health a second (dead in ~10 s, cause "the river")
  while you really are in deep water (GameServer.Swim.cs). Under the surface the fog goes murky teal.
- **The river** is deep in the middle now: a 2.4 m channel (`WorldLayout.RiverBed` 6.6, `ChannelCut`) with the
  old wading shelf along the banks. In the channel the current (`Water.Current`) carries you east and throws you
  back at your own bank faster than anyone swims, so it can't be swum across. It is a few lines of arithmetic on
  the swimmer, no simulation, so it costs no frame time.
- **Bridges**: the Ford's gravel bar is gone; the Ford has a railed plank bridge (the road to the Reborn town),
  and two more cross to the Plains' far side at x 1335 and 1765 (`Wilds.PlankBridgeX`, WorldBuilder.Bridges.cs),
  plus the old log bridge at x 1010.
- **NavMesh**: deep water is its own area, "Water" (index 3, `Water.NavArea`): land animals and people keep out
  of it (and give up on a swimmer), eels still swim it.
- **Camera** (PlayerMotor.Camera.cs, World/CameraFade.cs): walls, cliffs and the ground pull the camera in at once
  and it eases back out; trees, bushes, posts and small props (capsule colliders, small footprints, or none) do
  not move it but fade with a 4x4 screen-door dither while they stand between you and the camera
  (`_DitherFade` in Shaders/Stylized.shader, set per object; shadows stay).
- Test: `Tools\test-play.ps1 -Test swim` (sprint drain and refill, pushed back by the current, dive, drowning,
  the four bridges, fps by the river, camera in the woods and the dungeon). Bot commands: `stamina`, `tire on|off`,
  `dive <s>`.

## Money, drops, dungeon tuning, Mend and companions (Bruce's end-of-day list, 12-14)

- **Gold and silver** (`Money` in ItemDef.cs, GameServer.Money.cs): 100 silver to the gold, kept in the character
  flag `coin` (in silver). People, robed folk and skeletons drop coin (65% x LUCK, 1-3 x level silver, split in
  the group); animals don't. Every item has a `SellValue` (gear by item level, x4 rare, x6 boss, x12 ultra; quest
  items 0). **Selling**: Nkem and Sela, in the Landing, have "I've got things to sell" in their talk; it opens
  the bag with a Sell button (and Shift+right-click) while you stand near them. They also sell candles, torches and
  a ration. Dev: `/coin [n]`, `/coin sell [slot]`.
- **Basic gear drops**: on top of the visible gear an enemy carries, a kill may drop one plain common piece of its
  level (15% people and skeletons, 8% beasts from level 2, x LUCK). **Lights**: skeletons, readers, shades and the
  Reborn surgeons under the hill drop candles, torches and orbs now (3-7% each, the Librarian 50%).
- **Enemy gear works from its real numbers**: an armed enemy's damage scales by its weapon's DPS against the curve
  for its level (0.75x to 1.6x), and a shield gives its block. No flat bonus for carrying things.
- **Zones forget you**: going up or down stairs, through the hill door or out of the crawl drops every enemy's hate
  for you, clears your target, and gives 4 s of grace before anything new notices you.
- **Smaller things**: a dead enemy is cleared from everyone's target; dungeon drips are rarer; **Options** has two
  combat toggles, "Start attacking when something hits me" and "Start attacking when I use an offensive skill"
  (`/opt auto_hit|auto_skill 0|1`, kept with the character).
- **Mend** (Warrior, level 6, `field_mend`): heals 20-50% of missing health. Out of combat it always works; in
  combat the chance is 75% + 3%/CON + 1%/INT (35-95%), and a small LUCK roll (1-10%) fumbles it for 20% of max
  health.
- **Companions** (GameServer.Companions.cs, Npc.Companion.cs, ContentTables.Companions.cs): NPC "players" who walk
  with you. They take your level, follow, catch up through stairs and long runs, fight what you fight or what comes
  for either of you, get their breath back between fights, keep their own loot from shared kills and wear anything
  better (said in the loot chat), and show in the party frame. Their kills count as yours. Talk to one to see what
  they carry or send them away. If one goes down they catch you up 25 s later.
  - **Juno and Bram were taken out 12-18** (Bruce); the system stays. **Wendz** (key `w`) replaces Bram: see
    "The story up to Ezra" below.
  - State is in flags `comp:<key>` (met, with, waiting) and their gear in `comp:<key>:gear`.
    Dev: `/companion w [reset|with]`. Test: `Tools\test-play.ps1 -Test eod`.

## Later list (12-16)

- **Day and night** (`World/DayNight.cs`, `Atmosphere.cs`, sky shader stars): one day per ration dawn, 2 real hours;
  the sun is up about 62% of it (sunrise 6:00, sunset near 21:00 on the 24-hour face). The sun crosses east to west,
  warms at sunrise and sunset; at night a dim blue moon, stars and low ambient (never black; carried lights matter).
  The server's clock is sent with the player state so every client matches. A line in chat at sunset. Dev: `/time`
  shows it, `/time hh[:mm]` moves it for everyone (saved as world value `clock_shift`).
- **Dual Wield** (Warrior passive, level 6; ability `dual_wield`, `AbilityDef.passive`): a one-handed weapon in the off
  hand (not beside a two-handed one: bows, staffs, spears, pole blades, anything with reach over 3.1 m,
  `ItemDef.TwoHanded`). It swings on its own timer 20% slower, hits for 50% (+1% per 2 DEX over 10, max +10%), 10%
  less likely to hit, and its stats count at half (`CombatRules.Offhand*`). A second one-handed weapon goes to the
  empty off hand by itself; drag works too. Passives show in K with "Passive" and never go on the hotbar.
- **Hits from behind** (`CombatRules.BehindScale`): any melee hit in the back third lands 25% harder, both ways.
  Greg's bandits and Commanders keep their own bigger backstab (0.8 / 1.6) instead, and still can't crit with it.
  Chat says "from behind".
- **Companions** (Juno, Bram): they only follow for now. When you run from a fight (running, not swinging, 9 m+ from
  the foe) they break off and run with you. They never leave for good: turned down, sent away ("Wait for me at my
  stone") or left unanswered, they wait at your bound stone (state `waiting`; old `gone` / `done` read the same) and
  come back with you when asked there. Stuck (barely moved for 4 s, 10 m+ away) or 45 m+ behind, they warp to you. Juno no longer leaves after your next death; Bram no longer leaves at level 5.
- **Followers tab** (character sheet, between Skills and Options): everyone met so far, in your group or waiting; Add to group / Remove from anywhere (`/follower add|remove a|b`). A follower who cannot join shows why with the button off: dead, mid-fight (checked on Add), or a story bar set by the flag `comp:<key>:busy` = reason.
- **Mechanical Med Kit** (Inventor, level 3, `med_kit`): heals you or the friend you target (player or companion) for
  50% of their full health; half your Charge, 1.5 s to ready, 60 s cooldown. Icon prompt in `Tools/icons/manifest.json`.
- **World map** (M, or click the minimap or "World map (M)" under it; `Hud.Map.cs`, `GameServer.Map.cs`): the valley picture with the trails you have found; gold ! pins where each open thread leads next (marker, stone, person, or nearest enemy to kill), blue ? pins for places found, cyan stones you have unlocked (came within 12 m of, flag `stone:<id>`, or bound; bound one ringed). Things under the hill are drawn at the hill door. Hover for details; click a thread or place to point the compass at it (cleared on arrival or second click); click a stone (or Go in the list) to be carried there once per game day (`/maprecall <id>`, flag `maprecall` = dawn index; not mid-fight). The minimap clock now shows the time of day.
- The death fade and flash screen are dark instead of white (the mouse shows).

## Cutscenes (12-22)

Every one is storyboarded and approved first (`Tools/storyboard/README.md`), then built in Timeline with Cinemachine 3.
The first is **the raid at the Waking Stone**: 9 shots, 37 s.

- **The player is reusable** (`Scripts/Runtime/Cutscene/`): `Cutscene.Play(id, done)` loads `Resources/Cutscenes/<id>`,
  a prefab with the Timeline (one Cinemachine clip per shot, and a track of spoken lines), one CinemachineCamera per
  shot with its move (`ShotCamera`: the storyboard's own metres and lens), and the scene's `CutsceneStage`. It hides the
  HUD, takes the keys, draws the bars and lines, and puts everything back the same way at the end, on Esc, on a death,
  or if the player or the connection goes.
- **Water Road > Build Cutscenes** (`CutsceneBuilder`) makes the Timeline and the prefab from the storyboard's
  `scene.json` (lengths and lines) and the camera table for that scene. Run it after changing either; the results are
  committed. For a new scene: a `CutsceneStage`, a camera table, one line in `Build`.
- **People** in a scene are stand-ins on your client only: `StandIn` (a modular person in the look and gear you give it,
  played by the game's animations or posed by aiming bones) and `RobedActor` (a Reborn that can kneel, lean and use
  its hands). `RaidScene` keeps everyone real, and the trees across the view, out of the picture until the last shot.
- **The server** (`GameServer.Scenes.cs`, `PlayScene`) first does everything the scene leads to (move, quest step, flag),
  then lets the client show it. Meanwhile the player is `Vitals.Protected`: no damage, not noticed, not a target. When
  the client reports back (watched, skipped or couldn't play it), or after a minute without an answer, what follows runs.
- The scene's time of day is its own (`DayNight.HoldSky` / `ReleaseSky`, look only).
- Tests: `raidscene` (watched, hurt then skipped, killed half-way, never twice; again with `-Keep` for after a logout),
  `raidvideo` and `raidpocket` (filmed with `-scenevideo <folder>`; raidpocket has the note destroyed). Bot commands
  `waitscene` and `skipscene`; a bot whose script has neither gets the raid in chat lines, as before there were scenes.

## The story up to Ezra: Mom's snack, the raid, Wendz (Bruce's beats 2 and 3, 12-18)

The raid opens with the first storyboarded cutscene (see "Cutscenes" below). Code: `Server/GameServer.Wendz.cs`, the quest
`stop_ezra` in `StoryTables.cs`, Ezra's new answers in `GameServer.Dungeon.cs`.

- **Mom's snack** (beat 2): the welcome kit now holds one comfort snack for your era: a honeyed nut cake in a leaf
  (Stone Age) or a warm chocolate chip cookie (Modern). Its tooltip says it looks and smells exactly like the one Mom
  used to make. Eating it (use it from the bag) gives no stats, shows "...It's identical to Mom's. How?" and logs
  "Someone knows what my mother baked." under Things that were wrong. Characters who took the kit earlier find it in
  the stone's cylinder at their next touch of a stone (flag `snack`; eaten = `snack:eaten`).
- **Companions talk only when targeted**: the E prompt for a group mate shows only while you have them targeted
  (`NpcTalk.Available`), and the server checks the same. Juno and Bram are gone.
- **The screaming** (beat 3): at level 4 (any level from 4 for older characters), wherever you are on the bank,
  you hear screaming from the Waking Stone: a toast, then a chat line every half minute naming the direction. The
  quest "Stop Ezra" puts a pin on it.
- **The raid**: within 170 m of the stone the scene is there for you: six new arrivals lie dead round the stone
  (`story_arrival`, laid down without being corpses), five Reborn acolytes go through their things, and a tall one in
  purple goes from body to body reading their notes. They are story people: they never attack.
- **Wendz**: at 70 m the cutscene plays, once per character (flag `wz:scene`): she hauls you into the brush 58 m east
  of the stone (always the same spot; the shots are composed from it) and you see what the Reborn do and what the tall
  one is looking for. You come out of it crouched beside her and she talks to you (target her and press E to talk
  again). The dead go on waking at the stone one by one and get searched again; the chat lines that used to tell it
  (`RaidBeats`) are only sent when a client couldn't play the scene.
  Topics: what's happening, who the Reborn are, what the tall one is reading (and what your note said), who leads
  them (Ezra: under the hill), and Greg (somebody feeds him). "We can't just watch this" -> she marks Ezra on your
  map and insists; "Lead the way" makes her your companion, "Not yet" sends her to wait at your stone. The raid walks
  off east when she joins. Afterwards the notes in the shallows can be read (every one different), and Ruth has a
  new question ("Where were you when the Reborn came?": in her hut; they never go in).
- **She leads**: while the quest has somewhere to go she walks ahead and waits when you fall 15 m behind ("This
  way!"): the Reborn gate, the house's stairs up to the Librarian (if you lack the
  words) and the clock warden (the key), the hatch, the hearth, the iron door, and 10 m short of the cat. Fights come first, as
  before. She remarks once at each stage: Greg's tins and coffee stacked at the Reborn gate is the first Greg hint.
- **Ezra, caught**: the quest step completes on the capture (a capture from before the quest reached that step
  doesn't count). Her first words use your name and ask whether Mom's snack was still warm (or say it will stay warm
  if you never ate it). New questions: why her people were at the Waking Stone (she reads every note looking for
  one; she quotes yours, or tells you yours is still sealed: that finishes the quest), how she knows (your death, by
  era), and Greg (his tins, coffee and stamped knives on a river with no factories, "enjoy his bridge while it's
  there"). Each lands in Things that were wrong. She now stays 10 minutes after the capture (was 3).
- Dev: `/wendz [step n | reset]`. Test: `Tools\test-play.ps1 -Test ezra` (kit and cookie, the screams, the raid,
  Wendz's talk, the lead, the gate, the hill, the basement, the capture and Ezra's answers, Ruth).


## Bot playthrough of the first hour (on demand)

Double-click `Tools\playthrough.bat` (or run `Tools\playthrough.ps1`). It never runs by itself. A bot makes a new
character on its own throwaway server and plays Ruth's quest, the Ford, hunting to level 4, the bridge, the Reborn
town and the dungeon until Ezra appears (her fight is left out: it is being redesigned), then goes back to the
Waking Stone for the raid's cutscene, which it sits through, checking that control comes back. Then it opens a report of crashes, softlocks, stuck points and balance drift
(against the 15 to 21 s fight target, and against the last run of the same kind). Your save isn't touched.

- `-Quick` cuts the hunting short; `-Class warrior` or `-Class both`; `-Builds Test` plays the test builds.
- Reports are kept in `Builds\Playthroughs\<time>-<class>\report.html`, with both logs and screenshots.
- The bot is `Scripts/Runtime/Dev/Playthrough*.cs`, started by the client flag `-playthrough full|quick|story -report DIR`.
- `-Story` goes where the story leads and talks to everyone (`Playthrough.Story.cs`). Every run writes `story.md`, all the
  player was told in order, with pictures (`StoryRecord.cs`). `Tools/story-reader.md` says how to have somebody who
  knows nothing about the game read it and say what they think is going on.
