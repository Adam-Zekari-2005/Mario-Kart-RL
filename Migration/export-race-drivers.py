import bpy, pathlib, sys
project=pathlib.Path(sys.argv[sys.argv.index('--')+1])
for name in ['Toad','Shyguy','Waluigi','Lemmy','Baby Mario','Peach']:
    bpy.ops.wm.open_mainfile(filepath=str(project/'Migration/BlenderSources/Models/Characters'/(name+'.blend')),load_ui=False,use_scripts=False)
    for obj in bpy.data.objects:
        obj.name=obj.name.replace('.','_')
        if obj.type=='ARMATURE':
            for bone in obj.data.bones: bone.name=bone.name.replace('.','_')
            if obj.animation_data:
                for track in list(obj.animation_data.nla_tracks): obj.animation_data.nla_tracks.remove(track)
    arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    if not arm.animation_data: arm.animation_data_create()
    arm.animation_data.action=None
    for action in list(bpy.data.actions):
        track=arm.animation_data.nla_tracks.new(); strip=track.strips.new(action.name,0,action);strip.name=action.name;track.name=action.name
    print('ROSTER ACTIONS',name,[a.name for a in bpy.data.actions],flush=True)
    bpy.ops.export_scene.fbx(filepath=str(project/'Assets/Models/Characters'/(name+'.fbx')),check_existing=False,use_selection=False,
        object_types={'ARMATURE','CAMERA','LAMP','MESH','OTHER','EMPTY'},use_mesh_modifiers=True,mesh_smooth_type='OFF',use_custom_props=True,
        bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,apply_scale_options='FBX_SCALE_ALL',primary_bone_axis='-X',secondary_bone_axis='Y')
