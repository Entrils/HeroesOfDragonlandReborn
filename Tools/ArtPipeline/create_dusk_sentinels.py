"""Blender -b -P Tools/ArtPipeline/create_dusk_sentinels.py -- ROOT [--before|--draft] [--knight|--warden]."""
import sys
from pathlib import Path
from types import SimpleNamespace
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
from character_art import studio_camera
from create_neutral_knight import Knight
from export_fbx import export_collection

SIZES = {'NeutralKnight':1.115, 'StoneWarden':1.18}
SHOTS = {
    'NeutralKnight':[
        ('Body',(2.25,7.4,2.1),(.09,.08,1.065),2.46),
        ('Detail',(-1.28,5.4,2.09),(0,.08,1.766),1.09),
        ('Guard',(.95,6.1,2.15),(.07,.10,1.07),2.53)],
    'StoneWarden':[
        ('Body',(3.39,8.34,3.98),(0,0,2.32),5.46),
        ('Detail',(1.82,6.5,4.35),(0,.12,3.645),2.91),
        ('Cleave',(4.01,8.1,4.15),(0,0,2.5),6.48)]
}


def studio(scene,knight):
    camera = scene.camera or studio_camera(scene)
    scene.cycles.samples = 4 if draft else 14
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.use_denoising = True
    scene.render.use_persistent_data = True
    scene.render.resolution_x,scene.render.resolution_y = 1080,1350
    scene.render.resolution_percentage = 44 if draft else 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = .34
    bg = scene.world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value=(.105,.14,.196,1)
    bg.inputs['Strength'].default_value=.36
    scale = 1 if knight else 2.12
    for name,power,where,colour,size in [
        ('Soft key',490,(2.27,2.68,3.8),(1,.808,.622),2.25),
        ('Front fill',196,(-2.2,3.4,1.8),(.59,.735,1),2.86),
        ('Rim',646,(1.4,-2.8,2.7),(.41,.70,1),1.97),
        ('Back fill',435,(-1.68,-1.47,2.1),(1,.44,.192),1.58)]:
        lamp = bpy.data.objects[name]
        lamp.data.color,lamp.data.size,lamp.data.energy = colour,size*scale,power*scale**2
        lamp.location = Vector(where)*scale
        lamp.rotation_euler = (Vector((0,.1,1.22))*scale-lamp.location).to_track_quat('-Z','Y').to_euler()
    floor = bpy.data.objects['Studio shadow floor']
    floor.location.z = 0
    floor.data.materials[0].node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.021,.028,.04,1)
    return camera


def pose(scene,rig,name,shot,scale):
    label,eye,target,width = shot
    if name=='NeutralKnight':
        # Reuse the authored two-bone poses in the original coordinate system.
        for b in rig.pose.bones:
            b.matrix_basis = Matrix.Identity(4)
        offsets = knight_poses[label=='Guard']
        for b in rig.pose.bones:
            b.matrix_basis = offsets[b.name]
            b.location *= scale
    else:
        action = 'Cleave' if label=='Cleave' else 'Idle'
        clip = bpy.data.actions['AN_StoneWarden_'+action]
        rig.animation_data_create()
        rig.animation_data.action = clip
        rig.animation_data.action_slot = clip.slots[0]
        scene.frame_start,scene.frame_end = (int(t) for t in clip.frame_range)
        scene.frame_set(30 if label=='Cleave' else 8)
    camera = scene.camera
    camera.location = eye
    camera.rotation_euler = (Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale = width
    rig.update_tag()
    bpy.context.view_layer.update()


def enlarge(rig,scale):
    transform = Matrix.Scale(scale,4)
    for obj in rig.children:
        if obj.type=='MESH':
            obj.data.transform(transform)
            obj.data.update()
            for mod in obj.modifiers:
                if mod.type=='DISPLACE':
                    mod.strength *= scale
                    mod.texture.noise_scale *= scale
    rig.data.transform(transform)
    for action in bpy.data.actions:
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for curve in bag.fcurves:
                        if curve.data_path.endswith('.location'):
                            for point in curve.keyframe_points:
                                point.co.y *= scale
                                point.handle_left.y *= scale
                                point.handle_right.y *= scale
                            curve.update()


def build(name):
    knight = name=='NeutralKnight'
    directory = root/'ArtSource/Characters'/('SK_'+name)
    bpy.ops.wm.open_mainfile(filepath=str(directory/('SK_'+name+'.blend')),load_ui=False)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    skin = bpy.data.objects[name+'_Surface']
    rig = skin.parent
    out = directory/'Dusk'
    out.mkdir(exist_ok=True)
    folder = root/'.utmp' if draft else out
    folder.mkdir(exist_ok=True)
    if knight:
        for guard in (False,True):
            Knight.pose(SimpleNamespace(rig=rig),guard)
            knight_poses[guard]={b.name:b.matrix_basis.copy() for b in rig.pose.bones}
    scale = 1 if before else SIZES[name]
    if not before:
        from dusk_sentinel_art import dress
        rig.data.pose_position = 'REST'
        bpy.context.view_layer.update()
        dress(skin,knight)
        enlarge(rig,scale)
        bpy.context.view_layer.update()
        if '--export' in sys.argv:
            # The master keeps render subdivision and surface erosion editable.
            mods=[m for o in rig.children for m in o.modifiers if m.type in ('SUBSURF','DISPLACE')]
            for mod in mods:
                mod.show_viewport = mod.show_render = False
            export_collection(out/('SK_'+name+'_Dusk.fbx'),bake_animation=False)
            for mod in mods:
                mod.show_viewport = mod.show_render = True
        rig.data.pose_position = 'POSE'
    studio(scene,knight)
    pose(scene,rig,name,SHOTS[name][0],scale)
    deps=bpy.context.evaluated_depsgraph_get()
    bounds = [Vector(c) for obj in rig.children for c in obj.evaluated_get(deps).bound_box]
    low,high = min(p.z for p in bounds),max(p.z for p in bounds)
    print(name,'bounds',low,high,'triangles',sum(len(o.evaluated_get(deps).data.loop_triangles)
        for o in rig.children if o.type=='MESH'),flush=True)
    bpy.data.objects['Studio shadow floor'].location.z = low+.002
    if not draft and not before:
        scene.render.filepath = '//Review/'
        bpy.ops.wm.save_as_mainfile(filepath=str(out/('SK_'+name+'_Dusk.blend')),compress=True)
    for shot in SHOTS[name]:
        if '--views' in sys.argv and shot[0] not in sys.argv[sys.argv.index('--views')+1:]:
            continue
        pose(scene,rig,name,shot,scale)
        scene.render.filepath = str(folder/(name+('_Before_' if before else '_Dusk_')+shot[0]+'.png'))
        bpy.ops.render.render(write_still=True)


knight_poses = {}
if __name__=='__main__':
    root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
    draft = '--draft' in sys.argv
    before = '--before' in sys.argv
    if '--warden' not in sys.argv:
        build('NeutralKnight')
    if '--knight' not in sys.argv:
        build('StoneWarden')
