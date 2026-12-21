"""Blender -b -P Tools/ArtPipeline/validate_borderwood_keep.py -- ROOT [--renders]."""
import sys
import struct
from pathlib import Path

import bpy
import numpy as np

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
folder = root/'ArtSource/Environment/BorderwoodRoad'
frames = {1:'Game',41:'Detail',81:'Vista',121:'Portal',161:'Oak'}


def open_scene(name):
    bpy.ops.wm.open_mainfile(filepath=str(folder/(name+'.blend')),load_ui=False)
    return bpy.context.scene


def transform(obj):
    return tuple(round(v,5) for row in obj.matrix_world for v in row)


def lighting(scene):
    lights = sorted((o.name,transform(o),o.data.type,o.data.energy,tuple(o.data.color))
                    for o in scene.objects if o.type=='LIGHT')
    sky = scene.world.node_tree.nodes
    pano = next(n for n in sky if n.type=='TEX_ENVIRONMENT')
    return lights,pano.image.filepath,sky['Background'].inputs[1].default_value,scene.view_settings.exposure


def optics(scene,frame):
    scene.frame_set(frame)
    camera = scene.camera
    assert camera.name == frames[frame],frame
    c = camera.data
    return (transform(camera),c.lens,c.sensor_fit,c.sensor_width,c.sensor_height,c.dof.use_dof,
            c.dof.focus_distance,c.dof.aperture_fstop)


def triangles(scene,objects):
    graph = bpy.context.evaluated_depsgraph_get()
    counts = {}
    total = 0
    for o in objects:
        mesh = o.evaluated_get(graph).data
        if mesh.name not in counts:
            coords = np.empty(3*len(mesh.vertices),dtype=np.float32)
            mesh.vertices.foreach_get('co',coords)
            assert np.isfinite(coords).all(),o.name
            counts[mesh.name] = len(mesh.loop_triangles)
        total += counts[mesh.name]
    return len(objects),len(counts),total


before = open_scene('BorderwoodRoad')
reference = lighting(before)
cameras = {i:optics(before,i) for i in (1,41,81)}
old_trees = [o for o in before.objects if o.name.startswith(('SM_AF_Tree','SM_AF_DeadTree'))]
old_gate = [o for o in before.objects if o.name.startswith(('SM_FR_Tower','SM_FR_Gate','SM_BS_ShatteredStandard','Trailing ivy'))]
print('Original trees / replaced architecture',triangles(before,old_trees),triangles(before,old_gate))
scene = open_scene('BorderwoodKeep')
assert reference == lighting(scene),'Light change'
for i in frames:
    settings = optics(scene,i)
    if i in cameras:
        assert cameras[i] == settings,frames[i]
assert not bpy.data.libraries
images = [im for im in bpy.data.images if im.source == 'FILE' and im.filepath]
for image in images:
    assert image.filepath.startswith('//') and Path(bpy.path.abspath(image.filepath)).is_file() and image.size[0],image.name
print(len(images),'file textures')
for o in scene.objects:
    if o.type=='MESH' and not o.hide_render:
        assert o.material_slots and all(s.material for s in o.material_slots),o.name
new_trees = [o for o in scene.objects if o.name.startswith(('Border oak','Pollard snag')) and not o.hide_render]
modules = list(bpy.data.collections['10  Keep of the eclipse'].objects)
assert len(new_trees) == 127
assert len([o for o in modules if o.name.startswith('Watchtower')])==4
assert all(o.hide_render for o in scene.objects if o.name.startswith(('SM_FR_Tower','SM_FR_Gate')))
print('New trees / architecture',triangles(scene,new_trees),triangles(scene,modules))
for distance in ('near','far'):
    selected = [o for o in new_trees if distance in o.data.name]
    print(distance,triangles(scene,selected), sorted(set(len(o.data.loop_triangles) for o in selected)))
if '--renders' in sys.argv:
    for name in frames.values():
        for version in ('BorderwoodRoad','BorderwoodKeep'):
            img = root/'Documentation/ArtDirection'/f'{version}_{name}.png'
            with img.open('rb') as binary:
                header = binary.read(24)
                assert header[:8] == b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',header[16:])==(1600,900),img
                binary.seek(-12,2)
                assert binary.read(8).endswith(b'IEND'),img
    print('Ten matching 1600 x 900 stills')
print('PASS: unchanged original cameras and lighting, reachable sources, finite geometry, assigned materials')
