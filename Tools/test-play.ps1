# Unattended play tests: a dev server (test commands on) and scripted bot clients. They use port 7771
# (-Port), so a server already running on the usual 7770 is left alone.
#   powershell -ExecutionPolicy Bypass -File Tools\test-play.ps1 -Test m3
# Each bot logs in (making its account and character if needed) and runs a BotScript
# (see Assets/WaterRoad/Scripts/Runtime/BotScript.cs). The server's [WaterRoad] lines and
# the bots' own lines are printed at the end; screenshots land in Builds\Logs.
param([string]$Test = 'm3', [switch]$Keep, [int]$Width = 960, [int]$Height = 540, [int]$QuitAfter = 240, [int]$Port = 7771, [string]$Builds = '', [string]$ServerDir = '', [string]$ClientDir = '')
if (($Test -eq 'anim' -or $Test -eq 'swim') -and -not $PSBoundParameters.ContainsKey('QuitAfter')) { $QuitAfter = 420 }   # the long ones
# -Builds Test runs Builds\ServerTest and Builds\ClientTest (WaterRoadBuilds.BuildAllTest) instead of the launcher's builds.
# -ServerDir / -ClientDir run builds from any other folder (e.g. a worktree's builds copied somewhere Windows lets them run).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$logs = Join-Path $root 'Builds\Logs'
$db = Join-Path $logs "test-$Test.db"
New-Item -ItemType Directory -Force $logs | Out-Null
if (-not $Keep) { Remove-Item "$db*" -ErrorAction SilentlyContinue }

# name, login, character, script
$tests = @{
  'm3' = @(
    @('ash', 'alice:river123', 'Ash:stone_age:building',
      "wait 1; say /status; walk 118 466 20; client; say /tpm 1; wait 1; interact; wait 1; say /status; say /hurt 40; wait 0.5; say /status; sit; wait 8; say /status; sit; shot $logs\m3-ash-bound.png; say /die; wait 3; say /status; client; say /die; wait 3; say /status; client; shot $logs\m3-ash-respawn.png; say /tp 400 330; wait 1; say /hurt 9999; wait 3; client; say /status; quit"),
    @('wren', 'bob:river456', 'Wren:modern:electronics',
      "wait 3; say hello from the riverbank; say /who; say /tpm 4; wait 1; interact; wait 1; say /status; shot $logs\m3-wren-plains.png; say /die; wait 3; client; say /status; quit")
  )
  # The playtest log (GameServer.Playtest.cs): fights won, a push against the north wall (stuck), a real death, a test
  # death, a bind and the dungeon. Then: Tools\heatmap.ps1 -Logs Builds\Logs\test-heatmap-playtest
  'heatmap' = @(
    ,@('mara', 'mara:river1222', 'Mara:modern:building',
      "waitintro; say /class warrior; say /level 4; say /give rusty_sword; wait 1; equip rusty_sword; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; say /tp 266 510; wait 3; fight feral_boar 60; wait 8; fight feral_boar 60; wait 8; say /heal; say /tp 345 680; wait 2; say /despawn 60; walk 345 790 20; wait 1; walk 345 680 15; say /tp 400 520; wait 2; say /level 1; say /spawn grey_wolf 6; wait 1; target grey_wolf; attack; wait 25; say /tp 420 520; wait 3; say /die; wait 5; say /level 8; say /dng 0; wait 3; fight bone_minion 60; wait 9; say /status; quit")
  )
  'm4' = @(
    @('fen', 'carol:river789', 'Fen:stone_age:building',
      "wait 2; say /tp 266 510; wait 5; say /invite Moss; wait 3; say /group; say /npcs; target feral_boar; attack; wait 5; shot $logs\m4-fen-fight.png; fight feral_boar 70; say /status; client; fight feral_boar 70; say /status; say /xp 250; wait 1; spend STR; spend CON; wait 1; say /status; say /tp 600 520; wait 2; say /spawn grey_wolf 3; wait 1; fight grey_wolf 60; say /npcs; client; say /status; quit"),
    @('moss', 'dave:river012', 'Moss:modern:electronics',
      "wait 4; say /tp 326 490; wait 3; say /join; wait 3; fight feral_boar 70; client; say /level 5; say /tp 780 380; wait 2; say /spawn grey_wolf 4; wait 1; target grey_wolf; attack; wait 4; shot $logs\m4-moss-wolves.png; say /spawn grey_wolf 4; wait 4; say /npcs; walk 700 380 20; wait 6; say /npcs; client; say /status; quit")
  )
  'm5' = @(
    @('kit', 'erin:river345', 'Kit:stone_age:building',
      "wait 2; view; say /skills; say /tp 266 510; wait 3; fightwith feral_boar 70 taunt,kick; say /level 3; view; say /skills; say /tp 309 513; wait 2; talk builder; choose job:builder; wait 1; shot $logs\m5-kit-builder.png; choose bye; say /tp 266 510; wait 2; say /spawn feral_boar 3; wait 1; fightwith feral_boar 60 taunt,brace,warcry; say /level 7; say /skills; client; quit"),
    @('lux', 'fran:river678', 'Lux:modern:electronics',
      "wait 3; view; say /tp 326 490; wait 3; fightwith feral_boar 70 spark,galvanic_snare; say /level 6; view; say /skills; say /tp 640 520; wait 2; say /spawn grey_wolf 3; say /spawn grey_wolf 3; say /spawn grey_wolf 3; wait 2; use lamp_of_clarity; wait 3; say /energy; target grey_wolf; use arc_chain; wait 3; shot $logs\m5-lux-arc.png; fightwith grey_wolf 60 spark,galvanic_snare,arc_chain; client; say /status; quit")
  )
  'later' = @(
    @('tess', 'tess:river919', 'Tess:stone_age',
      "waitintro; say /class warrior; say /level 6; view; say /skills; say /give rusty_sword; say /give raider_machete; wait 1; equip rusty_sword; equip raider_machete; wait 1; say /gear; view; window bag; wait 1; shot $logs\later-dual-bag.png; window bag; say /tp 266 510; wait 3; fight feral_boar 70; say /status; say /time 12; wait 2; shot $logs\later-noon.png; say /time 20:30; wait 2; shot $logs\later-sunset.png; say /time 1; wait 2; shot $logs\later-night.png; say /time 12; say /companion w with; wait 4; sheet Followers; wait 1; shot $logs\later-followers.png; window bag; say /follower remove w; wait 2; say /follower add w; wait 4; say /tpm 1; wait 1; say /tpm 2; wait 1; window map; wait 1; shot $logs\later-map.png; close map; say /tpm 1; wait 2; say /maprecall forest_2; wait 3; say /where; say /maprecall forest_2; say /log; quit"),
    @('ivo', 'ivo:river920', 'Ivo:modern',
      "waitintro; say /class inventor; say /level 3; view; say /skills; say /hurt 40; wait 1; say /status; use med_kit; wait 3; say /status; use med_kit; say /tp 266 510; wait 3; fight feral_boar 70; say /status; quit")
  )
  'carry' = @(
    ,@('lumen', 'lumen:river1217', 'Lumen:stone_age',
      "waitintro; view; say /time 1 quiet; say /give dim_candle; equip dim_candle; wait 3; say /gear; shot $logs\carry-candle.png; say /give torch; equip torch; wait 2; shot $logs\carry-torch.png; say /give glass_orb; equip glass_orb; wait 2; shot $logs\carry-orb.png; say /time 12 quiet; wait 3; shot $logs\carry-orb-noon.png; say /time 1 quiet; say /tp 479 462; wait 4; walk 475 456 10; wait 2; shot $logs\carry-orb-river.png; equip torch; wait 2; shot $logs\carry-torch-river.png; say /dng 0; wait 4; shot $logs\carry-torch-dungeon.png; say /gear; quit")
  )
  'sheet' = @(
    ,@('sela', 'sela:river818', 'Sela:stone_age',
      "waitintro; say /class warrior; say /level 7; say /echo mend; say /magic death; wait 1; view; sheet Gear; wait 1; shot $logs\sheet-gear.png; sheet Stats; wait 1; shot $logs\sheet-stats.png; sheet Skills Abilities; hover sk:kick; wait 1; shot $logs\sheet-abilities.png; hover; sheet Skills Special; hover sk:magic; wait 1; shot $logs\sheet-special.png; hover; sheet Skills Skills; hover sk:making; wait 1; shot $logs\sheet-skills.png; hover; sheet Skills Actions; hover sk:sit; wait 1; shot $logs\sheet-actions.png; hover; hotbar 6 act:sit; wait 1; view; slot 6; wait 1; say /status; slot 6; window Options; wait 1; shot $logs\sheet-options.png; window Character; wait 1; shot $logs\sheet-c.png; quit")
  )
  'classes' = @(
    @('cora', 'cora:river515', 'Cora:stone_age',
      "waitintro; say /skills; view; say /tpm 1; wait 1; interact; wait 2; shot $logs\classes-stone.png; choose class:electronics; wait 2; say /skills; say /bag; view; say /level 4; wait 1; say /skills; view; window Expertise; wait 1; shot $logs\classes-skills.png; window Expertise; say /tp 309 513; wait 2; talk builder; wait 1; choose job:builder; wait 1; say /log; quit"),
    @('dex', 'dex:river516', 'Dex:modern',
      "waitintro; wait 2; say /tpm 1; wait 1; interact; wait 2; choose class:building; wait 2; say /skills; view; hover hot2; wait 1; shot $logs\classes-tooltip.png; hover; hotbar 1 kick; wait 1; view; say /level 7; wait 1; say /skills; view; use brace; wait 0.6; use warcry; wait 1; shot $logs\classes-buffs.png; say /tp 266 510; wait 3; fightwith feral_boar 60 kick,taunt,brace,warcry,quick_wall,fortify; say /tp 934 463; wait 2; talk tinkerer; wait 1; choose job:tinkerer; wait 1; say /log; quit")
  )
  'm6' = @(
    @('ash6', 'gina:river111', 'Hale:stone_age:building',
      "wait 2; say /tp 200 446; wait 2; gather wood 2; gather reeds 2; gather stone 1; say /bag; craft sharpened_stick; equip sharpened_stick; say /gear; say /give boar_hide 3; craft hide_cap; equip hide_cap; say /gear; say /tpm 1; wait 1; interact; wait 1; interact; wait 1; useitem ration_xp; say /status; say /dawn; wait 7; interact; wait 1; say /bag; say /invite Bea; wait 4; say /tp 266 510; wait 3; fightwith feral_boar 70 taunt,brace; say /give rusty_sword; equip rusty_sword; say /gear; say /tpto Bea; wait 2; targetplayer Bea; give boar_hide; window bag; wait 1; shot $logs\m6-hale-bag.png; say /bag; quit"),
    @('bea', 'hank:river222', 'Bea:modern:electronics',
      "wait 6; say /join; wait 2; say /give eel_organ 1; say /give copper_ore 1; craft eel_cell; useitem eel_cell; say /give lean_to 1; useitem lean_to; wait 1; sit; say /hurt 20; wait 4; say /status; window craft; wait 1; shot $logs\m6-bea-craft.png; wait 1; window craft; say /tp 326 490; wait 4; fightwith feral_boar 70 spark,galvanic_snare; wait 150; say /bag; quit")
  )
  'm7' = @(
    @('wren', 'iris:river333', 'Wren:modern:building',
      "wait 1; shot $logs\m7-intro.png; waitintro; log; say /tp 118 458; wait 3; say /tpm 1; wait 1; talk greeter_1; wait 1; shot $logs\m7-greeter.png; choose q:where; wait 1; choose ask:long; wait 1; choose bye; say /tpm 1; wait 1; interact; wait 2; say /bag; say /tp 309 511; wait 3; log; say /slip; talk builder; wait 1; say /tpm 2; wait 1; interact monolith:forest_2; wait 1; choose bye; say /log; say /tp 329 504; wait 2; talk elder; choose start:hum; say /tpm 2; wait 3; say /tp 351 504; wait 2; talk dana; choose q:hum; say /flash; say /die; wait 3; shot $logs\m7-wren-flash.png; wake; wait 8; say /tp 585 541; wait 3; say /tpm 2; wait 1; interact; wait 2; say /give scorched_shard; useitem scorched_shard; say /tp 341 511; wait 2; talk tinkerer; choose q:shard; talk elder; choose q:shard; wait 1; say /log; say /tp 1440 224; wait 4; echo sight_of_makers; wait 3; shot $logs\m7-wren-sight.png; wait 1; say /log; log; window log; wait 1; shot $logs\m7-wren-log.png; quit"),
    @('kai', 'jonah:river444', 'Kai:stone_age:electronics',
      "waitintro; say /tpm 1; wait 1; interact; wait 1; say /quest where done; say /flash; say /die; wait 9; wake; say /tpm 1; say /quest fire; say /give wood 3; say /give stone 2; wait 1; say /tp 137 477; wait 3; say /log; echo recall; wait 6; say /where; say /echo mend; say /hurt 25; wait 1; say /status; echo mend; wait 13; say /status; say /give carved_bone; useitem carved_bone; say /tp 329 504; wait 2; talk elder; choose q:bone; wait 1; say /tp 800 553; wait 3; say /log; say /die; wait 9; wake; wait 2; log; quit")
  )
  'art' = @(
    ,@('pia', 'pia:river888', 'Pia:modern:building',
      "waitintro; say /tp 126 474; wait 4; walk 134 479 10; wait 2; shot $logs\art-monolith-near.png; say /tp 330 474; wait 4; walk 330 483 10; wait 2; shot $logs\art-village.png; say /tp 330 466; wait 4; walk 330 460 10; wait 2; shot $logs\art-dock.png; say /tp 127 461; wait 4; walk 126 464.5 10; wait 2; shot $logs\art-cairn.png; walk 122 468 10; wait 2; say /tp 372 534; wait 4; walk 377 538 10; wait 2; shot $logs\art-halo.png; walk 386 545 10; wait 3; log; quit")
  )
  'bots' = @(
    ,@('lead', 'lead:river999', 'Lead:modern:building',
      "waitintro; say /level 6; say /give rusty_sword; equip rusty_sword; say /tp 266 510; wait 3; dev /bots add 3; wait 30; dev /bots list; dev /bots status; wait 3; shot $logs\bots-group.png; walk 334 470 30; wait 4; shot $logs\bots-follow.png; dev /devpanel; wait 1; shot $logs\bots-panel.png; dev /devpanel; say /spawn feral_boar 5; say /spawn feral_boar 5; wait 1; target feral_boar; fight feral_boar 90; wait 2; shot $logs\bots-fight.png; fight feral_boar 90; wait 6; dev /bots status; wait 3; say /hurt 60; wait 2; dev /bots stay; walk 300 470 30; wait 3; dev /bots follow; wait 8; say /despawn 80; say /npcs; say /respawn all; wait 3; say /npcs; dev /fly; wait 1; walk 360 520 15; dev /fly; wait 3; client; say /tp 640 520; wait 12; say /spawn grey_wolf 6; say /spawn grey_wolf 6; say /spawn grey_wolf 6; wait 1; target grey_wolf; fight grey_wolf 90; wait 4; shot $logs\bots-wolves.png; dev /bots status; wait 4; dev /bots dismiss; wait 8; quit")
  )
  'people' = @(
    ,@('lead', 'lead:river999', 'Lead:modern:building',
      "waitintro; say /level 6; say /give rusty_sword; equip rusty_sword; say /tp 266 510; wait 3; dev /bots add 3; wait 30; cam 200 5 8; wait 1; shot $logs\people-group.png; cam 160 4 4; walk 340 466 30; shot $logs\people-run.png; wait 6; cam 210 5 10; sit; wait 4; shot $logs\people-sit.png; sit; wait 2; say /spawn feral_boar 3; wait 1; target feral_boar; attack; wait 1.2; cam 90 4 8; shot $logs\people-fight1.png; wait 0.6; shot $logs\people-fight2.png; fight feral_boar 90; cam 150 6 14; wait 1; shot $logs\people-after.png; cam off; dev /bots dismiss; wait 6; quit")
  )
  # The Reborn estate from outside in (Bruce 12-23): the tower from the Waking Stone, the river road, the gate, the
  # maze, the yard and the house; then a fight at the gate, one with the eels and one in the glasshouse.
  'reborn' = @(
    @('vex', 'vex:river313', 'Vex:modern:building',
      "waitintro; say /level 7; say /god; say /time 13; say /tpm 1; say /tp 158 476; wait 6; face 108; cam 14 5 0; wait 3; shot $logs\estate-from-stone.png 2; say /time 20; wait 3; shot $logs\estate-from-stone-dusk.png 2; say /time 13; say /tp 640 420; wait 6; face 95; cam 0 6 8; wait 2; shot $logs\estate-road.png; say /estate gate; wait 5; face 180; cam 0 7 6; wait 1; shot $logs\estate-gate.png; stats 2; say /npcs; say /estate 170 186; wait 3; face 180; cam 0 6 5; wait 1; shot $logs\estate-forecourt.png; stats 2; say /estate maze; wait 3; face 90; cam 0 5 12; wait 1; shot $logs\estate-maze.png; say /estate sundial; wait 2; face 90; cam 0 5 12; wait 1; shot $logs\estate-sundial.png; say /estate out; wait 3; face 235; cam 0 7 6; wait 1; shot $logs\estate-out.png; say /estate yard; wait 3; face 225; cam 0 8 5; wait 1; shot $logs\estate-yard.png; stats 2; say /estate court; wait 3; face 180; cam 0 8 2; wait 1; shot $logs\estate-court.png; stats 2; say /npcs; quit"),
    @('mara', 'mara:river313', 'Mara:modern:building',
      "waitintro; say /level 7; say /god; say /time 13; say /estate graves; wait 6; face 180; cam 0 7 8; wait 1; shot $logs\estate-graves.png; say /estate 74 29; wait 2; face 160; cam 15 4 6; wait 1; shot $logs\estate-undertaker.png; interact talk:undertaker; wait 1; shot $logs\estate-undertaker-ask.png; choose undertaker:why; wait 1.5; shot $logs\estate-undertaker-says.png; choose bye; wait 1.5; shot $logs\estate-undertaker-goes.png; wait 8; shot $logs\estate-undertaker-gone.png; say /estate 76 38; wait 2; face 180; cam 0 3 18; wait 1; shot $logs\estate-name.png; say /estate 52 27; wait 2; face 180; cam 0 3 8; wait 0.3; shot $logs\estate-static1.png; wait 0.7; shot $logs\estate-static2.png; interact estate:static; wait 1; chat 3; shot $logs\estate-static3.png; say /estate glass; wait 4; face 270; cam 0 5 8; wait 2; shot $logs\estate-glass.png; walk 755 210 6; cam 40 4 8; wait 1; shot $logs\estate-glass-in.png; fight reborn_botanist 60; say /estate pond; wait 3; face 0; cam 0 6 10; wait 1; shot $logs\estate-pond.png; walk 805 264 6; wait 3; shot $logs\estate-eels.png; say /tp 812 277; wait 2; fight screaming_eel 60; say /estate orchard; wait 3; face 0; cam 0 7 6; wait 1; shot $logs\estate-orchard.png; quit"),
    @('odd', 'odd:river313', 'Odd:modern:building',
      "waitintro; say /level 7; say /god; say /time 13; say /estate front; wait 5; face 180; cam 0 5 6; interact estate:walk_front; wait 1; chat 2; shot $logs\estate-walk-front.png; walk 738 350 5; say /where; say /estate walk; wait 3; face 0; cam 0 5 6; shot $logs\estate-walk-shut.png; interact estate:walk_yard; wait 1; chat 2; shot $logs\estate-walk-opening.png; wait 3; shot $logs\estate-walk-open.png; walk 738 364 25; say /where; window map; wait 1; shot $logs\estate-map.png; close map; say /estate huts; wait 3; face 0; cam 0 7 8; wait 1; shot $logs\estate-huts.png; say /tpm quiet; wait 3; face 0; cam 0 7 8; shot $logs\estate-quiet.png; interact; wait 2; say /status; say /estate gate; wait 3; fight reborn_acolyte 60; say /estate court; wait 2; walk 738 250.6 20; close Log; interact stairs:hill; wait 1; shot $logs\estate-door.png; choose crawl:normal; wait 0.3; shot $logs\estate-door-fade.png; wait 4; say /where; shot $logs\estate-door-hall.png; quit")
  )
  # The Reborn house inside (12-23): Hal looks into every room, Una walks the real way through (the card, the closet, the
  # toys, up to the clock for the key, down the hatch and in at the hearth), Sib tries the words, the boards and the well.
  'house' = @(
    @('hal', 'hal:river313', 'Hal:modern:building',
      "waitintro; say /level 10; say /god; say /dng room hall 0.5 0.93; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-hall.png 2; stats 2; say /dng room dining 0.5 0.92; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-dining.png; say /dng room kitchen 0.8 0.5; wait 2.5; face 90; cam 0 2.6 3.2; wait 1; shot $logs\house-kitchen.png; say /dng room music 0.5 0.9; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-music.png; say /dng room hunt 0.5 0.1; wait 2.5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-hunt.png; say /dng room drawing 0.85 0.5; wait 2.5; face 90; cam 0 2.6 3.2; wait 1; shot $logs\house-drawing.png; say /dng room servants 0.5 0.1; wait 2.5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-servants.png; say /dng room chapel 0.5 0.2; wait 2.5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-chapel.png; say /dng room gallery 0.92 0.5; wait 2.5; face 90; cam 0 2.6 3.2; wait 1; shot $logs\house-gallery.png 2; stats 2; say /dng room bay 0.5 0.15; wait 2.5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-bay.png; say /dng room master 0.5 0.9; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-master.png; say /dng room nursery 0.8 0.8; wait 2.5; face 135; cam 0 2.6 3.2; wait 1; shot $logs\house-nursery.png; say /dng room sick 0.5 0.9; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-sick.png; say /dng room nursery2 0.2 0.8; wait 2.5; face 225; cam 0 2.6 3.2; wait 1; shot $logs\house-nursery2.png; say /dng room library 0.5 0.92; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-library.png 2; stats 2; say /dng room map 0.5 0.9; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-map.png; say /dng room still 0.5 0.9; wait 2.5; face 180; cam 0 2.6 3.2; wait 1; shot $logs\house-still.png; say /dng room clock 0.5 0.12; wait 2.5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-clock.png 2; stats 2; quit"),
    @('una', 'una:river313', 'Una:modern:building',
      "waitintro; say /level 10; say /god; say /dng forget; say /dng hill; wait 5; interact stairs:hill; wait 1; chat 2; shot $logs\house-door.png; choose crawl:normal; wait 4; say /where; say /npcs; say /dng room dining 0.5 0.9; wait 2; interact house:card; wait 1; chat 2; shot $logs\house-card.png; interact house:closet; say /dng room drawing 0.2 0.5; wait 2; interact stairs:hearth; wait 1; chat 2; shot $logs\house-hearth-shut.png; say /dng 0; wait 2; walk 645.5 -95.6 15; say /where; interact stairs:up_hall; wait 0.3; shot $logs\house-fade.png; wait 3; say /where; say /npcs; say /dng room nursery 0.5 0.5; wait 2; shot $logs\house-toy1.png; interact house:toy_ball; wait 1; interact house:toy_horse; wait 2; shot $logs\house-toy2.png; say /dng room nursery2 0.5 0.5; wait 3; chat 3; shot $logs\house-toy3.png; say /dng room backstair 0.6 0.5; wait 2; interact stairs:up_back; wait 3; say /where; say /npcs; say /dng room clock 0.5 0.2; wait 3; fight reborn_warden 90; wait 2; chat 4; shot $logs\house-key.png; say /dng room clock 0.74 0.3; wait 2; interact stairs:hatch; wait 4; say /where; say /dng room drawing 0.2 0.5; wait 2; interact stairs:hearth; wait 3; shot $logs\house-hearth-open.png; interact stairs:hearth; wait 4; say /where; shot $logs\house-hidden-stair.png; say /npcs; quit"),
    @('sib', 'sib:river313', 'Sib:modern:building',
      "waitintro; say /level 10; say /god; say /dng 3; wait 5; face 0; cam 0 2.6 3.2; wait 1; shot $logs\house-wine.png; say /dng room work 0.1 0.5; wait 3; face 270; wait 1; shot $logs\house-work.png 2; stats 2; say /npcs; say /dng words; say /dng room work 0.9 0.3; wait 2; walk 1002.1 -89.5 10; interact talk:lab_door; wait 1; shot $logs\house-worddoor.png; choose dng:openup; wait 3; say /where; say /dng room water 0.05 0.5; wait 3; face 270; cam 0 1.4 2.5; wait 1; shot $logs\house-water.png 2; stats 2; say /status; walk 975 -85 6; wait 3; say /status; chat 3; say /where; shot $logs\house-water-in.png; say /dng room water 0.05 0.5; wait 2; walk 983.45 -88 8; walk 983.45 -79.95 12; walk 975.85 -79.95 12; walk 975.85 -81.85 8; walk 970.15 -81.85 12; walk 970.15 -76 12; say /where; shot $logs\house-longstep.png; walk 969.5 -57 25; say /where; wait 2; shot $logs\house-deep.png 2; stats 2; say /dng room shaft 0.5 0.1; wait 2; shot $logs\house-shaft.png; interact stairs:well; wait 1; chat 2; say /where; quit")
  )
  # The tombstone's cutscene (Cutscene/EstateScene.cs): Eda's screenshots through it and a second touch after; Ivo is hurt
  # in it (nothing may land) and presses Esc; Ode can't be shown it (no scene in the script) and is told it in words.
  'estatescene' = @(
    @('eda', 'eda:river313', 'Eda:modern:building',
      "waitintro; say /level 7; say /god; say /estate forget; say /estate 52 27; wait 8; close Log; face 180; interact estate:static; wait 2.2; shot $logs\estatescene-d1.png; wait 0.9; shot $logs\estatescene-d2.png; wait 1.1; shot $logs\estatescene-d2b.png; wait 2.0; shot $logs\estatescene-d3.png; wait 2.6; shot $logs\estatescene-d4.png; wait 1.6; shot $logs\estatescene-d4b.png; wait 2.3; shot $logs\estatescene-d5.png; wait 1.9; shot $logs\estatescene-d5b.png; wait 2.4; shot $logs\estatescene-d6.png; wait 2.2; shot $logs\estatescene-d7.png; wait 1.8; shot $logs\estatescene-d7b.png; wait 1.8; shot $logs\estatescene-d8.png; waitscene; wait 1; shot $logs\estatescene-after.png; chat 3; interact estate:static; wait 1; chat 2; quit"),
    @('ivo', 'ivo:river313', 'Ivo:modern:building',
      "waitintro; say /level 7; say /estate forget; say /estate 52 27; wait 8; interact estate:static; wait 3; say /hurt 40; skipscene; shot $logs\estatescene-skipped.png; say /status; chat 4; quit"),
    @('ode', 'ode:river313', 'Ode:modern:building',
      "waitintro; say /level 7; say /god; say /estate forget; say /estate 52 27; wait 8; interact estate:static; wait 2; chat 4; say /log; quit")
  )
  'estatescenevideo' = @(
    ,@('eda', 'eda:river313', 'Eda:modern:building',
      "waitintro; say /level 7; say /god; say /estate forget; say /estate 52 27; wait 8; close Log; face 180; interact estate:static; waitscene; quit", '-scenevideo BUILDLOGS\estatevideo')
  )
  'bridgeguards' = @(
    ,@('pike', 'pike:river717', 'Pike:modern:electronics',
      "waitintro; say /wendz open; say /level 4; say /god; say /tp 590 482; wait 5; face 180; cam 0 6 12; wait 1; shot $logs\bridgeguards-north.png; say /npcs; cam off; walk 590 440 25; wait 2; say /npcs; walk 590 431 25; wait 1.5; say /npcs; cam 20 5 10; wait 0.5; shot $logs\bridgeguards-pulled.png; cam off; fight reborn_acolyte 60; fight reborn_acolyte 60; say /npcs; quit")
  )
  'skeleton' = @(
    ,@('rib', 'rib:river919', 'Rib:modern:electronics',
      "waitintro; say /level 10; say /god; say /dng room hall 0.5 0.4; wait 4; say /despawn 40; wait 1; say /spawn bone_minion 3; say /spawn bone_guard 3; say /spawn bone_archer 3; say /spawn bone_mage 3; say /spawn bone_reader 3; wait 1.2; cam 0 3 8; shot $logs\skeleton-dungeon-come.png; wait 4; cam 70 3 6; shot $logs\skeleton-dungeon-attack1.png; wait 0.6; shot $logs\skeleton-dungeon-attack2.png; wait 0.6; cam 200 3 6; shot $logs\skeleton-dungeon-attack3.png; wait 0.8; shot $logs\skeleton-dungeon-attack4.png; say /npcs; fight bone_guard 40; wait 0.8; cam 120 3 8; shot $logs\skeleton-dungeon-death.png; cam off; say /tp 622 382; wait 5; cam 0 5 10; shot $logs\skeleton-town.png; say /despawn 30; wait 1; say /spawn skeleton 3; say /spawn bound_skeleton 3; wait 4; cam 70 3 6; shot $logs\skeleton-town-attack1.png; wait 0.7; shot $logs\skeleton-town-attack2.png; cam 250 3 6; wait 0.5; shot $logs\skeleton-town-attack3.png; say /npcs; fight skeleton 40; wait 1; cam 120 3 8; shot $logs\skeleton-town-death.png; cam off; say /tp 770 288; wait 6; face 180; cam 35 5 14; wait 1; shot $logs\skeleton-pet.png; say /npcs; quit")
  )
  'dungeon' = @(
    ,@('wick', 'wick:river414', 'Wick:modern:electronics',
      "waitintro; say /level 10; say /god; say /dng hill; wait 4; face 180; shot $logs\dungeon-hill.png; interact; wait 1; shot $logs\dungeon-door-choice.png; choose crawl:normal; wait 4; shot $logs\dungeon-cellars.png; cam 0 9 16; wait 1; shot $logs\dungeon-cellars-cam.png; cam off; say /npcs; say /dng room larder 0.5 0.5; wait 2; fight bone_minion 70; say /bag; say /dng room library 0.5 0.6; wait 4; shot $logs\dungeon-stacks.png; say /npcs; fight bone_reader 70; say /dng lab; wait 3; shot $logs\dungeon-lab.png; interact; wait 1; choose dng:leave; wait 3; interact; wait 1; shot $logs\dungeon-door.png; choose dng:openup; wait 2; say /dng words; interact; wait 1; choose dng:openup; wait 3; say /where; say /dng room ezra 0.5 0.2; wait 4; shot $logs\dungeon-basement.png; say /dng ezra; wait 2; say /dng cat; wait 6; say /npcs; cam 60 4 20; wait 1; shot $logs\dungeon-cat.png; cam off; interact; wait 1; shot $logs\dungeon-cat-talk.png; choose ezra:pet; wait 3; choose bye; cam 60 7 10; wait 0.5; shot $logs\dungeon-ezra-robe.png; say /dng phase 2; wait 4; cam 60 10 12; wait 0.5; shot $logs\dungeon-golem.png; say /dng phase 3; wait 4; cam 60 7 10; wait 0.5; shot $logs\dungeon-robe-magic.png; say /dng phase 4; wait 5; cam 60 6 10; wait 0.5; shot $logs\dungeon-woman.png; cam off; interact; wait 1; shot $logs\dungeon-offer.png; choose ezra:ask:pain; wait 1; choose ezra:take:pain; wait 2; say /bag; say /log; quit")
  )
  'crawl' = @(
    ,@('tally', 'tally:river818', 'Tally:modern:electronics',
      "waitintro; say /level 8; say /god; say /dng hill; wait 4; face 180; interact; wait 5; shot $logs\crawl-door.png; choose crawl:start; wait 5; shot $logs\crawl-cellars.png; say /crawl; say /npcs; say /dng room larder 0.5 0.5; wait 2; fight bone_minion 70; wait 1; say /crawl; shot $logs\crawl-tally.png; say /tpm cellar_stone; wait 3; face 20; cam 0 3 9; wait 1; shot $logs\crawl-stone.png; cam off; say /dng room hall 0.5 0.6; face 90; cam 0 3 4; wait 1; shot $logs\crawl-stone-wide.png; wait 1; face 0; cam 0 2.5 0; wait 1; shot $logs\crawl-stone-side.png; cam off; say /tpm cellar_stone; wait 2; interact; wait 1; say /status; say /die; wait 7; say /status; close Log; shot $logs\crawl-woke-at-stone.png; say /crawl kill 12; wait 1; say /crawl; shot $logs\crawl-half.png; say /crawl kill; wait 2; close Log; shot $logs\crawl-cleared.png; say /bag; say /dng hill; wait 4; face 180; interact; wait 5; shot $logs\crawl-door-join.png; choose bye; say /crawl end; say /crawl; quit")
  )
  'plates' = @(
    ,@('lin', 'lin:river717', 'Lin:modern:electronics',
      "waitintro; say /level 10; say /god; say /dng room hall 0.5 0.5; wait 4; say /despawn 40; wait 1; say /spawnhidden bone_archer 8; wait 2; untarget; wait 1; tab; untarget; plates; shot $logs\plates-hidden.png; target bone_archer; wait 1; say /sees; plates; shot $logs\plates-hidden-targeted.png; use spark; wait 1.5; chat 4; say /god; wait 10; client; chat 8; say /god; untarget; say /dng room library 0.5 0.6; wait 4; say /despawn 40; wait 1; say /spawnhidden bone_mage 8; wait 2; untarget; tab; untarget; plates; shot $logs\plates-hidden2.png; target bone_mage; wait 1; say /sees; use spark; wait 1.5; chat 3; untarget; say /tp 330 470; wait 4; say /despawn 30; wait 1; say /spawn feral_boar 3; wait 2; untarget; tab; wait 1; say /sees; use spark; wait 2; chat 3; attack; wait 4; plates; cam 120 5 30; wait 1; shot $logs\plates-ring.png; cam off; quit")
  )
  'ring' = @(
    ,@('rin', 'rin:river919', 'Rin:modern:electronics',
      "waitintro; say /level 10; say /god; say /tp 330 470; wait 4; say /despawn 30; wait 1; say /spawn feral_boar 3; wait 2; target feral_boar; wait 1; walk target 3.5; face target; cam 25 7 35; wait 1; shot $logs\ring-grass-1.png; wait 0.5; shot $logs\ring-grass-2.png; wait 0.5; shot $logs\ring-grass-3.png; face target; cam 20 5 22; wait 0.5; shot $logs\ring-grass-low.png; cam off; untarget; say /dng room hall 0.3 0.5; wait 4; say /despawn 40; face 90; client; say /spawn bone_minion 3; wait 2; target bone_minion; wait 1; walk target 3.5; face target; cam 25 7 35; wait 1; shot $logs\ring-dungeon-1.png; wait 0.5; shot $logs\ring-dungeon-2.png; wait 0.5; shot $logs\ring-dungeon-3.png; face target; cam 20 5 22; wait 0.5; shot $logs\ring-dungeon-low.png; cam off; quit")
  )
  'floats' = @(
    ,@('sol', 'sol:river818', 'Sol:modern:electronics',
      "waitintro; say /level 10; say /tp 330 470; wait 4; say /despawn 30; wait 1; floatsample; wait 0.8; shot $logs\floats-sample.png; wait 0.9; shot $logs\floats-sample2.png; wait 2; floats; say /spawn feral_boar 10; wait 1.5; fight feral_boar 5; shot $logs\floats-fight.png; wait 1.2; shot $logs\floats-fight2.png; say /killall 15; say /xp 60; say /give bone 2; wait 0.4; shot $logs\floats-kill.png; wait 0.5; shot $logs\floats-kill2.png; wait 0.6; shot $logs\floats-kill3.png; wait 1.5; floats; chat 6; quit")
    ,@('tam', 'tam:river819', 'Tam:stone_age:building',
      "waitintro; say /level 10; say /god; say /tp 331 471; wait 11; fight feral_boar 25; wait 0.4; shot $logs\floats-tam-kill.png; wait 2; floats; quit")
  )
  'animals' = @(
    ,@('bob', 'bob:river919', 'Bob:modern:building',
      "waitintro; say /level 10; say /god; say /tp 640 520; wait 4; say /despawn 60; wait 1; say /spawn deer 3; say /spawn deer 3; say /spawn rabbit 2; say /spawn feral_boar 3; say /spawn brown_bear 6; wait 2; cam 30 4 9; wait 1; shot $logs\animals-herd.png; cam 120 3 6; wait 0.5; shot $logs\animals-herd2.png; say /npcs; say /spawn grey_wolf 4; say /spawn grey_wolf 4; wait 3; cam 60 5 12; shot $logs\animals-hunt.png; wait 4; shot $logs\animals-hunt2.png; wait 30; say /npcs; cam 60 6 14; shot $logs\animals-after.png; say /despawn 60; wait 1; say /level 3; say /spawn grey_wolf 3; say /spawn grey_wolf 3; wait 1; target grey_wolf; attack; wait 5; cam 90 4 8; shot $logs\animals-howl.png; wait 8; say /status; cam off; say /level 10; say /despawn 60; quit")
  )
  'bodies' = @(
    @('brann', 'brann:river262', 'Brann:modern:building',
      "waitintro; wait 2; cam 200 3.2 8; wait 1; shot $logs\bodies-start.png; body; bodyhas Torso Peasant; bodylacks Hood; bodyhas Hair; bodyhas Beard; say /level 10; say /give hide_cap; say /give fur_wrap; say /give work_gloves; say /give hide_leggings; say /give boots; say /give rope_belt; say /give reed_cloak; say /give bone_bracers; wait 1; cam 165 2.8 6; wait 1; shot $logs\bodies-gear-before.png; equip hide_cap; equip fur_wrap; equip work_gloves; equip hide_leggings; equip boots; equip rope_belt; equip reed_cloak; equip bone_bracers; wait 1.5; shot $logs\bodies-gear-after.png; body; bodyhas Hood Ranger; bodylacks Hair; bodyhas Beard; bodyhas Torso Peasant; bodyhas Arms Ranger; bodyhas Feet Ranger; bodyhas Belt Ranger; bodyhas Shoulders Ranger; bodyhas Bracers Ranger; unequip Head; unequip Waist; unequip Feet; wait 1; body; bodylacks Hood; bodyhas Hair; bodylacks Belt; bodyhas Feet Peasant; equip hide_cap; equip boots; wait 1; bodyhas Hood; bodyhas Feet Ranger; say /give rusty_sword; say /give bark_shield; equip rusty_sword; equip bark_shield; wait 1; body; say /tpto Isla; wait 3; body Isla; bodyhas Hood / Isla; bodylacks Hair Isla; bodylacks Beard Isla; targetplayer Isla; face target; cam 100 4.5 8; wait 1; shot $logs\bodies-two.png; cam 280 4.5 8; wait 1; shot $logs\bodies-two-b.png; dev /bots add 2; wait 28; cam 195 6.5 10; wait 1; shot $logs\bodies-group.png; say /spawn feral_boar 10; wait 1; target feral_boar; attack; wait 2.5; cam 95 4.5 8; shot $logs\bodies-fight.png; fight feral_boar 60; cam 190 7 12; wait 2; shot $logs\bodies-group-after.png; cam off; dev /bots dismiss; wait 3; say /tpm 1; wait 2; talk greeter_1; wait 1; choose bye; cam 200 4 8; wait 1; shot $logs\bodies-ruth.png; cam off; quit", '-look m3211'),
    @('isla', 'isla:river263', 'Isla:stone_age:electronics',
      "waitintro; wait 3; body; bodyhas Hair Long; bodylacks Beard; bodyhas Torso Peasant; say /level 10; say /give purple_hood; say /give purple_robe; say /give purple_trousers; say /give felt_boots; say /give iron_mitts; say /give purple_sash; say /give hunting_bow; wait 1; equip purple_hood; equip purple_robe; equip purple_trousers; equip felt_boots; equip iron_mitts; equip purple_sash; equip hunting_bow; wait 1.5; body; bodyhas Hood; bodylacks Hair; bodyhas Torso; bodyhas Arms Ranger; bodyhas Belt; unequip Head; wait 1; bodyhas Hair Long; bodylacks Hood; equip purple_hood; wait 40; body Brann; bodyhas Hood / Brann; bodyhas Shoulders / Brann; wait 70; quit",
      '-look f4300 -createshot BUILDLOGS\bodies-create.png')
  )
  'p1214' = @(
    ,@('pip', 'pip:river1214', 'Pip:modern:building',
      "waitintro; say /class warrior; say /level 5; say /give rusty_sword; say /give bark_shield; equip rusty_sword; equip bark_shield; say /tp 330 470; wait 4; say /despawn 30; wait 1; cam 20 2.2 4; wait 1; shot $logs\p1214-idle-front.png; cam 160 2.2 4; wait 0.5; shot $logs\p1214-idle-back.png; say /spawn feral_boar 3; wait 1; target feral_boar; attack; wait 1.5; cam 150 3 5; shot $logs\p1214-drawn.png; fight feral_boar 40; wait 9; cam 150 3 5; shot $logs\p1214-sheathed.png; cam 60 2.5 3; wait 0.3; shot $logs\p1214-sheathed-side.png; cam off; say /spawn feral_boar 9; say /spawn feral_boar 9; wait 1; target feral_boar; use bait; wait 5; say /npcs; chat 4; wait 25; say /tpm quiet; wait 3; interact; wait 2; fight reborn_acolyte 50; say /npcs; say /god; say /dng hill; wait 4; face 180; interact; wait 5; choose crawl:start; wait 5; say /despawn 40; wait 1; say /spawn bone_guard 4; say /spawn bone_guard 4; say /spawn bone_guard 4; say /spawn bone_minion 4; say /spawn bone_archer 5; wait 2; say /npcs; cam 0 3 8; wait 1; shot $logs\p1214-gear.png; cam off; fight bone_guard 60; fight bone_guard 60; say /bag; say /spawn cellar_rat 4; say /spawn cellar_rat 4; wait 1; fight cellar_rat 40; say /npcs; say /god; say /die; wait 7; say /crawl; close Log; wait 1; shot $logs\p1214-crawl.png; window Options; wait 1; shot $logs\p1214-options.png; quit")
  )
  'weapons' = @(
    ,@('wade', 'wade:river1216', 'Wade:modern:building',
      "waitintro; say /class warrior; say /level 10; say /god; say /time 12; say /give rusty_sword; say /give rusty_sword; say /give rusted_mace; say /give iron_staff; say /tp 330 470; wait 4; say /despawn 30; wait 1; equip rusty_sword; wait 1; say /gear; cam 60 1.8 6; wait 0.5; shot $logs\weapons-sword.png; cam 120 1.8 6; wait 0.3; shot $logs\weapons-sword-b.png; say /spawn feral_boar 4; wait 1; target feral_boar; attack; wait 0.8; cam 90 2.5 8; shot $logs\weapons-sword-swing1.png; wait 0.35; shot $logs\weapons-sword-swing2.png; fight feral_boar 40; wait 9; cam 150 2 6; wait 0.3; shot $logs\weapons-sword-sheathed.png; cam 60 2 6; wait 0.3; shot $logs\weapons-sword-sheathed-side.png; equip rusty_sword; wait 1; say /gear; cam 20 2.2 6; wait 0.5; shot $logs\weapons-dual.png; cam 300 2.2 6; wait 0.3; shot $logs\weapons-dual-b.png; equip rusted_mace; wait 1; say /gear; cam 60 1.8 6; wait 0.5; shot $logs\weapons-mace.png; say /spawn feral_boar 4; wait 1; target feral_boar; attack; wait 0.8; cam 90 2.5 8; shot $logs\weapons-mace-swing.png; fight feral_boar 40; wait 9; cam 150 2 6; wait 0.3; shot $logs\weapons-mace-sheathed.png; equip iron_staff; wait 1; say /gear; cam 60 2.4 8; wait 0.5; shot $logs\weapons-staff.png; say /spawn feral_boar 4; wait 1; target feral_boar; attack; wait 0.8; cam 90 2.5 8; shot $logs\weapons-staff-swing.png; fight feral_boar 40; wait 9; cam 160 2.4 8; wait 0.3; shot $logs\weapons-staff-sheathed.png; cam off; say /dng 0; wait 4; say /despawn 40; wait 1; say /spawn bone_mage 3; wait 1.5; target bone_mage; walk target 3.5; face target; cam 25 4 12; wait 0.4; shot $logs\weapons-skel-mage.png; cam 330 4 12; wait 0.4; shot $logs\weapons-skel-mage-b.png; cam off; untarget; say /despawn 40; wait 1; say /spawn bone_guard 3; wait 1.5; target bone_guard; walk target 3.5; face target; cam 25 4 12; wait 0.4; shot $logs\weapons-skel-guard.png; cam 330 4 12; wait 0.4; shot $logs\weapons-skel-guard-b.png; cam off; untarget; say /despawn 40; wait 1; say /spawn bone_minion 3; wait 1.5; target bone_minion; walk target 3.5; face target; cam 25 4 12; wait 0.4; shot $logs\weapons-skel-minion.png; cam 330 4 12; wait 0.4; shot $logs\weapons-skel-minion-b.png; cam off; untarget; say /npcs; say /tp 622 382; wait 5; say /time 12; say /despawn 40; wait 1; say /spawn skeleton 3; wait 1.5; target skeleton; walk target 3.5; face target; cam 25 4 12; wait 0.4; shot $logs\weapons-skel-town.png; cam 330 4 12; wait 0.4; shot $logs\weapons-skel-town-b.png; cam off; untarget; say /npcs; quit")
  )
  'p1214b' = @(
    ,@('pip', 'pip:river1215', 'Pip:modern:building',
      "waitintro; say /class warrior; say /level 6; say /god; say /give rusty_sword; say /give bark_shield; equip rusty_sword; equip bark_shield; say /tp 330 470; wait 4; say /despawn 30; wait 1; say /spawn feral_boar 3; wait 1; target feral_boar; fight feral_boar 40; wait 9; cam 150 3 5; shot $logs\p1214b-sheathed-front.png; cam 20 3 5; wait 0.3; shot $logs\p1214b-sheathed-back.png; cam 60 2.5 3; wait 0.3; shot $logs\p1214b-sheathed-side.png; cam 150 2.2 3.5; wait 0.3; shot $logs\p1214b-idle-front.png; cam off; say /tp 793 207; wait 5; say /npcs; say /tp 760 195; wait 3; say /npcs; say /dng room hall 0.5 0.5; wait 5; say /npcs; wait 20; say /npcs; wait 20; say /npcs; quit")
  )
  'ezra' = @(
    ,@('vale', 'vale:river1218', 'Vale:modern',
      "waitintro; say /tpm 1; wait 1; say /where; interact monolith:forest_1; wait 2; choose class:building; wait 2; say /bag; hover; window bag; wait 1; shot $logs\ezra-bag.png; window bag; useitem warm_cookie; wait 1; note read; say /log; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; say /wendz; chat 4; walk 212 472 60; waitscene; chat 4; say /where; say /wendz; say /npcs; cam 200 4 8; wait 1; shot $logs\ezra-hidden.png; cam off; face 270; wait 1; shot $logs\ezra-raid.png; talk npc:companion_w; wait 1; shot $logs\ezra-wendz.png; choose wz:what; wait 1; choose wz:reborn; wait 1; choose wz:notes; wait 1; choose wz:mine; wait 1; choose wz:ezra; wait 1; choose wz:greg; wait 1; choose wz:stop; wait 1; shot $logs\ezra-insist.png; choose wz:go; wait 1; choose bye; wait 12; chat 6; say /wendz; say /npcs; wait 14; say /npcs; say /tp 560 478; wait 10; say /npcs; wait 8; say /npcs; cam 160 5 10; wait 1; shot $logs\ezra-lead.png; cam off; say /tp 700 406; wait 4; say /wendz; chat 4; say /dng hill; wait 4; say /wendz; interact; wait 1; choose crawl:normal; wait 4; say /npcs; say /dng room ezra 0.5 0.2; wait 4; say /wendz; chat 4; say /level 10; say /god; say /dng ezra; wait 2; say /dng cat; wait 6; target ezra; walk target 2; interact; wait 1; choose ezra:pet; wait 3; choose bye; target ezra; attack; say /dng phase 2; wait 4; say /dng phase 3; wait 4; say /dng phase 4; wait 5; say /wendz; target ezra; walk target 2; interact; wait 1; shot $logs\ezra-greeting.png; choose ezra:stone; wait 1; shot $logs\ezra-stone.png; choose ezra:died; wait 1; choose ezra:greg; wait 1; shot $logs\ezra-greg.png; choose bye; wait 3; say /wendz; chat 6; say /log; window log; wait 1; shot $logs\ezra-log.png; window log; say /tpm 1; wait 3; chat 3; talk greeter_1; wait 1; choose ruth:raid; wait 1; shot $logs\ezra-ruth.png; choose bye; say /log; quit")
  )
  # The raid cutscene (Cutscene/RaidScene.cs): watched through; hurt in the middle of it (nothing may land), then Esc;
  # killed in the middle of it. Then each walks up to the stone again: it must not play twice. Run it again with -Keep
  # and the same characters, back after a logout, must not see it either.
  'raidscene' = @(
    @('reva', 'reva:river1222', 'Reva:modern',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 1; choose bye; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; walk 212 472 60; waitscene; shot $logs\raidscene-watched.png; chat 6; say /tp 330 480; wait 3; walk 212 472 60; waitscene; say /wendz; quit"),
    @('skye', 'skye:river1222', 'Skye:modern',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 1; choose bye; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; walk 212 472 60; wait 3; say /hurt 40; skipscene; shot $logs\raidscene-skipped.png; say /status; chat 6; say /tp 330 480; wait 3; walk 212 472 60; waitscene; say /wendz; quit"),
    @('dorn', 'dorn:river1222', 'Dorn:modern',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 1; choose bye; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; walk 212 472 60; wait 5; say /die; wait 10; wake; wait 2; client; waitscene; say /status; say /wendz; quit")
  )
  # The same scene filmed: 30 frames a second and the sound into Builds\Logs\raidvideo (ffmpeg joins them). Slow. -QuitAfter 900
  'raidvideo' = @(
    ,@('mira', 'mira:river1222', 'Mira:modern',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 1; choose bye; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; walk 212 472 60; waitscene; quit", '-scenevideo BUILDLOGS\raidvideo')
  )
  'raidpocket' = @(   # the same with the note already destroyed: shot 7 finds an empty pocket
    ,@('pim', 'pim:river1222', 'Pim:modern',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 1; choose bye; note destroy; say /tp 590 492; wait 3; say /level 4; wait 4; say /tp 330 480; wait 2; walk 212 472 60; waitscene; quit", '-scenevideo BUILDLOGS\raidpocket')
  )
  'wendzlead' = @(
    ,@('lena', 'lena:river1219', 'Lena:stone_age',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; choose class:building; wait 2; say /level 5; say /god; wait 2; say /tp 560 478; wait 2; say /wendz step 2; wait 18; say /npcs; say /where; cam 90 6 14; wait 1; shot $logs\wendzlead-ahead.png; cam off; walk 600 470 30; wait 8; say /npcs; say /where; wait 20; say /npcs; quit")
  )
  # Melee spacing (Bruce 12-20): fast animals must stop in reach, not slide into the player and push them back.
  # The bot never moves; /near logs its exact position and each enemy's centre and reach distance.
  # The fighting (12-24): every weapon and most enemies, filmed frame by frame, then each outcome of a blow on its own.
  'anim' = @(
    ,@('finn', 'finn:river1224', 'Finn:modern:building',
      "waitintro; say /class warrior; say /level 20; say /time 12; say /give rusty_sword; say /give rusty_sword; say /give iron_staff; say /give short_spear; say /give bark_shield; say /give hunting_bow; say /tp 330 470; wait 4; say /despawn 60; wait 1; hud off; say /god; say /heal; say /spawn raider 14; wait 0.8; target raider; attack; wait 2.2; cam 90 3.4 8; record $logs\anim-fists 5 20; cam off; say /heal; fight raider 25; wait 1; equip rusty_sword; wait 1; say /heal; say /spawn raider 16; wait 0.8; target raider; attack; wait 2.2; cam 90 3.4 8; record $logs\anim-sword 6 20; cam off; say /heal; fight raider 25; wait 1; say /heal; say /spawn greg 16; wait 0.8; target greg; attack; wait 2.2; cam 90 4.4 8; record $logs\anim-greg 5 20; cam off; say /heal; fight greg 25; wait 1; say /heal; say /spawn raider_archer 7 root 12; wait 0.8; target raider_archer; say /arm short_spear; face target; wait 1.5; equip hunting_bow; attack; wait 0.5; cam 90 2.6 5; record $logs\anim-draw 3 20; untarget; cam 20 5 6; record $logs\anim-skirmisher 7 20; cam off; say /heal; fight raider_archer 25; wait 1; say /killall 60; equip iron_staff; wait 1; say /heal; say /spawn husk 16; wait 0.8; target husk; attack; wait 2.2; cam 90 3.4 8; record $logs\anim-staff 6 20; cam off; say /heal; fight husk 25; wait 1; equip short_spear; wait 1; say /heal; say /spawn bone_guard 16; wait 0.8; target bone_guard; attack; wait 2.2; cam 90 3.4 8; record $logs\anim-spear 5 20; cam off; say /heal; fight bone_guard 25; wait 1; equip hunting_bow; wait 1; say /heal; say /spawn grey_wolf 14; wait 0.8; target grey_wolf; attack; wait 2.2; cam 60 5 10; record $logs\anim-bow 5 20; cam off; say /heal; fight grey_wolf 25; wait 1; equip rusty_sword; equip rusty_sword; wait 1; say /heal; say /spawn bandit_commander 15; wait 0.8; target bandit_commander; attack; wait 2.2; cam 90 3.4 8; record $logs\anim-dual 6 20; cam off; say /heal; fight bandit_commander 25; wait 1; equip rusty_sword; equip bark_shield; wait 1; say /heal; say /killall 60; wait 1; say /spawn husk 5 root 2.4; wait 1; target husk; face target; wait 0.5; cam 90 3.4 8; blow in block 0 0.3; blow in parry 0 1.8; blow in dodge 0 3.3; blow in hit 12 4.8; blow in crit 20 6; blow in crit 90 7.6; record $logs\anim-guards 11 20; blow out parry 0 0.3; blow out dodge 0 1.8; blow out hit 9 3.2; blow out crit 90 4.8; blow out hit 9 7.5 kick; record $logs\anim-husk 9 20; cam off; say /killall 60; say /spawn feral_boar 13; wait 0.8; target feral_boar; attack; wait 1.5; cam 90 3.4 8; record $logs\anim-boar 4 20; cam off; fight feral_boar 25; say /heal; say /spawn husk 5 root 2.4; wait 1; target husk; face target; wait 0.3; face 90; cam 90 3.4 8; blow in hit 12 0.3; blow in crit 90 1.8; record $logs\anim-behind 5 20; cam off; say /killall 60; wait 1; cam 90 3 6; go 330 476; wait 1.6; jump go; record $logs\anim-land 2 20; cam off; say /class inventor; wait 1; say /heal; say /spawn husk 20 root 4; wait 1; target husk; face target; cam 90 6 8; use spark; record $logs\anim-cast 3 20; use arc_chain; record $logs\anim-stun 4 20; cam off; say /killall 60; say /tp 640 486; wait 3; go 640 420; wait 4; cam 90 4 6; record $logs\anim-swim 4 15; cam off; hud on; say /status; quit")
  )
  'meleestop' = @(
    ,@('stay', 'stay:river1221', 'Stay:modern:electronics',
      "waitintro; say /god; say /level 3; say /time 12; say /tp 640 520; wait 4; say /despawn 60; wait 1; say /near; face 0; say /spawn grey_wolf 3; say /spawn grey_wolf 3; say /near watch 6; wait 3.5; cam 90 4 12; shot $logs\meleestop-wolves-side.png; cam 0 6 40; shot $logs\meleestop-wolves-top.png; cam off; say /near; wait 3; say /killall 25; wait 1.5; face 180; say /spawn grey_wolf 3; say /spawn grey_wolf 3; say /near watch 6; wait 3.5; say /near; wait 3; say /killall 25; wait 1.5; face 0; say /spawn rabbit 3; wait 0.8; target rabbit; use spark; say /near watch 5; wait 3; cam 90 3 12; shot $logs\meleestop-rabbit-side.png; cam 0 5 45; shot $logs\meleestop-rabbit-top.png; cam off; say /near; wait 2.5; say /killall 25; wait 1.5; face 90; say /spawn rabbit 3; wait 0.8; target rabbit; use spark; say /near watch 5; wait 3; say /near; wait 2.5; say /killall 25; wait 1.5; face 45; say /spawn rabbit 3; wait 0.8; target rabbit; use spark; say /near watch 5; wait 3; say /near; wait 2.5; say /killall 25; wait 1.5; face 270; say /spawn rabbit 3; wait 0.8; target rabbit; use spark; say /near watch 5; wait 3; say /near; wait 2.5; say /killall 25; wait 1.5; say /near; say /npcs; quit")
  )
  'cookie' = @(
    ,@('crumb', 'crumb:river1220', 'Crumb:modern:building',
      "waitintro; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; say /bag; sheet Gear materials; wait 1; hover bagm0; wait 1; shot $logs\cookie-tooltip.png; hover; useitem warm_cookie; wait 1; shot $logs\cookie-eaten.png; say /bag; log; quit")
  )
  'firstspawn' = @(
    @('nell', 'nell:river1220', 'Nell:modern:building',
      "waitintro; wait 1.5; reach; client; shot $logs\firstspawn-ruth.png; wakers 8; cam 180 8 22; wait 0.5; shot $logs\firstspawn-strangers.png; wait 1.2; shot $logs\firstspawn-strangers2.png; cam 0 10 24; wait 0.5; shot $logs\firstspawn-strangers3.png; say /time 10 quiet; wait 2; cam 180 4 8; wait 0.5; shot $logs\firstspawn-day1.png; wait 0.8; shot $logs\firstspawn-day2.png; cam 150 3 5; wait 1.5; shot $logs\firstspawn-day3.png; cam off; shot $logs\firstspawn-day-ruth.png; wakers 20; interact; wait 2; shot $logs\firstspawn-talk.png; choose ruth:who; wait 1; choose bye; wait 1; log; quit"),
    @('odo', 'odo:river1221', 'Odo:stone_age:building',
      "waitintro; wait 1.5; reach; client; wakers 5; quit")
  )
  # Critter visits (12-20): a bot stands still by the Waking Stone; a butterfly (or a crab by the water) should come over.
  'critters' = @(
    ,@('wren', 'wren:river1220', 'Wren:modern:building',
      "waitintro; wait 2; cam 160 3.5 12; wait 10; shot $logs\critters-10s.png; wait 8; shot $logs\critters-18s.png; wait 7; shot $logs\critters-25s.png; cam 20 3.5 12; wait 1; shot $logs\critters-25s-b.png; wait 6; shot $logs\critters-32s.png; walk 150 500; shot $logs\critters-walked.png; cam off; quit")
  )
  # The Waking Meadow (12-22): looks over it from the stone, the river, the middle, the north wall and the tree line with
  # the frame rate at each. 'meadowlife': a level 1 newcomer stands in front of the wolves, three times: they must leave it be
  # and hunt the herds (server lines "hunt:"); then it fights a boar in the welcome kit, and hits a wolf.
  'meadow' = @(
    ,@('fern', 'fern:river1222', 'Fern:modern:building',
      ("waitintro; hud off; say /time 11 quiet; wait 2; " +
       "say /tp 150 474; wait 4; face 30; cam 0 4 8; wait 2; fps 3; shot $logs\meadow-1-stone.png; " +
       "say /tp 215 476; wait 4; face 0; cam 0 4 8; wait 2; fps 3; shot $logs\meadow-2-river-north.png; " +
       "say /tp 190 575; wait 4; face 90; cam 0 4 6; wait 2; fps 3; shot $logs\meadow-3-mid-east.png; face 270; wait 2; fps 3; shot $logs\meadow-4-mid-west.png; " +
       "say /tp 200 655; wait 4; face 170; cam 0 5 10; wait 2; fps 3; shot $logs\meadow-5-north-wall.png; " +
       "say /tp 262 540; wait 4; face 90; cam 0 4 6; wait 2; fps 3; shot $logs\meadow-6-treeline.png; " +
       "say /tp 420 520; wait 4; face 270; cam 0 4 6; wait 2; fps 3; shot $logs\meadow-7-from-woods.png; " +
       "say /tp 200 560; wait 3; face 60; cam 0 60 45; wait 2; fps 3; shot $logs\meadow-8-above.png; cam off; quit"))
  )
  'meadowlife' = @(
    ,@('sorrel', 'sorrel:river1222', 'Sorrel:modern:building',
      ("waitintro; say /time 11 quiet; say /tp 200 560; wait 3; " +
       "say /tpnpc grey_wolf 14; wait 2; say /near 3 grey_wolf; shot $logs\meadow-9-wolves.png; wait 5; say /near 3 grey_wolf; wait 5; say /near 3 grey_wolf; say /status; " +
       "say /tpnpc grey_wolf 5; say /near watch 8; wait 9; say /near 3 grey_wolf; shot $logs\meadow-10-wolves2.png; wait 25; say /near 3 grey_wolf; say /status; " +
       "say /tpnpc grey_wolf 5; say /near watch 8; wait 9; say /near 3 grey_wolf; say /status; chat 6; " +
       "say /give cloth_shirt; say /give cloth_pants; say /give cloth_wraps; say /give sharpened_stick; wait 1; equip cloth_shirt; equip cloth_pants; equip cloth_wraps; equip sharpened_stick; " +
       "say /tp 200 512; wait 1; say /near 3 feral_boar; wait 2; say /near 3 feral_boar; fight feral_boar 60; say /near 3 feral_boar; say /status; wait 6; say /near 3 feral_boar; say /heal; say /tp 200 560; wait 2; " +
       "say /god; say /tpnpc grey_wolf 3; say /near watch 30; say /near 3 grey_wolf; fight grey_wolf 4; say /near 3 grey_wolf; fight grey_wolf 22; say /near 3 grey_wolf; wait 6; say /near 3 grey_wolf; say /status; " +
       "say /tpnpc grey_wolf 3; say /near watch 30; say /near 3 grey_wolf; fight grey_wolf 4; say /near 3 grey_wolf; fight grey_wolf 22; say /near 3 grey_wolf; wait 6; say /near 3 grey_wolf; say /status; quit"))
  )
  # The meadow's herds (12-22): a level 1 newcomer stands within 5 m of a boar for over 20 s and must not be attacked
  # ("fighting Birch: 0", full health); then it hits a boar, which must fight back ("Engaged with Birch", health lost).
  'meadowboar' = @(
    ,@('birch', 'birch:river1222', 'Birch:modern:building',
      ("waitintro; say /time 11 quiet; say /tp 200 512; wait 3; say /status; say /near watch 26; " +
       "say /tpnpc feral_boar 2; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; " +
       "say /tpnpc feral_boar 2; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; " +
       "say /tpnpc feral_boar 2; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; " +
       "say /tpnpc feral_boar 2; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; wait 2; say /near 2 feral_boar; wait 4; say /status; " +
       "say /give sharpened_stick; wait 1; equip sharpened_stick; say /tpnpc feral_boar 2; say /near watch 12; fight feral_boar 6; say /near 2 feral_boar; say /status; fight feral_boar 40; wait 2; say /status; quit"))
  )
  'opening' = @(
    ,@('rue', 'rue:river131', 'Rue:modern:building',
      "waitintro; wait 2; shot $logs\opening-wake.png; cam 0 9 18; wait 1; shot $logs\opening-camp.png; cam off; log; talk greeter_1; wait 2; shot $logs\opening-ruth.png; choose ruth:who; wait 1; choose back; choose ruth:where; wait 1; choose back; choose ruth:cross; wait 1; shot $logs\opening-cult.png; choose back; choose ruth:new; wait 1; choose back; choose ruth:death; wait 1; choose back; choose q:where; wait 2; shot $logs\opening-wayon.png; choose bye; log; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; say /bag; log; note read; wait 1; log; window log; wait 1; shot $logs\opening-note.png; note destroy; equip cloth_shirt; equip cloth_pants; equip cloth_wraps; equip sharpened_stick; say /gear; say /tp 266 510; wait 3; fight feral_boar 70; say /give boar_hide 3; wait 2; log; shot $logs\opening-compass.png; say /tp 330 500; wait 4; log; quit")
  )
  # Stone download (12-20): your own respawn at your stone (shots after the death fade, then a clip), the rare cyan
  # corpse sweeps forced on (/sweeps 1) on a boar (shots, a clip), /wake and /sweep on a target, and the Reborn
  # coming back at the Quiet Stone (/killall then /comeback). Clips are PNG frames in Builds\Logs\stonewake-video.
  'stonewake' = @(
    ,@('sage', 'sage:river2012', 'Sage:modern:building',
      ("waitintro; say /level 8; say /time 12 quiet; say /tpm 1; wait 1; interact; wait 2; say /status; hud off; cam 180 3.5 10; wait 1; shot $logs\stonewake-bound.png; " +
       "say /die; wait 2.2; shot $logs\stonewake-w1.png; shot $logs\stonewake-w2.png; shot $logs\stonewake-w3.png; shot $logs\stonewake-w4.png; shot $logs\stonewake-w5.png; shot $logs\stonewake-w6.png; shot $logs\stonewake-w7.png; wait 2; shot $logs\stonewake-after.png; body; holo; " +
       "say /die; wait 1.4; record $logs\stonewake-video\wake 5 30; wait 1; body; holo; " +
       "say /god; say /sweeps 1; say /tp 266 510; wait 3; say /despawn 40; say /spawn feral_boar 1 root; wait 1.5; target feral_boar; walk target 3; face target; cam 20 5 24; wait 0.5; say /kill; wait 2.2; shot $logs\stonewake-s1.png; shot $logs\stonewake-s2.png; shot $logs\stonewake-s3.png; shot $logs\stonewake-s4.png; shot $logs\stonewake-s5.png; shot $logs\stonewake-s6.png; shot $logs\stonewake-s7.png; shot $logs\stonewake-s8.png; shot $logs\stonewake-s9.png; holo; " +
       "wait 4; say /spawn feral_boar 1 root; wait 1.5; target feral_boar; walk target 3; face target; wait 0.5; say /kill; wait 2; record $logs\stonewake-video\sweep 6.5 30; " +
       "wait 4; say /spawn grey_wolf 1 root; wait 1.5; target grey_wolf; walk target 3; face target; wait 0.5; dev /wake; shot $logs\stonewake-t1.png; shot $logs\stonewake-t2.png; shot $logs\stonewake-t3.png; wait 2; dev /sweep 777; shot $logs\stonewake-u1.png; shot $logs\stonewake-u2.png; shot $logs\stonewake-u3.png; shot $logs\stonewake-u4.png; shot $logs\stonewake-u5.png; shot $logs\stonewake-u6.png; wait 6; holo; say /sweeps 0.1; " +
       "cam off; say /tpm quiet; wait 3; say /npcs; say /killall 150; wait 9; cam 0 9 20; say /comeback 250; wait 0.3; shot $logs\stonewake-q1.png; shot $logs\stonewake-q2.png; shot $logs\stonewake-q3.png; shot $logs\stonewake-q4.png; wait 3; say /npcs; " +
       "say /killall 150; wait 9; say /comeback 250; record $logs\stonewake-video\npc 4 30; wait 4; say /npcs; holo; log; quit"))
  )
  'asked' = @(
    ,@('ash2', 'ash2:river151', 'Ash:modern:building',
      "waitintro; wait 2; talk greeter_1; wait 2; shot $logs\asked-ruth-new.png; choose ruth:who; wait 1; choose back; wait 2; shot $logs\asked-ruth-who.png; choose ruth:where; wait 1; choose back; wait 2; shot $logs\asked-ruth-two.png; choose ruth:who; wait 2; shot $logs\asked-reread.png; choose bye; say /tp 333 517; wait 2; talk trader; wait 1; choose ask:place; wait 1; choose back; wait 2; shot $logs\asked-preacher.png; choose bye; quit")
  )
  'story' = @(
    ,@('nell', 'nell:river121', 'Nell:modern:building',
      "waitintro; say /tp 146 466; wait 3; walk 145 472 10; cam 0 9 16; wait 1; shot $logs\story-camp.png; cam off; talk greeter_1; wait 2; shot $logs\story-greeter.png; choose q:where; wait 2; shot $logs\story-greeter2.png; choose bye; say /bag; say /level 10; say /tp 330 476; wait 3; walk 330 485 10; cam 0 14 20; wait 1; shot $logs\story-ford.png; cam off; say /tp 309 513; wait 2; talk builder; wait 2; shot $logs\story-maud.png; choose bye; say /tp 333 464; wait 2; talk fisher; wait 1; shot $logs\story-sela.png; choose bye; say /tp 351 504; wait 2; talk dana; wait 1; choose ask:place; wait 1; choose bye; say /tp 800 566; wait 3; walk 800 562 10; cam 0 6 34; wait 1; shot $logs\story-emptycamp.png; cam off; say /tp 296 505; wait 3; walk 303 508 10; cam 0 14 18; wait 1; shot $logs\story-edge.png; cam off; say /tp 345 504; wait 3; walk 351 503 10; cam 0 9 12; wait 1; shot $logs\story-watch.png; cam off; say /tp 359 501; wait 2; talk watch; wait 1; choose ask:place; wait 1; choose bye; say /tp 333 517; wait 2; talk trader; wait 1; choose bye; say /tpm 4; wait 3; walk 1247 418 6; cam 0 5 16; wait 1; shot $logs\story-grassnote.png; cam off; say /log; say /tp 1790 548; wait 3; walk 1790 560 10; cam 0 16 16; wait 1; shot $logs\story-hold.png; cam off; say /tp 1790 600; wait 2; walk 1790 606 10; cam 0 9 14; wait 1; shot $logs\story-hold-inside.png; cam off; say /tp 1566 551; wait 3; cam 0 14 26; wait 1; shot $logs\story-gregs-town.png; cam off; say /npcs; quit")
  )
  'greg' = @(
    ,@('odo', 'odo:river121', 'Odo:modern:electronics',
      "waitintro; say /level 10; say /god; say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /tp 1606 553; wait 3; say /npcs; cam 0 8 16; wait 1; shot $logs\greg-tent.png; cam off; target greg; say /fell; wait 3; say /bag; say /tp 1790 630; wait 4; shot $logs\greg-end.png; wake; say /log; interact; wait 1; say /status; say /die; wait 9; wake; wait 2; log; quit")
  )
  'gregtemple' = @(
    ,@('tem', 'tem:river1219', 'Tem:modern:electronics',
      "waitintro; hud off; say /level 10; say /god; say /time 12; say /tp 1491 546; wait 4; faceat 1594 552; cam 0 4 8; wait 1.5; shot $logs\gt-bridgehead.png; cam off; walk 1556 551 40; wait 1; say /where; cam 180 8 15; wait 1.5; shot $logs\gt-onrock.png; cam off; say /npcs; say /tp 1505 512; wait 4; say /where; faceat 1594 552; cam 0 3 6; wait 1.5; shot $logs\gt-lagoon-noon.png; say /time 19.4; wait 2; shot $logs\gt-lagoon-dusk.png; say /time 23; wait 2; shot $logs\gt-lagoon-night.png; cam off; say /tp 1530 600; wait 4; say /where; faceat 1560 575; cam 0 3 8; wait 1.5; shot $logs\gt-stair-night.png; say /time 12; wait 2; shot $logs\gt-stair-noon.png; cam off; say /tp 1440 520; wait 3; faceat 1594 552; cam 0 25 4; wait 1.5; shot $logs\gt-hill-noon.png; say /time 20; wait 2; shot $logs\gt-hill-dusk.png; cam off; say /tp 1575 555; wait 3; faceat 1593 546; cam 0 6 8; wait 1.5; shot $logs\gt-top-dusk.png; say /time 12; wait 2; shot $logs\gt-top-noon.png; cam off; say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /tp 1606 553; wait 3; say /npcs; target greg; say /fell; wait 3; say /npcs; quit")
  )
  'gregtemple2' = @(
    ,@('tem', 'tem:river1219', 'Tem:modern:electronics',
      "waitintro; hud off; say /level 10; say /god; say /time 12; say /tp 1526 522; wait 4; say /where; faceat 1594 556; cam 0 5 -6; wait 1.5; shot $logs\gt2-lagoon-noon.png; cam 320 12 -3; wait 1.5; shot $logs\gt2-lagoon-noon-2.png; say /time 19.8; wait 2; cam 0 5 -6; wait 1; shot $logs\gt2-lagoon-dusk.png; say /time 23; wait 2; shot $logs\gt2-lagoon-night.png; cam off; say /tp 1478 540; wait 4; faceat 1594 552; cam 0 12 10; wait 1.5; shot $logs\gt2-hill-noon.png; say /time 19.8; wait 2; shot $logs\gt2-hill-dusk.png; say /time 23; wait 2; shot $logs\gt2-hill-night.png; cam off; quit")
  )
  'bandits' = @(
    ,@('bex', 'bex:river121', 'Bex:stone_age:building',
      "waitintro; say /level 10; say /give torch; equip torch; say /give tinned_meat; useitem tinned_meat; say /give black_coffee; useitem black_coffee; say /give hard_biscuit; useitem hard_biscuit; say /give small_beer; useitem small_beer; say /status; say /god; say /tp 1480 541; wait 3; walk 1491 546 10; cam 250 6 16; wait 1; shot $logs\bandits-bridgehead.png; cam off; walk 1528 549 20; cam 160 14 24; wait 1; shot $logs\bandits-bridge.png; cam off; walk 1556 551 15; wait 1; say /npcs; cam 0 16 34; wait 1; shot $logs\bandits-town.png; cam off; target raider; fight raider 30; log; say /tp 1606 553; wait 2; cam 0 8 16; wait 1; shot $logs\bandits-tent.png; cam off; target bandit_commander; fight bandit_commander 25; log; say /god; say /heal; say /tp 1520 470; wait 3; cam 300 18 60; wait 1; shot $logs\bandits-rock.png; cam off; say /tp 770 230; wait 3; say /npcs; cam 0 20 40; wait 1; shot $logs\bandits-reborn-spread.png; cam off; log; quit")
  )
  'playtest' = @(
    ,@('tess', 'tess:river121', 'Tess:modern:building',
      "waitintro; say /tpm 1; wait 3; cam 160 9 12; wait 2; shot $logs\playtest-monolith.png; cam 200 16 22; wait 1; shot $logs\playtest-monolith-wide.png; cam off; jump; say /npcs; gather wood 1; cam 120 4 12; say /tpm 1; wait 2; gather wood 1 $logs\playtest-gather.png; say /bag; say /tp 176 488; wait 2; cam 0 10 20; wait 1; shot $logs\playtest-boars.png; say /npcs; target feral_boar; cam off; wait 1; shot $logs\playtest-target.png; attack; wait 4; shot $logs\playtest-fight.png; say /heal; say /tp 120 470; wait 2; walk 104 468 6; cam 0 14 6; wait 2; shot $logs\playtest-wall.png; cam 270 12 4; wait 1; shot $logs\playtest-sea.png; cam 0 30 18; wait 1; shot $logs\playtest-wall-high.png; cam off; say /tp 309 513; wait 2; talk builder; wait 2; shot $logs\playtest-talk.png; choose ask:who; wait 2; shot $logs\playtest-talk2.png; choose bye; say /give rusty_sword; say /give raider_buckler; say /give stalker_vest; say /give welding_mask; equip stalker_vest; window Bag; hover bag1; wait 1; shot $logs\playtest-bag.png; hover; window Options; wait 1; shot $logs\playtest-options.png; say /level 12; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; spend DEX; wait 1; jump; quit")
  )
  'm8' = @(
    @('bram', 'kate:river555', 'Bram:stone_age:building',
      "waitintro; say /level 10; say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /echo mend; say /give rusty_sword; equip rusty_sword; say /give raider_buckler; equip raider_buckler; say /give stalker_vest; equip stalker_vest; spend CON; spend CON; spend CON; spend STR; spend STR; spend STR; spend CON; spend CON; spend CON; spend STR; spend STR; spend STR; wait 3; say /invite Ivy; say /invite Rue; wait 6; say /tp 1606 553; wait 4; say /log; say /heal; target greg; fightwith greg 400 taunt,brace,mend,fortify,warcry; wait 2; shot $logs\m8-bram-end.png; wake; say /log; say /bag; wait 10; quit"),
    @('ivy', 'lena:river666', 'Ivy:modern:electronics',
      "waitintro; say /level 10; say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /echo mend; say /give copper_baton; equip copper_baton; say /give welding_mask; equip welding_mask; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; wait 4; say /join; wait 5; say /tp 1604 551; wait 9; say /heal; target greg; wait 20; shot $logs\m8-ivy-fight.png; fightwith greg 380 !galvanic_snare,!arc_chain,spark,mend; wait 3; wake; wait 12; say /tp 1604 551; wait 12; target greg; say /fell; wait 4; say /tp 1790 631; wait 3; shot $logs\m8-ivy-end.png; wake; say /log; say /bag; wait 2; quit"),
    @('rue', 'moira:river777', 'Rue:modern:electronics',
      "waitintro; say /level 10; say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /echo mend; say /give copper_baton; equip copper_baton; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; spend INT; wait 4; say /join; wait 5; say /tp 1604 555; wait 9; say /heal; target greg; wait 6; fightwith greg 380 !arc_chain,!galvanic_snare,spark,mend; wake; say /log; quit")
  )
  'eod' = @(
    ,@('jun', 'jun:river1214', 'Jun:stone_age:building',
      "waitintro; say /level 6; say /coin 250; say /give rusty_sword; say /give boar_hide 3; say /tp 333 517; wait 3; talk trader; wait 1; shot $logs\eod-trader.png; choose sell; wait 1; shot $logs\eod-sell.png; say /coin sell; say /coin sell; say /coin; wait 1; shot $logs\eod-sold.png; say /hurt 60; say /status; use field_mend; wait 1; say /status; say /tp 266 510; wait 3; say /spawn feral_boar 6; wait 1; fight feral_boar 60; say /coin; say /bag; say /companion w with; say /tp 640 520; wait 6; say /npcs; say /spawn grey_wolf 6; say /spawn grey_wolf 6; wait 1; fight grey_wolf 60; wait 1; cam 150 5 10; wait 1; shot $logs\eod-wendz-fight.png; cam off; fight grey_wolf 60; wait 2; say /npcs; say /die; wait 3; wake; wait 4; say /companion; say /npcs; quit")
  )
  'fordwalk' = @(
    ,@('tam', 'tam:river915', 'Tam:modern:building',
      "waitintro; say /wendz open; say /level 7; say /god; say /tp 590 484; wait 3; walk 590 416 40; walk 618 424 40; walk 660 420 40; walk 688 416 40; walk 700 408 20; stamina; face 180; cam 0 9 16; wait 1; shot $logs\fordwalk-gate.png; cam off; say /where; quit")
  )
  'swim' = @(
    ,@('kai', 'kai:river914', 'Kai:modern:electronics',
      "waitintro; say /level 3; say /tp 640 488; wait 4; stamina; tire on; walk 700 520 15; stamina; wait 4; stamina; tire off; say /tp 640 486; wait 3; walk 640 420 9; stamina; shot $logs\swim-pushed.png; cam 30 4 8; wait 1; shot $logs\swim-close.png; cam off; say /tp 300 390; wait 3; stamina; dive 2; stamina; cam 0 4 2; wait 0.3; shot $logs\swim-under.png; cam off; say /tp 640 486; wait 3; walk 640 420 45; stamina; wait 9; stamina; say /tp 590 484; wait 3; walk 590 416 40; stamina; say /tp 590 470; wait 2; face 0; cam 70 12 14; wait 1; shot $logs\swim-ford-bridge.png; cam off; say /tp 1335 392; wait 3; walk 1335 336 40; stamina; say /tp 1765 389; wait 3; walk 1765 334 40; stamina; say /tp 1010 396; wait 3; walk 1010 334 40; stamina; say /tp 640 470; wait 2; fps 5; say /tp 700 530; wait 4; cam 0 8 14; wait 1.5; stamina; shot $logs\camera-woods.png; cam 0 12 6; wait 1.5; stamina; shot $logs\camera-woods-high.png; cam off; say /god; say /dng 0; wait 5; cam 0 10 12; wait 1.5; stamina; shot $logs\camera-dungeon.png; cam 180 14 8; wait 1.5; stamina; shot $logs\camera-dungeon-tight.png; cam off; wait 1; stamina; shot $logs\camera-dungeon-own.png; quit")
  )
  'haze' = @(
    ,@('hazel', 'hazel:river1220', 'Hazel:modern:electronics',
      "waitintro; say /level 3; say /god; hud off; say /time 12; say /tp 220 481; wait 4; face 90; cam 0 7 14; wait 3; fps 4; shot $logs\haze-bank-noon.png; say /time 19.8; wait 3; fps 4; shot $logs\haze-bank-golden.png; say /time 12; cam off; say /tp 230 479; wait 4; faceat 232 459; cam 0 3.5 32; wait 3; fps 4; shot $logs\haze-waterline.png; cam off; say /tp 520 468; wait 4; faceat 524 440; cam 0 3.5 32; wait 3; shot $logs\haze-waterline2.png; cam off; say /tp 300 472; wait 4; face 90; cam 0 70 34; wait 3; fps 4; shot $logs\haze-wide.png; cam off; wait 1; quit")
  )
  'mountains' = @(
    ,@('peak', 'peak:river1221', 'Peak:modern:electronics',
      "waitintro; say /level 3; say /god; hud off; say /time 12; say /tp 1478 549; wait 5; face 90; cam 0 5 8; wait 3; fps 4; shot $logs\mtn-hill-e-noon.png; say /time 19.8; wait 3; shot $logs\mtn-hill-e-golden.png; cam off; say /time 12; say /tp 1470 546; wait 5; face 45; cam 0 5 8; wait 3; fps 4; shot $logs\mtn-hill-ne-noon.png; say /time 19.8; wait 3; shot $logs\mtn-hill-ne-golden.png; cam off; say /time 12; say /tp 1478 549; wait 5; face 125; cam 0 5 8; wait 3; shot $logs\mtn-hill-se-noon.png; say /time 19.8; wait 3; shot $logs\mtn-hill-se-golden.png; cam off; say /time 12; say /tp 1760 420; wait 5; face 150; cam 0 5 8; wait 3; shot $logs\mtn-east-se-noon.png; face 60; wait 2; shot $logs\mtn-east-ne-noon.png; cam off; say /time 12; say /tp 1250 390; wait 5; face 90; cam 0 5 8; wait 3; fps 4; shot $logs\mtn-plains-e-noon.png; say /time 19.8; wait 3; shot $logs\mtn-plains-e-golden.png; cam off; say /time 12; say /tp 150 474; wait 5; face 95; cam 0 5 8; wait 3; fps 4; shot $logs\mtn-waking-e-noon.png; say /time 19.8; wait 3; shot $logs\mtn-waking-e-golden.png; cam off; wait 1; quit")
  )
  'skyline' = @(
    ,@('sky', 'sky:river1222', 'Sky:modern:electronics',
      "waitintro; say /level 3; say /god; hud off; say /time 12; say /tp 1478 549; wait 5; face 90; cam 0 5 8; wait 3; fps 4; shot $logs\after-hill-e-noon.png; say /time 19.8; wait 3; shot $logs\after-hill-e-golden.png; say /time 1; wait 3; shot $logs\after-hill-e-night.png; cam off; say /time 12; say /tp 1470 546; wait 5; face 45; cam 0 5 8; wait 3; fps 4; shot $logs\after-hill-ne-noon.png; say /time 19.8; wait 3; shot $logs\after-hill-ne-golden.png; say /time 1; wait 3; shot $logs\after-hill-ne-night.png; cam off; say /time 12; say /tp 1478 549; wait 5; face 125; cam 0 5 8; wait 3; fps 4; shot $logs\after-hill-se-noon.png; say /time 19.8; wait 3; shot $logs\after-hill-se-golden.png; say /time 1; wait 3; shot $logs\after-hill-se-night.png; cam off; say /time 12; say /tp 1250 390; wait 5; face 90; cam 0 5 8; wait 3; fps 4; shot $logs\after-plains-e-noon.png; say /time 19.8; wait 3; shot $logs\after-plains-e-golden.png; say /time 1; wait 3; shot $logs\after-plains-e-night.png; cam off; say /time 12; say /tp 150 474; wait 5; face 95; cam 0 5 8; wait 3; fps 4; shot $logs\after-waking-e-noon.png; say /time 19.8; wait 3; shot $logs\after-waking-e-golden.png; say /time 1; wait 3; shot $logs\after-waking-e-night.png; cam off; say /time 12; say /tp 150 474; wait 5; face 270; cam 0 5 8; wait 3; fps 4; shot $logs\after-waking-w-noon.png; say /time 19.8; wait 3; shot $logs\after-waking-w-golden.png; say /time 1; wait 3; shot $logs\after-waking-w-night.png; cam off; say /time 12; say /tp 300 472; wait 5; face 180; cam 0 5 8; wait 3; fps 4; shot $logs\after-northbank-s-noon.png; say /time 19.8; wait 3; shot $logs\after-northbank-s-golden.png; say /time 1; wait 3; shot $logs\after-northbank-s-night.png; cam off; wait 1; quit")
  )
  'water' = @(
    ,@('rio', 'rio:river921', 'Rio:modern:electronics',
      "waitintro; say /level 3; say /god; hud off; say /tp 146 482; wait 4; faceat 160 453; say /time 1; wait 3; cam 0 6 12; wait 1.5; shot $logs\water-wake-night.png; fps 5; say /time 12; wait 3; shot $logs\water-wake-noon.png; say /time 19.8; wait 3; shot $logs\water-wake-golden.png; cam off; say /time 12; say /tp 132 478; wait 3; faceat 96 446; cam 0 7 14; wait 1.5; shot $logs\water-mouth.png; fps 5; cam off; say /tp 124 474; wait 3; faceat 96 441; cam 28 6 12; wait 1.5; shot $logs\water-mouth-close.png; cam off; say /tp 1215 380; wait 4; faceat 1190 352; cam 0 6 12; wait 1.5; shot $logs\water-rapids-noon.png; fps 5; say /time 19.8; wait 3; shot $logs\water-rapids-golden.png; say /time 1; wait 3; shot $logs\water-rapids-night.png; cam off; say /time 12; say /tp 1260 382; wait 3; faceat 1200 352; cam 0 3 6; wait 1.5; shot $logs\water-rapids-low.png; cam off; say /tp 880 432; wait 3; faceat 935 405; cam 0 6 10; wait 1.5; shot $logs\water-river-noon.png; fps 5; cam off; say /tp 1220 372; wait 3; walk 1220 345 20; stamina; cam 30 4 8; wait 1; shot $logs\water-swim-rapids.png; cam off; say /tp 300 390; wait 3; dive 2; cam 0 4 2; wait 0.3; shot $logs\water-under.png; cam off; hud on; quit")
  )
  'inventor' = @(
    ,@('ivo', 'ivo:river921', 'Ivo:modern:electronics',
      "waitintro; say /level 3; wait 1; say /skills; say /level 4; wait 1; say /skills; say /level 6; wait 1; say /skills; view; say /tp 640 520; wait 3; use charge_skin; wait 2; say /status; use recharge; wait 1; say /status; sheet Skills Abilities; hover sk:kick; wait 1; shot $logs\inventor-kick-tip.png; hover; wait 1; say /spawn grey_wolf 8; wait 2; target grey_wolf; wait 1; use electrify; wait 3; shot $logs\inventor-electrify.png; say /god; wait 21; say /god; say /status; fightwith grey_wolf 60 electrify,kick,spark; say /status; quit")
  )
  'seecircle' = @(
    ,@('kai', 'kai:river914', 'Kai:modern:electronics',
      "waitintro; say /level 3; say /god; say /tp 700 530; wait 4; face 0; cam 0 8 14; wait 1.5; stamina; shot $logs\see-woods-0.png; fades; cam 90 8 14; wait 1.5; stamina; shot $logs\see-woods-90.png; fades line; cam 90 3 14; wait 1.5; shot $logs\see-woods-90-near.png; cam 180 8 14; wait 1.5; stamina; shot $logs\see-woods-180.png; fades line; cam 270 8 14; wait 1.5; stamina; shot $logs\see-woods-270.png; fades; cam 0 12 6; wait 1.5; stamina; shot $logs\see-woods-low.png; fades; cam off; say /tp 760 560; wait 3; face 90; cam 45 7 12; wait 1.5; stamina; shot $logs\see-woods-b1.png; fades; cam 225 7 12; wait 1.5; stamina; shot $logs\see-woods-b2.png; fades; cam off; walk 760 600 8; walk 720 600 8; stamina; fps 5; quit")
  )
}

# Hype shots (promo screenshots, no HUD): run at -Width 1920 -Height 1080 -Builds Test; shots land in Builds\Logs\hype.
# 'hypescout' looks around every location at low resolution first (four directions, high camera).
$hype = Join-Path $logs 'hype'
New-Item -ItemType Directory -Force $hype | Out-Null
function Look([string]$name) { "face 0; cam 0 16 22; wait 1.2; shot $hype\scout-$name-n.png; cam 90 16 22; wait 1.2; shot $hype\scout-$name-e.png; cam 180 16 22; wait 1.2; shot $hype\scout-$name-s.png; cam 270 16 22; wait 1.2; shot $hype\scout-$name-w.png; cam off" }
$tests['hypescout'] = @(
  ,@('sol', 'sol:river1601', 'Sol:modern:building',
    "waitintro; hud off; say /level 10; say /god; say /where; $(Look 'wake'); say /tpm 1; wait 3; say /where; $(Look 'stone1'); say /time 18; say /tp 590 470; wait 4; say /where; $(Look 'ford'); say /tp 640 486; wait 3; walk 640 440 9; say /where; $(Look 'swim'); say /tp 1491 546; wait 4; say /where; $(Look 'bridgehead'); say /tp 1566 551; wait 4; say /where; say /npcs; $(Look 'greg'); say /tp 1606 553; wait 3; say /where; $(Look 'tent'); say /tp 1520 470; wait 3; $(Look 'rock'); say /time 23; say /tpm 2; wait 3; say /where; $(Look 'stone2'); say /tpm 3; wait 3; $(Look 'stone3'); say /dng 0; wait 4; say /where; $(Look 'dng0'); say /dng 1; wait 4; $(Look 'dng1'); say /dng ezra; wait 3; say /where; $(Look 'ezra'); quit")
)

function Gear([string]$items) { ($items -split ' ' | ForEach-Object { "say /give $_; equip $_" }) -join '; ' }
function Shot([string]$name) { "wait 1.2; shot $hype\$name.png 2" }
$warGear = Gear 'iron_cap mail_shirt mail_sleeves iron_greaves hobnail_boots iron_gauntlets grey_cloak'
$invGear = Gear 'welding_mask work_jacket cargo_pants boots galvanic_gauntlets rope_belt'
$walkGear = Gear 'hide_cap stalker_vest hide_leggings boots work_gloves reed_cloak'
# Sol takes the pictures (HUD off); Ada and Moss wake as strangers at the Waking Stone, then gear up and
# join each fight when Sol says the cue in chat.
$tests['hype'] = @(
  ,@('sol', 'sol:river1601', 'Sol:modern:building',
    ("waitintro; hud off; say /level 10; say /god; say /time 6.4; $(Gear 'cloth_shirt cloth_pants cloth_wraps'); " +
     # waking: the Waking Stone at (150,484), the sea to the south
     "say /tp 138 477; wait 3; face 90; cam 0 8 2; $(Shot 'waking'); cam 25 9 4; $(Shot 'waking_2'); say /tp 160 478; wait 2; face 270; cam 0 8 2; $(Shot 'waking_3'); faceat 150 484; cam 0 5 -8; $(Shot 'waking_4'); faceat 140 440; cam 180 6 -2; $(Shot 'waking_5'); " +
     "say cue-gear; $walkGear; say /give rusty_sword; equip rusty_sword; " +
     # river: sunset along the river, the Ford bridge (x 590)
     "say /time 20.2; say /tp 650 476; wait 3; face 270; cam 0 18 8; $(Shot 'river'); say /tp 622 470; wait 2; face 270; cam 0 12 6; $(Shot 'river_2'); cam 330 16 12; $(Shot 'river_3'); " +
     # swim
     "say /time 19.6; say /tp 640 486; wait 3; walk 640 440 6; cam 20 3.5 -2; $(Shot 'swim'); cam 300 4 2; $(Shot 'swim_2'); cam 160 4 0; $(Shot 'swim_3'); cam off; " +
     # Greg's town on the rock, from the bridgehead
     "say /time 19.6; say /tp 1475 540; wait 4; face 85; cam 0 30 6; $(Shot 'greg_town'); cam 20 40 10; $(Shot 'greg_town_2'); say /tp 1440 520; wait 3; faceat 1594 552; cam 0 25 4; $(Shot 'greg_town_3'); cam off; " +
     # companions along the bank (the Sea side)
     "say /time 19.8; say /tp 280 482; wait 3; say /companion a reset; say /companion b reset; say /companion a with; say /companion b with; wait 3; faceat 330 482; go 330 482; wait 3; cam 155 9 5; $(Shot 'companions'); cam 205 9 5; $(Shot 'companions_2'); wait 1; cam 140 12 9; $(Shot 'companions_3'); cam off; say /companion a reset; say /companion b reset; " +
     # night at the Ford Stone (500,467), a torch
     "say /give torch; equip torch; say /time 23.5; say /tpm 2; wait 4; faceat 500 467; cam 0 7 -6; $(Shot 'night'); cam 40 9 2; $(Shot 'night_2'); face 0; cam 270 14 12; $(Shot 'night_3'); cam off; " +
     # warrior: two swords against raiders in Greg's town
     "say /class warrior; $warGear; say /give rusty_sword; equip rusty_sword; say /time 19.4; say /tp 1566 551; wait 4; say /spawn raider 9; say /spawn raider 9; say cue-raid; target raider; attack; walk target 2.5; attack; wait 1.5; cam 120 3.5 4; $(Shot 'warrior'); cam 60 3.5 6; $(Shot 'warrior_2'); cam 200 4 2; $(Shot 'warrior_3'); fight raider 6; cam off; " +
     # Greg and his Commanders in the big tent
     "say /quest where_carvings; say /quest where_carvings step; say /quest where_carvings step; say /quest where_carvings step; say /tp 1606 553; wait 3; say /npcs; say cue-greg; target greg; attack; walk target 2.5; attack; wait 2; cam 150 6 8; $(Shot 'greg_fight'); cam 60 5 6; $(Shot 'greg_fight_2'); cam 250 6 10; $(Shot 'greg_fight_3'); fight greg 5; cam 0 7 12; $(Shot 'greg_fight_4'); cam off; " +
     # inventor: Electrify and Arc Chain on wolves
     "say /class inventor; $invGear; say /give copper_baton; equip copper_baton; say /give glass_orb; equip glass_orb; say /time 19.2; say /tp 640 520; wait 3; say /despawn 30; say /spawn grey_wolf 8; say /spawn grey_wolf 8; say /spawn grey_wolf 8; wait 1.5; target grey_wolf; use electrify; wait 1.2; cam 140 6 6; shot $hype\inventor.png 2; use arc_chain; wait 2.6; cam 140 6 6; shot $hype\inventor_2.png 2; wait 0.3; cam 60 6 4; shot $hype\inventor_3.png 2; wait 4; use electrify; wait 0.8; cam 200 6 5; shot $hype\inventor_4.png 2; use arc_chain; wait 2.7; shot $hype\inventor_5.png 2; fightwith grey_wolf 20 arc_chain,electrify,spark; cam off; " +
     # dungeon hallway with lights, skeletons ahead
     "say /class warrior; say /give torch; equip torch; say /dng room hall 0.5 0.4; wait 4; say /despawn 40; face 0; say /spawn bone_minion 6; say /spawn bone_guard 6; say /spawn bone_archer 6; say cue-dng; wait 1; target bone_guard; face target; cam 0 5 4; $(Shot 'dungeon'); cam 25 4 2; $(Shot 'dungeon_2'); cam 170 4 4; $(Shot 'dungeon_3'); fight bone_guard 4; cam 90 4 3; $(Shot 'dungeon_4'); cam off; " +
     # Ezra
     "say /dng ezra; wait 2; say /dng cat; wait 6; interact; wait 1; choose ezra:pet; wait 3; choose bye; say cue-ezra; target ezra; attack; wait 2; cam 60 7 10; $(Shot 'ezra'); cam 200 6 6; $(Shot 'ezra_2'); say /dng phase 2; wait 4; cam 60 10 12; $(Shot 'ezra_golem'); cam 160 9 6; $(Shot 'ezra_golem_2'); say /dng phase 3; wait 4; cam 60 7 10; $(Shot 'ezra_3'); cam off; " +
     # with the HUD: the world map, and a death that dreams
     "hud on; say /tp 640 480; wait 3; window Map; wait 2; shot $hype\map.png 2; close Map; say /god; say /flash; wait 1; say /die; wait 1.2; shot $hype\deathflash.png 2; wait 1.5; shot $hype\deathflash_2.png 2; wait 2; shot $hype\deathflash_3.png 2; wait 3; shot $hype\deathflash_4.png 2; say cue-done; wait 2; quit"))
  ,@('ada', 'ada:river1602', 'Ada:stone_age:building',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $warGear; say /give rusted_mace; equip rusted_mace; say /give iron_shield; equip iron_shield; say /give torch; equip torch; waitchat cue-raid 600; say /tpto Sol; wait 1; fight raider 15; waitchat cue-greg 300; say /tpto Sol; wait 1; fight bandit_commander 20; waitchat cue-dng 300; say /tpto Sol; wait 1; fight bone_minion 12; waitchat cue-ezra 300; say /tpto Sol; wait 1; fight ezra 40; wait 1; quit")
  ,@('moss', 'moss:river1603', 'Moss:modern:electronics',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $invGear; say /give iron_staff; equip iron_staff; say /give glass_orb; equip glass_orb; waitchat cue-raid 600; say /tpto Sol; wait 1; fightwith raider 15 electrify,spark; waitchat cue-greg 300; say /tpto Sol; wait 1; fightwith greg 20 arc_chain,electrify; waitchat cue-dng 300; say /tpto Sol; wait 1; fightwith bone_archer 12 arc_chain,spark; waitchat cue-ezra 300; say /tpto Sol; wait 1; fightwith ezra 40 arc_chain,electrify; wait 1; quit")
)

# Retakes: 'hype2' redoes the shots that needed another angle, light or moment (bursts catch the swings).
function Burst([string]$name, [int]$n = 4) { (1..$n | ForEach-Object { "shot $hype\$name-$_.png 2; wait 0.35" }) -join '; ' }
$tests['hype2'] = @(
  ,@('sol', 'sol:river1611', 'Sol:modern:building',
    ("waitintro; hud off; say /level 10; say /god; say /time 6.4; $(Gear 'cloth_shirt cloth_pants cloth_wraps'); say /tp 139 477; wait 3; face 90; cam 0 5 0; $(Shot 'waking_6'); cam 345 6 -4; $(Shot 'waking_7'); " +
     "say cue-gear; $walkGear; say /give rusty_sword; equip rusty_sword; " +
     "say /time 20.2; say /tp 632 486; wait 3; faceat 590 470; cam 0 10 6; $(Shot 'river_4'); cam 20 14 8; $(Shot 'river_5'); say /tp 660 490; wait 2; faceat 590 470; cam 0 16 7; $(Shot 'river_6'); " +
     "say /time 19.8; say /tp 640 486; wait 3; walk 640 424 9; cam 20 3.5 -2; $(Shot 'swim_4'); cam 300 4 1; $(Shot 'swim_5'); cam 170 4 0; $(Shot 'swim_6'); cam off; " +
     "say /time 20.0; say /tp 1491 546; wait 4; face 90; cam 0 14 8; $(Shot 'greg_town_4'); cam 0 22 14; $(Shot 'greg_town_5'); cam 335 18 6; $(Shot 'greg_town_6'); cam off; " +
     "say /time 20.0; say /tp 1190 378; wait 3; say /companion a reset; say /companion b reset; say /companion a with; say /companion b with; wait 5; faceat 1240 378; go 1240 378; wait 3; cam 155 7 4; $(Shot 'companions_4'); cam 210 7 4; $(Shot 'companions_5'); wait 1; cam 180 9 6; $(Shot 'companions_6'); say /tp 1190 378; wait 2; faceat 1240 378; go 1240 378; wait 4; cam 160 6 2; $(Shot 'companions_7'); cam off; say /companion a reset; say /companion b reset; " +
     "say /give glass_orb; equip glass_orb; say /time 22; say /tp 500 456; wait 4; face 180; cam 180 6 -3; $(Shot 'night_4'); wait 3; shot $hype\night_5.png 2; wait 3; shot $hype\night_6.png 2; face 0; cam 0 7 -5; $(Shot 'night_7'); wait 3; shot $hype\night_8.png 2; say /tpm 2; wait 3; face 0; cam 270 14 12; $(Shot 'night_9'); wait 3; shot $hype\night_10.png 2; wait 3; shot $hype\night_11.png 2; wait 3; shot $hype\night_12.png 2; cam off; " +
     "say /class warrior; $warGear; say /give rusty_sword; equip rusty_sword; say /time 19.6; say /tp 1566 551; wait 4; say /spawn raider 9; say /spawn raider 9; say cue-raid; target raider; attack; walk target 2.2; attack; wait 1; cam 140 3 3; $(Burst 'warrior_b'); cam 70 3.5 5; $(Burst 'warrior_c'); fight raider 5; cam off; " +
     "say /tp 622 382; wait 4; say /time 19.6; say /despawn 40; say /spawn skeleton 8; say /spawn skeleton 8; say cue-skel; target skeleton; attack; walk target 2.2; attack; wait 1; cam 130 3 3; $(Burst 'warrior_d'); cam 230 3.5 4; $(Burst 'warrior_e'); fight skeleton 6; cam off; " +
     "say /class inventor; $invGear; say /give copper_baton; equip copper_baton; say /time 20.4; say /tp 1200 390; wait 3; say /despawn 40; use lamp_of_clarity; wait 3; say /spawn grey_wolf 8; say /spawn grey_wolf 8; say /spawn grey_wolf 8; wait 2; target grey_wolf; face target; use electrify; wait 1; cam 150 6 5; $(Shot 'inventor_6'); use arc_chain; wait 1.5; cam 40 6 4; $(Shot 'inventor_7'); wait 1.5; hud on; use spark; wait 0.6; cam 150 7 6; shot $hype\inventor_hud.png 2; use arc_chain; wait 1.4; shot $hype\inventor_hud_2.png 2; wait 1.4; shot $hype\inventor_hud_3.png 2; hud off; fightwith grey_wolf 20 arc_chain,electrify,spark; cam off; " +
     "say /class warrior; say /give torch; equip torch; say /dng room hall 0.5 0.4; wait 4; say /despawn 40; face 90; say /spawn bone_minion 6; say /spawn bone_guard 6; say /spawn bone_archer 6; wait 0.5; say cue-dng; wait 1.5; cam 0 5 3; $(Shot 'dungeon_5'); cam 20 4 1; $(Shot 'dungeon_6'); target bone_guard; attack; walk target 2.2; cam 120 3.5 3; $(Burst 'dungeon_b'); cam 0 5 3; $(Shot 'dungeon_7'); fight bone_guard 6; cam off; " +
     "say /dng ezra; wait 2; say /dng cat; wait 6; interact; wait 1; choose ezra:pet; wait 3; choose bye; say cue-ezra; target ezra; attack; walk target 2.5; wait 2; cam 60 6 4; $(Shot 'ezra_4'); cam 200 5 3; $(Shot 'ezra_5'); say /dng phase 2; wait 4; cam 40 8 2; $(Shot 'ezra_golem_3'); cam 150 7 3; $(Shot 'ezra_golem_4'); say /dng phase 3; wait 4; cam 60 6 4; $(Shot 'ezra_6'); cam off; " +
     "say cue-done; wait 2; quit"))
  ,@('ada', 'ada:river1612', 'Ada:stone_age:building',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $warGear; say /give rusted_mace; equip rusted_mace; say /give iron_shield; equip iron_shield; say /give torch; equip torch; waitchat cue-raid 900; say /tpto Sol; wait 1; fight raider 12; waitchat cue-skel 300; say /tpto Sol; wait 1; fight skeleton 12; waitchat cue-dng 400; say /tpto Sol; wait 1; fight bone_minion 12; waitchat cue-ezra 300; say /tpto Sol; wait 1; fight ezra 40; wait 1; quit")
  ,@('moss', 'moss:river1613', 'Moss:modern:electronics',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $invGear; say /give iron_staff; equip iron_staff; say /give glass_orb; equip glass_orb; waitchat cue-raid 900; say /tpto Sol; wait 1; fightwith raider 12 electrify,spark; waitchat cue-skel 300; say /tpto Sol; wait 1; fightwith skeleton 12 spark; waitchat cue-dng 400; say /tpto Sol; wait 1; fightwith bone_archer 12 arc_chain,spark; waitchat cue-ezra 300; say /tpto Sol; wait 1; fightwith ezra 40 arc_chain,electrify; wait 1; quit")
)

# 'hype3': the dungeon and Ezra again, closer, letting the skeletons come to the party first.
$tests['hype3'] = @(
  ,@('sol', 'sol:river1621', 'Sol:modern:building',
    ("waitintro; hud off; say /level 10; say /god; say cue-gear; say /class warrior; $warGear; say /give rusty_sword; equip rusty_sword; say /give rusty_sword; equip rusty_sword; say /give torch; equip torch; " +
     "say /dng room hall 0.5 0.4; wait 5; say /despawn 40; face 90; say /spawn bone_minion 6; say /spawn bone_guard 6; say /spawn bone_minion 6; say cue-dng; wait 3.5; face 90; cam 0 4 2; $(Shot 'dungeon_8'); cam 20 3.5 0; $(Shot 'dungeon_9'); target bone_guard; attack; walk target 2.2; attack; cam 140 3 2; $(Burst 'dungeon_c'); cam 0 4 3; $(Burst 'dungeon_d' 2); fight bone_guard 8; cam off; " +
     "say /dng ezra; wait 2; say /dng cat; wait 6; interact; wait 1; choose ezra:pet; wait 3; choose bye; say cue-ezra; target ezra; attack; walk target 2.2; attack; wait 2; cam 50 4 2; $(Shot 'ezra_7'); cam 300 4 2; $(Shot 'ezra_8'); say /dng phase 2; wait 4; walk target 2.5; cam 30 5 -2; $(Shot 'ezra_golem_5'); cam 320 5 -2; $(Shot 'ezra_golem_6'); say /dng phase 3; wait 4; walk target 2.2; cam 50 4 2; $(Shot 'ezra_9'); say cue-done; wait 2; quit"))
  ,@('ada', 'ada:river1622', 'Ada:stone_age:building',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $warGear; say /give rusted_mace; equip rusted_mace; say /give iron_shield; equip iron_shield; say /give torch; equip torch; waitchat cue-dng 400; say /tpto Sol; wait 1; fight bone_minion 12; waitchat cue-ezra 300; say /tpto Sol; wait 1; fight ezra 40; wait 1; quit")
  ,@('moss', 'moss:river1623', 'Moss:modern:electronics',
    "waitintro; say /level 10; say /god; waitchat cue-gear 300; $invGear; say /give iron_staff; equip iron_staff; say /give glass_orb; equip glass_orb; waitchat cue-dng 400; say /tpto Sol; wait 1; fightwith bone_minion 12 arc_chain,spark; waitchat cue-ezra 300; say /tpto Sol; wait 1; fightwith ezra 40 arc_chain,electrify; wait 1; quit")
)

# The opening terminal (TerminalIntro): Nova records it at a fixed 30 fps (a PNG per frame and the mix as audio.wav
# in Builds\Logs\intro-video; ffmpeg joins them), Rook presses Esc-equivalent by being a plain bot (skips after 1 s).
$tests['intro'] = @(
  @('nova', 'nova:river1219', 'Nova:modern', "waitintro; wait 6; shot $logs\intro-after.png; quit", '-introvideo BUILDLOGS\intro-video'),
  @('rook', 'rook:river1220', 'Rook:stone_age', "waitintro; wait 2; shot $logs\intro-skipped.png; log; quit")
)

# Spell effects (12-19): Spark through the server at a rooted wolf, then the FX Lab in slow motion for each beat
# (charge, bolt, impact, arcs, linger) by day and at dusk, fps and particle counts at full speed, and a clip
# (PNG frames on a fixed 30 fps clock in Builds\Logs\fx\day and dusk; ffmpeg joins them).
$fx = Join-Path $logs 'fx'
if ($Test -eq 'fx') { New-Item -ItemType Directory -Force $fx | Out-Null }
function FxBeats([string]$tag) {
  "dev /fxspeed 0.08; dev /fx spark; wait 6; shot $fx\$tag-charge.png; wait 5; shot $fx\$tag-charge-full.png; wait 0.95; shot $fx\$tag-bolt.png; wait 0.25; shot $fx\$tag-impact.png; wait 1.2; shot $fx\$tag-arcs.png; wait 4.5; shot $fx\$tag-linger.png; wait 6; dev /fxspeed 1"
}
$invFx = Gear 'welding_mask work_jacket cargo_pants boots galvanic_gauntlets rope_belt'
$tests['fx'] = @(
  ,@('volt', 'volt:river1912', 'Volt:modern:electronics',
    ("waitintro; hud off; say /level 6; say /god; say /class inventor; $invFx; say /give copper_baton; equip copper_baton; " +
     "say /time 13; say /tp 1300 505; wait 3; say /despawn 60; face 90; say /spawn grey_wolf 30 root; wait 2.5; target grey_wolf; face target; cam 25 6 10; wait 1; fps 3; " +
     "use spark; wait 0.6; shot $fx\server-charge.png; wait 0.3; shot $fx\server-bolt.png; wait 6; say /despawn 40; say /tp 1300 505; wait 2; face 90; say /spawn grey_wolf 30 root 8; wait 2.5; target grey_wolf; face target; say /npcs; wait 1; " +
     (FxBeats 'day') + "; " +
     "dev /fxstats 7; dev /fx spark 4 1.6; fps 6; wait 5; " +
     "dev /fx spark 3 1.6; record $fx\day 6 30; wait 0.1; " +
     "cam 65 5 7; wait 1; " + (FxBeats 'side') + "; cam 25 6 10; " +
     "say /time 19.5; wait 3; " + (FxBeats 'dusk') + "; " +
     "dev /fxstats 7; dev /fx spark 4 1.6; fps 6; wait 5; " +
     "dev /fxq low; dev /fxstats 4; dev /fx spark 2 1.6; fps 4; wait 2; dev /fxq high; wait 1; " +
     "cam 40 4 7; dev /fx spark 3 1.6; record $fx\dusk 6 30; wait 1; quit"))
)

# Recharge's scale (12-20): through the server once (the castall pose), then the FX Lab in slow motion for each
# beat (drawn in, weighing, swap, paid, dissolve) by day and at dusk, fps and particle counts, and a clip in Builds\Logs\fx\scale.
function ScaleBeats([string]$tag) {
  "dev /fxspeed 0.1; dev /fx recharge; wait 13.5; shot $fx\scale-$tag-1-drawn.png; wait 4; shot $fx\scale-$tag-2-weigh.png; wait 2.5; shot $fx\scale-$tag-3-heavy.png; wait 2; shot $fx\scale-$tag-4-swap.png; wait 4; shot $fx\scale-$tag-5-paid.png; wait 7; shot $fx\scale-$tag-6-dissolve.png; wait 6; dev /fxspeed 1"
}
$tests['fxscale'] = @(
  ,@('volt', 'volt:river1914', 'Volt:modern:electronics',
    ("waitintro; hud off; say /level 6; say /god; say /class inventor; $invFx; " +
     "say /time 13; say /tp 1300 505; wait 3; face 90; cam 10 3.4 -9; wait 1; fps 3; " +
     "say /drain; wait 0.5; use recharge; wait 0.5; shot $fx\scale-server-a.png; wait 0.7; shot $fx\scale-server-b.png; wait 0.6; shot $fx\scale-server-c.png; wait 3; " +
     (ScaleBeats 'day') + "; " +
     "dev /fxstats 6; dev /fx recharge 3 2.8; fps 6; wait 4; " +
     "dev /fx recharge 2 2.8; record $fx\scale 6 30; wait 0.5; " +
     "say /time 19.5; wait 3; " + (ScaleBeats 'dusk') + "; " +
     "dev /fxq low; dev /fxstats 4; dev /fx recharge 1; fps 3; wait 2; dev /fxq high; wait 1; quit"))
)
if ($Test -eq 'fxscale') { New-Item -ItemType Directory -Force $fx | Out-Null }

# Recharge round 2 (12-20): the gold outline sweep, the cyan flash at the pour, the wince; shots in Builds\Logs\fx\out-*.
$tests['fxout'] = @(
  ,@('volt', 'volt:river1915', 'Volt:modern:electronics',
    ("waitintro; hud off; say /level 6; say /god; say /class inventor; $invFx; " +
     "say /time 13; say /tp 1300 505; wait 3; face 90; cam 10 3.4 -9; wait 1; dev /fxspeed 0.1; dev /fx recharge; " +
     "wait 1.5; shot $fx\out-1-sweep.png; wait 1.5; shot $fx\out-2-traced.png; wait 3; shot $fx\out-3-hold.png; wait 10; shot $fx\out-4-pour.png; " +
     "wait 1; shot $fx\out-5-cyan.png; wait 5.3; shot $fx\out-6-wince.png; wait 0.3; shot $fx\out-7-wince.png; wait 6; dev /fxspeed 1; " +
     "cam 160 3.4 -9; wait 1; dev /fx recharge; wait 0.3; shot $fx\out-8-front.png; wait 1.4; shot $fx\out-9-front.png; wait 3; cam 10 3.4 -9; wait 1; dev /fx recharge; record $fx\outrec 3.5 30; wait 1; quit"))
)
if ($Test -eq 'fxout') { New-Item -ItemType Directory -Force $fx | Out-Null }

$tests['fxrec'] = @(
  ,@('volt', 'volt:river1913', 'Volt:modern:electronics',
    "waitintro; hud off; say /time 19.5; say /tp 1300 505; wait 3; face 90; say /spawn grey_wolf 30 root 8; wait 2.5; target grey_wolf; face target; cam 25 6 10; wait 1; dev /fx spark 2 1.6; record $fx\rec 4 30; wait 1; quit")
)
if ($Test -eq 'fxrec') { New-Item -ItemType Directory -Force $fx | Out-Null }

# Ruth's welcome and the Inventor tutorial (12-20): the welcome and the three words, the kit, the gear-up (and her
# insisting at the edge), the battery and the Spark camera on the tame boar (frames in Builds\Logs\ruth\cam), the hunt
# with dev kills, the Ford turning you back, and her gift. Screenshots in Builds\Logs\ruth.
$ruth = Join-Path $logs 'ruth'
if ($Test -eq 'ruth') { New-Item -ItemType Directory -Force $ruth | Out-Null }
$hunt = (1..3 | ForEach-Object { "say /spawn deer 1 root 6; wait 1.5; target deer; say /kill; wait 1.2; " }) -join '' +
        (1..3 | ForEach-Object { "say /spawn feral_boar 1 root 6; wait 1.5; target feral_boar; say /kill; wait 1.2; " }) -join ''
$tests['ruth'] = @(
  ,@('iris', 'iris:river2001', 'Iris:modern',
    ("waitintro; wait 2.5; shot $ruth\1-welcome.png; choose ruth:w:pc; wait 1; shot $ruth\2-explain.png; choose ruth:w:electronics; wait 1; shot $ruth\3-tinkerer.png; choose bye; view; log; " +
     "say /tpm 1; wait 1; interact; wait 2.5; shot $ruth\4-gear.png; choose bye; go 170 474; wait 5; chat 4; shot $ruth\5-insist.png; say /tpm 1; wait 1; " +
     "equip cloth_shirt; equip cloth_pants; equip cloth_wraps; equip sharpened_stick; wait 2.5; shot $ruth\6-battery.png; choose bye; view; " +
     "walk 143 500 20; target a_wild_boar; walk target 9; face target; wait 0.5; slot 1; record $ruth\cam 6 30; chat 4; wait 0.5; shot $ruth\7-ohmy.png; choose bye; log; say /tp 195 535; wait 3; target deer; say /tpm 1; wait 1; " +
     $hunt + "log; chat 3; say /tp 445 476; wait 2; go 485 476; wait 6; chat 3; shot $ruth\8-ford.png; " +
     "say /tp 141 481; wait 2; talk greeter_1; wait 1; choose q:where; wait 1.5; shot $ruth\9-gift.png; choose bye; view; log; chat 8; quit"))
)

# The waking sunrise (DayNight.BeginSunrise, Bruce 12-20): the sky starts dark at 4:00 when you come into the world and
# eases up to 7:00. Shots at about 0.5, 6 and 14 s after the intro; then /time and the F10 slider's quiet /time.
# Run 'sunrise2' after with the db copied (test-sunrise.db -> test-sunrise2.db): a relog of the bound character must
# not announce a spurious dawn, and of two players logging in together only the first moves the clock.
$tests['sunrise'] = @(
  ,@('aube', 'aube:river1222', 'Aube:modern:building',
    "waitintro; face 90; shot $logs\sunrise-0s.png; wait 5.5; shot $logs\sunrise-6s.png; wait 8; shot $logs\sunrise-14s.png; say /time; wait 1; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; interact monolith:forest_1; wait 2; say /time 12; wait 2; shot $logs\sunrise-noon.png; say /time 22 quiet; wait 2; shot $logs\sunrise-slider-night.png; say /time; say /time 9 quiet; wait 1; say /time; log; quit")
)
$tests['sunrise2'] = @(
  @('aube', 'aube:river1222', 'Aube:modern:building',
    "waitintro; face 90; shot $logs\sunrise2-0s.png; wait 13.5; shot $logs\sunrise2-14s.png; say /time; say /tpm 1; wait 1; interact monolith:forest_1; wait 2; say /bag; log; quit"),
  @('nox', 'nox:river1223', 'Nox:stone_age:building', "waitintro; wait 3; say /time; log; quit")
)

# The car crash alone (CrashIntro), recorded like the intro, to Builds\Logs\crash-video.
$tests['crash'] = @(
  ,@('odell', 'odell:river1224', 'Odell:modern', "waitintro; wait 3; shot $logs\crash-after.png; quit", '-crashonly -introvideo BUILDLOGS\crash-video')
)

# The arrival flight alone (ArrivalFlight), recorded like the intro, to Builds\Logs\arrival-video.
$tests['arrival'] = @(
  ,@('vega', 'vega:river1220', 'Vega:modern', "waitintro; wait 3; shot $logs\arrival-after.png; quit", '-arrivalonly -introvideo BUILDLOGS\arrival-video')
)

# Bug reports (F8, 12-22): one made in a fight with a typed note and one through the note box, then the character is
# changed and goes to the first report (level, gear, quests, health, target, hour and view must be the report's), comes
# back (must be the changed character), goes again, dies there and quits while still visiting. Reports land in
# Builds\Logs\reports. Run 'report2' after with the db copied (test-report.db -> test-report2.db): the login must
# find the changed character, with nothing from the visits.
$rep = Join-Path $logs 'reports'
if ($Test -eq 'report' -and -not $Keep) { Remove-Item -Recurse -Force $rep -ErrorAction SilentlyContinue }
$tests['report'] = @(
  ,@('dot', 'dot:river1222', 'Dot:modern',
    ("waitintro; say /class warrior; say /level 4; say /give rusty_sword; equip rusty_sword; say /give boar_hide 3; say /time 15; say /tp 266 510; wait 4; " +
     "say /despawn 40; wait 1; say /spawn feral_boar 3 root 5; wait 1.5; target feral_boar; face target; wait 0.5; say /hurt 30; say /status; say /gear; say /bag; client; " +
     "dev /bug the boar floats; wait 4; dev /bug open; wait 1; shot $logs\report-note.png; dev /bug save second one from the box; wait 4; " +
     "untarget; unequip MainHand; say /level 9; say /tp 780 380; say /time 1; wait 3; say /status; say /gear; client; " +
     "dev /reports; dev /reports go 2; wait 4; shot $logs\report-visit.png; say /status; say /gear; say /bag; say /near 3; say /sees; say /log; client; dev /devpanel; wait 1; shot $logs\report-panel.png; dev /devpanel; " +
     "dev /reports back; wait 4; shot $logs\report-back.png; say /status; say /gear; say /bag; say /near 2; client; " +
     "dev /reports go 1; wait 3; say /die; wait 5; close Log; wake; wait 2; say /status; say /level 20; chat 8; quit"),
    '-reports BUILDLOGS\reports')
)
$tests['report2'] = @(
  ,@('dot', 'dot:river1222', 'Dot:modern', "waitintro; say /status; say /gear; say /bag; client; quit", '-reports BUILDLOGS\reports')
)

# The bag's two sides (12-22): both filled, a common left behind, quest things and rares kept, pulled in when room frees up, still there after a relog.
$tests['bags'] = @(
  ,@('peg', 'peg:river1223', 'Peg:modern',
    ("waitintro; say /class warrior; say /level 5; say /bag; say /give rusty_sword 23; say /give boar_hide 7; say /give wood 30; say /give reeds 2; wait 1; say /bag; sheet Gear gear; wait 1; shot $logs\bags-gear.png; sheet Gear materials; wait 1; shot $logs\bags-materials.png; " +
     "say /give rusty_sword 3; wait 1; shot $logs\bags-full.png; say /give archivist_robe; say /give phrase_list; wait 1; say /bag; sheet Gear gear; wait 1; shot $logs\bags-spill.png; " +
     "say /give ration_xp 200; say /give scorched_shard; say /give sealed_box; wait 1; say /bag; sheet Gear materials; wait 1; shot $logs\bags-materials-spill.png; " +
     "equip archivist_robe; equip rusty_sword; craft hide_cap; wait 1; say /bag; useitem ration_xp; wait 2; useitem ration_xp; wait 2; useitem ration_xp; wait 2; useitem ration_xp; wait 2; useitem ration_xp; wait 2; say /bag; sheet Gear materials; wait 1; shot $logs\bags-end.png; chat 12; quit"))
)
$tests['bags2'] = @(   # after 'bags' with -Keep and its save copied to test-bags2.db: the same things are there
  ,@('peg', 'peg:river1223', 'Peg:modern', "waitintro; say /bag; sheet Gear materials; wait 1; quit")
)

# The Reborn's suits (RebornWear) one by one in daylight, each rooted, engaged and so facing the player: standing (a, b),
# the other side (c), and the cyan slip in what it holds (z1..z3; /arm, /zap), the shield last.
# 'rebornlook2' is the other half, on a port of its own so both can run at once (-Port): three times four of
# them are killed with their slips running: the holo line before each kill counts the slips under way, the one after must
# be 0. Then a pack walking in and fighting, the town, and Ezra on her feet under the hill.
function Reborn([string]$id, [string]$holds, [string]$name) {
  $zaps = (1..3 | ForEach-Object { "dev /zap; shot $logs\look-$name-z$_.png 2; wait 1" }) -join '; '
  "face 0; say /spawn $id 5 root 3; wait 1.5; target $id; face target; say /arm $holds; attack; wait 1; attack; wait 0.5; cam 40 2.6 4; wait 0.3; shot $logs\look-$name-a.png 2; wait 0.4; shot $logs\look-$name-b.png 2; " +
  "cam 320 2.6 4; wait 0.3; shot $logs\look-$name-c.png 2; $zaps; untarget; say /despawn 40; wait 1; "
}
$fall = "face 0; say /spawn reborn_acolyte 5 root 4; target reborn_acolyte; say /arm iron_cleaver; untarget; say /spawn reborn_warden 5 root 6; target reborn_warden; say /arm iron_disc; untarget; " +
  "say /spawn reborn_keeper 5 root 8; target reborn_keeper; say /arm iron_cleaver; untarget; say /spawn reborn_adept 5 root 10; target reborn_adept; say /arm iron_staff; untarget; wait 1; cam 30 5 10; dev /zap; holo; say /killall 14; "
$tests['rebornlook'] = @(
  ,@('loom', 'loom:river1223', 'Loom:modern:electronics',
    ("waitintro; say /level 5; say /god; say /tp 640 480; wait 5; say /despawn 90; say /time 12; wait 1; " +
     (Reborn 'reborn_acolyte' 'iron_cleaver' 'acolyte') + (Reborn 'reborn_adept' 'iron_staff' 'adept') + (Reborn 'reborn_warden' 'iron_cleaver' 'warden') +
     (Reborn 'reborn_keeper' 'iron_cleaver' 'keeper') + (Reborn 'reborn_penitent' 'iron_knife' 'penitent') + (Reborn 'reborn_warden' 'iron_disc' 'shield') + "holo; quit"))
)
$tests['rebornlook2'] = @(
  ,@('weft', 'weft:river1223', 'Weft:modern:electronics',
    ("waitintro; say /level 5; say /god; say /tp 640 480; wait 5; say /despawn 90; say /time 12; wait 1; " +
     "$($fall)shot $logs\look-fall1.png; wait 2; holo; say /despawn 40; wait 1; $($fall)shot $logs\look-fall2.png; wait 2; holo; say /despawn 40; wait 1; $($fall)wait 2; holo; shot $logs\look-fall3.png; say /despawn 40; wait 1; " +
     "face 0; say /spawn reborn_acolyte 5 go 12; say /spawn reborn_warden 5 go 14; say /spawn reborn_penitent 5 go 13; say /spawn reborn_adept 5 go 15; cam 25 4 9; shot $logs\look-run1.png 2; shot $logs\look-run2.png 2; wait 1; shot $logs\look-fight1.png 2; cam 330 4 9; shot $logs\look-fight2.png 2; wait 0.5; shot $logs\look-fight3.png 2; " +
     "say /level 10; say /despawn 60; say /estate huts; wait 6; face 0; cam 0 6 16; wait 1; shot $logs\look-square.png 2; stats 2; say /npcs; target reborn_warden; walk target 4; face target; cam 30 3 7; wait 0.5; shot $logs\look-square2.png 2; untarget; say /dng ezra; wait 2; say /dng cat; wait 6; interact; wait 1; choose ezra:pet; wait 3; choose bye; " +
     "cam 60 3 6; wait 1; shot $logs\look-ezra.png 2; cam 20 2.4 5; wait 1; shot $logs\look-ezra2.png 2; cam 340 2.4 5; wait 1; shot $logs\look-ezra3.png 2; holo; quit"))
)

$bots = $tests[$Test]
if (-not $bots) { throw "no test named $Test" }
if (-not $ServerDir) { $ServerDir = Join-Path $root "Builds\Server$Builds" }
if (-not $ClientDir) { $ClientDir = Join-Path $root "Builds\Client$Builds" }
$server = Start-Process (Join-Path $ServerDir "WaterRoadServer.exe") -PassThru -WindowStyle Hidden `
    -ArgumentList @('-batchmode', '-nographics', '-dev', '-port', "$Port", "-db=$db", '-logFile', "$logs\$Test-server.log")
Start-Sleep 4
$procs = @()
foreach ($b in $bots) {
  $botArgs = @('-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height", '-connect', '127.0.0.1', '-port', "$Port",
    '-login', $b[1], '-character', $b[2], '-script', "`"$($b[3])`"", '-quitafter', "$QuitAfter", '-logFile', "$logs\$Test-$($b[0]).log")
  # Optional fifth entry: more arguments for that bot (BUILDLOGS stands for the logs folder).
  if ($b.Count -gt 4) { $botArgs += ($b[4] -replace 'BUILDLOGS', $logs) -split ' ' }
  $procs += Start-Process (Join-Path $ClientDir "WaterRoad.exe") -PassThru -ArgumentList $botArgs
  Start-Sleep 1
}
foreach ($p in $procs) { $p.WaitForExit(($QuitAfter + 20) * 1000) | Out-Null }
Start-Sleep 2
if (-not $server.HasExited) { Stop-Process -Id $server.Id -Force }

Write-Host "== server =="
Get-Content "$logs\$Test-server.log" | Select-String '\[WaterRoad\]' | Where-Object { $_.Line -notmatch 'server sees' } | ForEach-Object { $_.Line }
Get-ChildItem "$logs\bot-*.log" -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt (Get-Date).AddMinutes(-15) } | ForEach-Object {
  Write-Host "== companion $($_.BaseName) =="
  Get-Content $_.FullName | Select-String '\[WaterRoad\] companion:|Exception' | ForEach-Object { $_.Line }
}
foreach ($b in $bots) {
  Write-Host "== $($b[0]) =="
  Get-Content "$logs\$Test-$($b[0]).log" | Select-String '\[WaterRoad\] bot:|Exception|error CS' | ForEach-Object { $_.Line }
}
