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
    "Animations/Female/Idles/HumanF@Idle01.fbx",
    "Animations/Female/Movement/Walk/HumanF@Walk01_Forward.fbx",
    "Animations/Female/Movement/Run/HumanF@Run01_Forward.fbx",
])

PACKS = {"people": KEVIN}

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
    path = os.path.join(STORE, rel)
    if not os.path.exists(path):
        print(f"missing pack: {path} (download it in the Package Manager, My Assets)")
        return 0
    want = {prefix + w for w in wanted}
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
        if name not in want or "asset" not in e:
            continue
        out = os.path.join(DEST, folder, name[len(prefix):])
        os.makedirs(os.path.dirname(out), exist_ok=True)
        open(out, "wb").write(e["asset"])
        if "asset.meta" in e:
            open(out + ".meta", "wb").write(e["asset.meta"])
        n += 1
        want.discard(name)
    for w in sorted(want):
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
