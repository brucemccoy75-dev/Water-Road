"""Water Road: trim KayKit's CC0 skeletons (Kay Lousberg) to the bodies and clips the dungeon uses.
Each output FBX: one rigged skeleton (deform bones + the handslot bones) and only the clips NpcVisual plays.
Run: blender -b --factory-startup -P kaykit_skeletons.py -- <pack>/addons/kaykit_character_pack_skeletons <out dir>
(Tools/fetch-kaykit.ps1 does this for you.)"""
import bpy, sys, os
a = sys.argv[sys.argv.index('--')+1:]
SRC, OUT = a[0], a[1]
CHARS = os.path.join(SRC, "Characters", "fbx")
WEAP = os.path.join(SRC, "Assets", "fbx")
KEEP = {"Idle", "Walking_D_Skeletons", "Running_A", "1H_Melee_Attack_Chop", "1H_Ranged_Shoot", "Spellcast_Shoot",
        "Hit_A", "Death_C_Skeletons", "Skeletons_Awaken_Floor"}
BODIES = ["Skeleton_Minion", "Skeleton_Warrior", "Skeleton_Rogue", "Skeleton_Mage"]
# Weapons are not attached here: WorldBuilder.Dungeon puts them under handslot.r / handslot.l in Unity.
for body in BODIES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(CHARS, body + ".fbx"))
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    for act in list(bpy.data.actions):
        if act.name.split('|')[-1] not in KEEP: bpy.data.actions.remove(act)
        else: act.name = act.name.split('|')[-1]
    rig.animation_data_create(); rig.animation_data.action = bpy.data.actions.get("Idle")
    for o in bpy.data.objects:
        o.select_set(o.type in ('MESH', 'ARMATURE'))
    out = os.path.join(OUT, body + ".fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=1.0,
        use_armature_deform_only=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', path_mode='STRIP')
    print("WROTE", out, os.path.getsize(out) // 1024, "KB", sorted(a.name for a in bpy.data.actions))
