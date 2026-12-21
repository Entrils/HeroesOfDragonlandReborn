"""Build the separate Dusk creature studies. Blender -b -P THIS -- ROOT [--wolf|--bear] [--draft|--before]."""
import sys
from pathlib import Path
import bpy
from mathutils import Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from character_art import studio_camera
from dusk_beast_coat import sculpt,build_layer
from dusk_beast_details import details
from export_fbx import export_collection

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
draft = '--draft' in sys.argv
before = '--before' in sys.argv


def studio(scene,wolf):
    camera = studio_camera(scene)
    scene.cycles.samples = 4 if draft else 16
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.use_denoising = True
    scene.render.use_persistent_data = True
    scene.render.resolution_x,scene.render.resolution_y = 1500,1050
    scene.render.resolution_percentage = 48 if draft else 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = .27
    for name,power,where,colour,size in [
        ('Soft key',354,(1.8,2.4,3.8),(1,.787,.584),2.1),
        ('Front fill',109,(-2.2,3.4,1.8),(.68,.77,1),2.8),
        ('Rim',508,(1.4,-2.8,2.7),(.44,.67,1),1.96),
        ('Back fill',340,(-1.68,-1.47,2.1),(1,.48,.204),1.7)]:
        lamp = bpy.data.objects[name]
        lamp.data.color,lamp.data.size,lamp.data.energy = colour,size,power
        lamp.location = where
        lamp.rotation_euler = (Vector((0,.15,.86))-lamp.location).to_track_quat('-Z','Y').to_euler()
    floor = bpy.data.objects['Studio shadow floor']
    floor.location.z = .021 if wolf else .006
    floor.data.materials[0].node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.024,.033,.045,1)
    return camera


def pose(scene,rig,camera,name,action,frame,eye,target,width):
    clip = bpy.data.actions['AN_'+name+'_'+action]
    rig.animation_data_create()
    rig.animation_data.action = clip
    rig.animation_data.action_slot = clip.slots[0]
    scene.frame_start,scene.frame_end = (int(t) for t in clip.frame_range)
    scene.frame_set(frame)
    camera.location = eye
    camera.rotation_euler = (Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale = width
    bpy.context.view_layer.update()


def build(name):
    wolf = name=='TimberWolf'
    directory = root/'ArtSource/Creatures'/('SK_'+name)
    bpy.ops.wm.open_mainfile(filepath=str(directory/('SK_'+name+'.blend')),load_ui=False)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    skin = bpy.data.objects[name+'_Surface']
    rig = skin.parent
    out = directory/'Dusk'
    out.mkdir(exist_ok=True)
    folder = root/'.utmp' if draft else out
    folder.mkdir(exist_ok=True)
    if not before:
        sculpt(skin,wolf)
        details(skin,wolf,bpy.data.collections['EXPORT'])
        build_layer(skin,wolf,False,bpy.data.collections['EXPORT'])
        study = bpy.data.collections.new('Fine winter coat  •  close views')
        scene.collection.children.link(study)
        build_layer(skin,wolf,True,study)
        smooth = skin.modifiers.new('Sculpt finish','SUBSURF')
        smooth.levels = smooth.render_levels = 1
        smooth.uv_smooth = 'PRESERVE_BOUNDARIES'
        skin.modifiers.move(len(skin.modifiers)-1,0)
        if '--export' in sys.argv:
            export_collection(out/('SK_'+name+'_Dusk.fbx'),bake_animation=False)
    camera = studio(scene,wolf)
    shots = [
        ('Body','Idle',12,(3.02,3.77,1.36),(0,-.157,.675),2.64),
        ('Face','Threat',12,(1.76,3.41,1.34),(0,.753,.938),1.16),
        ('Trot','Trot',7,(3.76,2.32,1.34),(0,-.16,.65),2.96)] if wolf else [
        ('Body','Idle',12,(3.16,4.35,1.41),(0,.059,.807),2.85),
        ('Face','Warning',20,(1.89,3.64,1.59),(0,.94,1.186),1.57),
        ('Profile','Idle',1,(4.8,.46,1.56),(0,.103,.837),3.12)]
    pose(scene,rig,camera,name,*shots[0][1:])
    if not draft and not before:
        scene.render.filepath = '//Review/'
        bpy.ops.wm.save_as_mainfile(filepath=str(out/('SK_'+name+'_Dusk.blend')),compress=True)
    for label,*params in shots:
        if '--views' in sys.argv and label not in sys.argv[sys.argv.index('--views')+1:]:
            continue
        pose(scene,rig,camera,name,*params)
        scene.render.filepath = str(folder/(name+('_Before_' if before else '_Dusk_')+label+'.png'))
        bpy.ops.render.render(write_still=True)


if '--bear' not in sys.argv:
    build('TimberWolf')
if '--wolf' not in sys.argv:
    build('BrownBear')
