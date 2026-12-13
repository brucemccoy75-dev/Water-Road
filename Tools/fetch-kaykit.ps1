# Water Road: fetch the free (CC0) KayKit art the Reborn dungeon uses, by Kay Lousberg (kaylousberg.com).
#  - KayKit Dungeon Remastered 1.0: the wall, floor, stair and prop pieces, copied as they are.
#  - KayKit Character Pack: Skeletons 1.0: four rigged skeletons, trimmed in Blender to the 9 clips
#    the game plays (Art/Blender/kaykit_skeletons.py), plus their weapons.
# Output: Assets/WaterRoad/Art/KayKit/{Dungeon,Skeletons}. Run from the repo root, with Unity closed:
#   powershell -ExecutionPolicy Bypass -File Tools\fetch-kaykit.ps1 [-Blender C:\path\to\blender.exe]
param(
    [string]$Blender = ""
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$work = Join-Path $env:TEMP "waterroad-kaykit"
$outD = Join-Path $repo "Assets\WaterRoad\Art\KayKit\Dungeon"
$outS = Join-Path $repo "Assets\WaterRoad\Art\KayKit\Skeletons"
New-Item -ItemType Directory -Force $work, $outD, $outS | Out-Null

function Fetch($name, $commit) {
    $dir = Join-Path $work $name
    if (-not (Test-Path $dir)) { git clone --quiet "https://github.com/KayKit-Game-Assets/$name" $dir }
    git -C $dir -c advice.detachedHead=false checkout --quiet $commit
    return $dir
}
$dungeon = Fetch "KayKit-Dungeon-Remastered-1.0" "b0ca9bd"
$skel = Fetch "KayKit-Character-Pack-Skeletons-1.0" "15b62b9"

# ---- Dungeon pieces ----
$pieces = @("barrel_large","barrel_small_stack","bed_decorated","bed_frame","bottle_A_green","bottle_B_brown","box_large","box_stacked",
    "candle_lit","candle_triple","chair","chest","crates_stacked","floor_dirt_large","floor_dirt_large_rocky","floor_tile_big_grate",
    "floor_tile_large","floor_tile_large_rocks","keyring_hanging","pillar","pillar_decorated","rubble_half","rubble_large",
    "shelf_small_candles","stairs_wide","stool","sword_shield_broken","table_long","table_long_decorated_A","table_medium",
    "torch_mounted","trunk_medium_A","wall","wall_arched","wall_cracked","wall_doorway","wall_gated","wall_pillar","wall_shelves")
$dsrc = Join-Path $dungeon "addons\kaykit_dungeon_remastered\Assets"
foreach ($p in $pieces) { Copy-Item (Join-Path $dsrc "fbx\$p.fbx") $outD -Force }
Copy-Item (Join-Path $dsrc "texture\dungeon_texture.png") $outD -Force
Copy-Item (Join-Path $dungeon "LICENSE.txt") $outD -Force -ErrorAction SilentlyContinue

# ---- Skeletons ----
$ssrc = Join-Path $skel "addons\kaykit_character_pack_skeletons"
foreach ($w in @("Skeleton_Axe","Skeleton_Blade","Skeleton_Crossbow","Skeleton_Staff","Skeleton_Shield_Small_A")) {
    Copy-Item (Join-Path $ssrc "Assets\fbx\$w.fbx") $outS -Force
}
Copy-Item (Join-Path $ssrc "Characters\fbx\skeleton_texture.png") $outS -Force
Copy-Item (Join-Path $skel "LICENSE.txt") $outS -Force -ErrorAction SilentlyContinue

if ($Blender -eq "") {
    $found = Get-ChildItem "$env:USERPROFILE\Apps" -Recurse -Filter blender.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $Blender = $found.FullName }
}
if ($Blender -eq "" -or -not (Test-Path $Blender)) { throw "Blender not found: pass -Blender C:\path\to\blender.exe" }
& $Blender -b --factory-startup -P (Join-Path $repo "Art\Blender\kaykit_skeletons.py") -- $ssrc $outS
if ($LASTEXITCODE -ne 0) { throw "Blender failed ($LASTEXITCODE)" }
Write-Host "KayKit art ready in $outD and $outS"
