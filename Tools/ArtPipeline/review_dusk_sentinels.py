"""Render the size chart and the second-phase look without altering either master."""
import sys
from pathlib import Path
import bpy
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from create_dusk_sentinels import pose, SHOTS, SIZES

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
chars=root/'ArtSource/Characters'
folder=chars/'SK_StoneWarden/Dusk'
draft='--draft' in sys.argv
out=root/'.utmp' if draft else folder
out.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(folder/'SK_StoneWarden_Dusk.blend'),load_ui=False)
scene=bpy.context.scene
boss=bpy.data.objects['StoneWarden_Surface'].parent
scene.render.resolution_percentage=44 if draft else 100
scene.cycles.samples=4 if draft else 12
scene.render.use_persistent_data=False
if '--scale-only' not in sys.argv:
    boss['Fissure strength']=5.6
    boss.update_tag()
    pose(scene,boss,'StoneWarden',SHOTS['StoneWarden'][1],SIZES['StoneWarden'])
    scene.render.filepath=str(out/'StoneWarden_Dusk_Phase2.png')
    bpy.ops.render.render(write_still=True)
    boss['Fissure strength']=2.18
    boss.update_tag()


def append(path):
    with bpy.data.libraries.load(str(path),link=False) as (_,library):
        library.collections=['EXPORT']
    collection=library.collections[0]
    scene.collection.children.link(collection)
    rig,=[obj for obj in collection.all_objects if obj.type=='ARMATURE']
    return rig,collection


knight,k=append(chars/'SK_NeutralKnight/Dusk/SK_NeutralKnight_Dusk.blend')
scout,s=append(chars/'SK_BorderScout/SK_BorderScout_Ashwing.blend')
scene.frame_set(8)
bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get()
for rig,objects,x,angle in [(boss,boss.children,-1.47,-.19),
                            (knight,k.all_objects,1.043,.125),(scout,s.all_objects,2.547,.18)]:
    bounds=[obj.matrix_world@Vector(c) for src in objects if src.type=='MESH' and not src.hide_render
            for obj in [src.evaluated_get(deps)] for c in obj.bound_box]
    low=min(p.z for p in bounds)
    print(rig.name,round(max(p.z for p in bounds)-low,4),'metres',flush=True)
    rig.location=Vector((x,0,-low))
    rig.rotation_euler.z=angle
bpy.data.objects['Studio shadow floor'].location.z=.001
camera=scene.camera
camera.location=(0,12,3.8)
camera.rotation_euler=(Vector((0,0,2.341))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale=8.21
scene.render.resolution_x,scene.render.resolution_y=1920,1280
scene.render.filepath=str(out/'DuskSentinels_Scale.png')
bpy.ops.render.render(write_still=True)
