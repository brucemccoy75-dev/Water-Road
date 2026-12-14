# Quaternius modular humans (the players' bodies)

Source: Quaternius (quaternius.com), free Standard tiers, downloaded 2026-12-14 from itch.io at $0:

- **Universal Base Characters** [Standard]: 2 bodies (Superhero proportions, male and female), 8 hair
  meshes (5 hairstyles, plus beard and two eyebrow sets), FBX + glTF. Paid Source tier ($19.99): all 6-8
  bodies (Superhero, Regular and Teen proportions), 20 hairstyles, .blend files, Unity/Unreal/Godot projects.
- **Modular Character Outfits - Fantasy** [Standard] (v3.1): Ranger and Peasant, male and female, as
  modular parts, each with 3 colour textures. Paid Source tier ($20): 12 outfits (62 or 82 parts; the site
  and itch disagree), .blend files.

Licence: **CC0 1.0** (public domain), per the License_*.txt files here. Attribution is not required;
credit "Quaternius" anyway.

Kept here: the FBX files for Unity, base-colour textures cut to 1024 px (the originals are 2048-4096 px,
and only the colour map is used by the game's Stylized shader). Normal, roughness and ORM maps were left out.

Water Road > Build Modular Humans (test) builds Generated/ (the head and forearm cuts), Materials/, Prefabs/
and Scenes/ModularHumansTest.unity. `ModularHumansBuilder.Shots` (batch: -executeMethod) renders the
comparison shots. Since 12-14 the game's player bodies are built from these parts: Water Road > Build Human
Catalog writes `Resources/Humans/HumanCatalog.asset` from the game and far levels below (README, "Art: player
bodies").

## Slimming pass (triangle reduction, 2026-12-14)

The parts are heavy (a full character is 19-32k triangles; the ranger boots alone are 7k). Three reduced
levels per part, made in Blender by collapse decimation and kept beside the originals (which are unchanged):

1. `ModularHumansBuilder.ExportSources` (batch) dumps every part mesh to `<project>/Slim/src/*.json` (gitignored).
2. `blender --background --factory-startup --python Tools/slim_parts.py -- <project>/Slim` writes
   `Slim/out/L1..L3`. Budgets per slot are at the top of the script (faces and hands get more, and are
   shielded inside the decimation; tiny loose pieces are dropped at the far level).
3. `ModularHumansBuilder.BuildSlimBatch` (batch) makes `Slim/L1..L3/*.asset` meshes (same bone order and
   bind poses as the source), the registry `Slim/Q_Lods.asset`, and `Prefabs/Q_*_LOD.prefab`: a LODGroup
   with LOD0 = mid (~6.5-8.4k a character), LOD1 = game (~3.6-4.7k), LOD2 = far (~1.5-2.3k).

A ModularHuman holding the registry equips every piece at all three levels (children `Torso`, `Torso@1`,
`Torso@2`), keyed by the original mesh, so Equip/Unequip work as before. The outfits' `Size` shape key
is not carried into the reduced meshes. `ModularHumansBuilder.ShotsSlim` renders the comparison shots.
