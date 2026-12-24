"""Pulls the parts of Bruce's Asset Store packs that Water Road uses into Assets/ThirdParty/.

The packs are paid and licensed to him, and the GitHub repo is public, so they never go into git
(.gitignore has Assets/ThirdParty/). Run this on a fresh clone, then let Unity import:
    python Tools/import_store_assets.py
A .unitypackage is a gzipped tar: one folder per asset holding `pathname`, `asset` and `asset.meta`.
We keep the .meta so Unity's import settings (humanoid rig, clip ranges) and GUIDs come with it.
"""
import os, re, sys, tarfile

STORE = os.path.join(os.environ.get("APPDATA", ""), "Unity", "Asset Store-5.x")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEST = os.path.join(ROOT, "Assets", "ThirdParty")

# Human Mega Animations (Kevin Iglesias): the two mannequins (their skeleton and avatar) and the
# clips the player animator uses. Add a clip here, re-run, then add it in PeopleBuilder.Clips.
KEVIN = ("Kevin Iglesias/Animation/Human Mega Animations Pack.unitypackage",
         "Assets/Kevin Iglesias/Human Animations/", "HumanAnimations", [
    "Models/HumanM_Model.fbx", "Models/HumanF_Model.fbx",
    "Animations/Male/Idles/HumanM@Idle01.fbx",
    "Animations/Male/Movement/Walk/HumanM@Walk01_Forward.fbx",
    "Animations/Male/Movement/Run/HumanM@Run01_Forward.fbx",
    "Animations/Male/Movement/Sprint/HumanM@Sprint01_Forward.fbx",
    "Animations/Male/Movement/Jump/HumanM@Jump01.fbx",
    "Animations/Male/Movement/Jump/HumanM@Fall01.fbx",
    "Animations/Male/Combat/1H/HumanM@CombatIdle1H01.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H01_R.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H02_R.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H03_R.fbx",
    "Animations/Male/Combat/Unarmed/HumanM@AttackPunch01_R.fbx",
    "Animations/Male/Combat/Unarmed/HumanM@AttackPunch02_L.fbx",
    "Animations/Male/Combat/Bow/HumanM@BowIdle01.fbx",
    "Animations/Male/Combat/Bow/HumanM@BowShot01 - Release.fbx",
    "Animations/Male/Combat/Spellcasting/MagicAttacks/Directional/HumanM@MagicAttackDirect1H01_R.fbx",
    "Animations/Male/Combat/Spellcasting/MagicAttacks/Omnidirectional/HumanM@MagicAttackOmni01.fbx",
    "Animations/Male/Combat/HumanM@Damage01.fbx",
    "Animations/Male/Combat/HumanM@Death01.fbx",
    "Animations/Male/Misc/Sit/HumanM@SitGround01 - Begin.fbx",
    "Animations/Male/Misc/Sit/HumanM@SitGround01 - Loop.fbx",
    "Animations/Male/Work/Gathering/HumanM@Gathering01.fbx",
    "Animations/Male/Misc/Unsheathe/HumanM@SheatheHips01_R.fbx",
    "Animations/Male/Misc/Unsheathe/HumanM@UnsheatheHips01_R.fbx",
    # The animation repass (12-24): stances, every weapon's swings, what a blow does to you, swimming, landing.
    "Animations/Male/Combat/HumanM@CombatIdle01.fbx",
    "Animations/Male/Combat/2H/HumanM@CombatIdle2H01.fbx",
    "Animations/Male/Combat/Polearm/HumanM@CombatIdlePolearm01.fbx",
    "Animations/Male/Combat/Spellcasting/HumanM@CastingIdle01.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H04_R.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H05_R.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H01_L.fbx",
    "Animations/Male/Combat/1H/HumanM@Attack1H03_L.fbx",
    "Animations/Male/Combat/1H/HumanM@AttackDW01.fbx",
    "Animations/Male/Combat/1H/HumanM@AttackDW02.fbx",
    "Animations/Male/Combat/2H/HumanM@Attack2H01.fbx",
    "Animations/Male/Combat/2H/HumanM@Attack2H02.fbx",
    "Animations/Male/Combat/2H/HumanM@Attack2H04.fbx",
    "Animations/Male/Combat/Polearm/HumanM@AttackPolearm01.fbx",
    "Animations/Male/Combat/Polearm/HumanM@AttackPolearm03.fbx",
    "Animations/Male/Combat/Unarmed/HumanM@AttackPunch03_R.fbx",
    "Animations/Male/Combat/Unarmed/HumanM@AttackKick01_R.fbx",
    "Animations/Male/Combat/Thrown/Weapon/Spear/HumanM@ThrowSpear01_R.fbx",
    "Animations/Male/Combat/Spellcasting/MagicAttacks/Directional/HumanM@MagicAttackDirect2H01.fbx",
    "Animations/Male/Combat/Shield/HumanM@BlockShield01 - Hit.fbx",
    "Animations/Male/Combat/1H/HumanM@Parry1H01_R - Hit.fbx",
    "Animations/Male/Combat/1H/HumanM@ParryDW01 - Hit.fbx",
    "Animations/Male/Combat/2H/HumanM@Parry2H01 - Hit.fbx",
    "Animations/Male/Combat/Polearm/HumanM@ParryPolearm01 - Hit.fbx",
    "Animations/Male/Combat/HumanM@Dodge01.fbx",
    "Animations/Male/Combat/HumanM@CombatDamage01.fbx",
    "Animations/Male/Combat/HumanM@CombatDamage02.fbx",
    "Animations/Male/Combat/HumanM@Damage03.fbx",
    "Animations/Male/Combat/HumanM@Stun01.fbx",
    "Animations/Male/Combat/HumanM@Knockdown01 - Fall.fbx",
    "Animations/Male/Combat/HumanM@Knockdown01 - Ground.fbx",
    "Animations/Male/Combat/HumanM@Knockdown01 - StandUp.fbx",
    "Animations/Male/Combat/HumanM@CombatDeath01.fbx",
    "Animations/Male/Combat/HumanM@CombatDeath02.fbx",
    "Animations/Male/Combat/HumanM@CombatDeath03.fbx",
    "Animations/Male/Combat/HumanM@CombatDeath04.fbx",
    "Animations/Male/Combat/HumanM@CombatDeath06.fbx",
    "Animations/Male/Combat/HumanM@Death02.fbx",
    "Animations/Male/Combat/HumanM@Death03.fbx",
    "Animations/Male/Movement/Jump/HumanM@Jump01 - Land.fbx",
    "Animations/Male/Movement/Swim/HumanM@SwimIdle01.fbx",
    "Animations/Male/Movement/Swim/SwimMovement/HumanM@Swim01_Forward.fbx",
    "Animations/Female/Idles/HumanF@Idle01.fbx",
    "Animations/Female/Movement/Walk/HumanF@Walk01_Forward.fbx",
    "Animations/Female/Movement/Run/HumanF@Run01_Forward.fbx",
])

# Animal pack deluxe (janpec): the whole pack except its demo scene and camera script, under
# Assets/ThirdParty/Animals/. Water Road > Build Animals then makes the game's animal bodies from
# the wolf, boar, bear, deer and rabbit (AnimalBuilder.cs).
ANIMALS = ("janpec", "Animal pack deluxe/", "Animals/Animal pack deluxe", None)

PACKS = {"people": KEVIN, "animals": ANIMALS}


def find_pack(rel):
    """A publisher folder (no .unitypackage named): the first package under it whose path holds the
    pack's folder name, since the Asset Store keeps them under publisher/category/name.unitypackage."""
    if rel.endswith(".unitypackage"):
        return os.path.join(STORE, rel)
    root = os.path.join(STORE, rel)
    for d, _, files in os.walk(root):
        for f in files:
            if f.endswith(".unitypackage") and "animal" in f.lower():
                return os.path.join(d, f)
    return root

# The skeleton (CGTrader free model "Skeleton", cgtrader.com/free-3d-models/character/human-anatomy/
# skeleton-e7f32f47-1381-4c18-b3eb-b4f201591ea2): free to use in the game but not to redistribute, so it
# lives outside the repo. Bruce downloads skeleton_animated.FBX and Unity5_MetalRough_Texs.rar and
# unpacks them into this folder; we copy what Unity needs. ArtImport splits its one take into clips and
# WorldBuilder.Dungeon builds the skeleton bodies from it (KayKit's CC0 skeletons when it is missing).
SKELETON_SRC = os.environ.get("WR_SKELETON_SRC", r"C:\Users\bruce\water-road-skeleton-src")
SKELETON = {
    "skeleton_animated.FBX": "skeleton_animated.FBX",
    "Unity 5 - Metal/Skeleton_Body_AlbedoTransparency.png": "Skeleton_Body_Albedo.png",
    "Unity 5 - Metal/Skeleton_Body_MetallicSmoothness.png": "Skeleton_Body_MetallicSmoothness.png",
}


def copy_skeleton():
    import shutil
    out_dir = os.path.join(DEST, "Skeleton")
    n = 0
    for src, dst in SKELETON.items():
        p = os.path.join(SKELETON_SRC, src)
        if not os.path.exists(p):
            print("missing:", p)
            continue
        os.makedirs(out_dir, exist_ok=True)
        shutil.copyfile(p, os.path.join(out_dir, dst))
        n += 1
    print(f"Skeleton: {n} files")
    return n


def extract(pack):
    rel, prefix, folder, wanted = pack
    path = find_pack(rel)
    if not os.path.exists(path):
        print(f"missing pack: {path} (download it in the Package Manager, My Assets)")
        return 0
    want = {prefix + w for w in wanted} if wanted else None
    entries = {}
    with tarfile.open(path, "r:gz") as t:
        for m in t:
            parts = m.name.split("/")
            if len(parts) < 2 or not m.isfile():
                continue
            g, leaf = parts[-2], parts[-1]
            if leaf in ("pathname", "asset", "asset.meta"):
                entries.setdefault(g, {})[leaf] = t.extractfile(m).read()
    n = 0
    for g, e in entries.items():
        name = e.get("pathname", b"").decode("utf-8", "replace").splitlines()[0] if "pathname" in e else ""
        if "asset" not in e:
            continue
        if want is None:
            # Whole-pack mode: everything under the pack's folder, wherever the package roots it.
            at = name.find(prefix)
            if at < 0:
                continue
            sub = name[at + len(prefix):]
            if not sub or sub.startswith(("Scenes/", "Scripts/")):
                continue
        elif name not in want:
            continue
        else:
            sub = name[len(prefix):]
        out = os.path.join(DEST, folder, sub)
        os.makedirs(os.path.dirname(out), exist_ok=True)
        open(out, "wb").write(e["asset"])
        if "asset.meta" in e:
            open(out + ".meta", "wb").write(e["asset.meta"])
        n += 1
        if want is not None:
            want.discard(name)
    for w in sorted(want or ()):
        print("not found in the pack:", w)
    print(f"{folder}: {n} files")
    return n


if __name__ == "__main__":
    names = sys.argv[1:] or list(PACKS) + ["skeleton"]
    for k in names:
        if k == "skeleton":
            copy_skeleton()
        else:
            extract(PACKS[k])
