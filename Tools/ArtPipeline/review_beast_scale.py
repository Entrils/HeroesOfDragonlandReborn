"""Render Dusk and DuskLarge with the same unscaled Border Scout and fixed camera."""
import sys
import math
from pathlib import Path
import bpy
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
draft = '--draft' in sys.argv


def review(name, variant):
    wolf = name=='TimberWolf'
    directory = root/'ArtSource/Creatures'/('SK_'+name)/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(directory/f'SK_{name}_{variant}.blend'),load_ui=False)
    scene = bpy.context.scene
    rig = bpy.data.objects[name+'_Surface'].parent
    scout = root/'ArtSource/Characters/SK_BorderScout/SK_BorderScout_Ashwing.blend'
    with bpy.data.libraries.load(str(scout),link=False) as (_,library):
        library.collections = ['EXPORT']
    collection = library.collections[0]
    scene.collection.children.link(collection)
    reference, = [o for o in collection.all_objects if o.type=='ARMATURE']
    assert reference.scale[:] == (1,1,1)
    reference.location.x = 1.56
    reference.rotation_euler.z = .29
    rig.location.x = -.52 if wolf else -.65
    rig.rotation_euler.z = math.radians(49 if wolf else 44)
    scene.frame_set(12)
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    floor = bpy.data.objects['Studio shadow floor']
    floor.location.z = 0

    # Ground each silhouette independently without altering dimensions.
    for model,objects in [(reference,collection.all_objects),(rig,rig.children)]:
        bounds = [obj.matrix_world@Vector(corner) for item in objects
                  if item.type=='MESH' and not item.hide_render
                  for obj in [item.evaluated_get(deps)] for corner in obj.bound_box]
        low,high = min(p.z for p in bounds),max(p.z for p in bounds)
        model.location.z -= low
        print(model.name,'height',round(high-low,4),'offset',low,flush=True)
    camera = scene.camera
    camera.location = (0,8,2.14)
    camera.rotation_euler = (Vector((0,0,1.161))-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale = 4.93
    for label in ('Soft key','Front fill','Rim','Back fill'):
        light = bpy.data.objects[label]
        light.location *= 1.46
        light.data.energy *= 2.12
        light.data.size *= 1.46
    scene.render.resolution_x,scene.render.resolution_y = 1800,1020
    scene.render.resolution_percentage = 40 if draft else 100
    scene.cycles.samples = 3 if draft else 12
    scene.render.use_persistent_data = False
    folder = root/'.utmp' if draft else directory
    folder.mkdir(exist_ok=True)
    scene.render.filepath = str(folder/f'{name}_{variant}_Scale.png')
    bpy.ops.render.render(write_still=True)


for name in ['BrownBear','TimberWolf']:
    if ('--wolf' in sys.argv and name!='TimberWolf') or ('--bear' in sys.argv and name!='BrownBear'):
        continue
    for variant in (['Dusk'] if '--before' in sys.argv else ['DuskLarge']):
        review(name,variant)
