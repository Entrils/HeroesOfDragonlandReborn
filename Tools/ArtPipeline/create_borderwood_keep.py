"""Blender -b -P Tools/ArtPipeline/create_borderwood_keep.py -- . [--draft] [--before] [--views Vista Game Detail Portal Oak]."""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
sys.path.insert(0,str(root/'Tools/ArtPipeline'))
from borderwood_grove import rebuild_grove
from borderwood_keep import rebuild_keep

folder = root/'ArtSource/Environment/BorderwoodRoad'
draft = '--draft' in sys.argv
output = root/('.utmp' if draft else 'Documentation/ArtDirection')
output.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.open_mainfile(filepath=str(folder/'BorderwoodRoad.blend'),load_ui=False)
scene = bpy.context.scene
before = '--before' in sys.argv

def review_camera(name,frame,eye,target,lens):
    obj = bpy.data.objects.new(name,bpy.data.cameras.new(name))
    bpy.data.collections['09  Cameras'].objects.link(obj)
    obj.location = eye
    obj.rotation_euler = (Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
    obj.data.lens = lens
    marker = scene.timeline_markers.new(name,frame=frame)
    marker.camera = obj

review_camera('Portal',121,(.41,-3.19,1.86),(-.08,8,5.31),19)
review_camera('Oak',161,(.74,-12.13,1.41),(-3.45,-9.21,2.82),28)
scene.frame_end = 200
if not before:
    rebuild_keep(scene)
    rebuild_grove(scene)
bpy.context.preferences.filepaths.save_version = 0
scene.render.use_persistent_data = True
if draft:
    scene.cycles.samples = 4
    scene.render.resolution_percentage = 50
elif not before:
    scene.frame_set(81)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/'BorderwoodKeep.blend'),compress=True)
frames = (121,161) if before else (81,121,161,1,41)
for frame in frames:
    scene.frame_set(frame)
    name = scene.camera.name
    if '--views' in sys.argv and name not in sys.argv[sys.argv.index('--views')+1:]:
        continue
    prefix = 'BorderwoodRoad_' if before else 'BorderwoodKeep_'
    scene.render.filepath = str(output/(prefix+name+'.png'))
    print('Rendering',name,flush=True)
    bpy.ops.render.render(write_still=True)
