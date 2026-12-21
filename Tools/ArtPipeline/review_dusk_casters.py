"""Blender -b -P Tools/ArtPipeline/review_dusk_casters.py -- ROOT [--draft]."""
import sys
from pathlib import Path
import bpy
from mathutils import Vector

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
chars=root/'ArtSource/Characters'
folder=chars/'SK_NeutralMage/Dusk'
draft='--draft' in sys.argv
out=root/'.utmp' if draft else folder
out.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(folder/'SK_NeutralMage_Dusk.blend'),load_ui=False)
scene=bpy.context.scene
scene.render.use_persistent_data=False
scene.render.resolution_percentage=42 if draft else 100
scene.cycles.samples=4 if draft else 14


def append(path):
    with bpy.data.libraries.load(str(path),link=False) as (_,library):
        library.collections=['EXPORT']
    collection=library.collections[0]
    scene.collection.children.link(collection)
    rig,=[obj for obj in collection.all_objects if obj.type=='ARMATURE']
    return rig,collection


archer,a=append(chars/'SK_NeutralArcher/Dusk/SK_NeutralArcher_Dusk.blend')
knight,k=append(chars/'SK_NeutralKnight/Dusk/SK_NeutralKnight_Dusk.blend')
scout,s=append(chars/'SK_BorderScout/SK_BorderScout_Ashwing.blend')
mage=bpy.data.objects['NeutralMage_Surface'].parent
scene.frame_set(1)
bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get()
for rig,objects,x,angle in [(mage,mage.children,-2.066,.19),(archer,a.all_objects,-.546,-.18),
                            (knight,k.all_objects,.743,.427),(scout,s.all_objects,2.414,.18)]:
    bounds=[obj.matrix_world@Vector(c) for src in objects if src.type=='MESH' and not src.hide_render
            for obj in [src.evaluated_get(deps)] for c in obj.bound_box]
    low=min(p.z for p in bounds)
    print(rig.name,round(max(p.z for p in bounds)-low,4),'metres incl equipment',low,flush=True)
    rig.location=Vector((x,0,-low))
    rig.rotation_euler.z=angle
bpy.data.objects['Studio shadow floor'].location.z=.001
for label in ('Soft key','Front fill','Rim','Back fill'):
    light=bpy.data.objects[label]
    light.location*=1.46
    light.data.energy*=2.02
    light.data.size*=1.36
camera=scene.camera
camera.location=(.13,10,1.79)
camera.rotation_euler=(Vector((.13,0,1.085))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale=5.99
scene.render.resolution_x,scene.render.resolution_y=2240,1120
scene.render.filepath=str(out/'DuskCasters_Scale.png')
bpy.ops.render.render(write_still=True)
