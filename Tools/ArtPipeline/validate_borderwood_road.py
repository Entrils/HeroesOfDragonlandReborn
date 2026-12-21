"""Reopen the saved study and check its cameras, external assets and puddle boundaries."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
source = root/'ArtSource/Environment/BorderwoodRoad'
bpy.ops.wm.open_mainfile(filepath=str(source/'BorderwoodRoad.blend'),load_ui=False)
scene = bpy.context.scene
for frame,name in [(1,'Game'),(41,'Detail'),(81,'Vista')]:
    scene.frame_set(frame)
    assert scene.camera.name == name, (frame,scene.camera.name)
    if name == 'Game':
        cam = scene.camera.data
        assert cam.sensor_fit == 'VERTICAL'
        fov = math.degrees(2*math.atan(cam.sensor_height/(2*cam.lens)))
        assert abs(fov-60)<.01 and abs(math.degrees(scene.camera.rotation_euler.x)-70)<.01

assert not bpy.data.libraries
images = [im for im in bpy.data.images if im.source == 'FILE' and im.filepath]
scans = []
for image in images:
    path = Path(bpy.path.abspath(image.filepath)).resolve()
    assert image.filepath.startswith('//') and path.is_file() and image.size[0], path
    if path.parent == source/'Scans':
        assert tuple(image.size) == (2048,2048),path
        scans.append(path)
assert len(set(scans)) == 16
for obj in scene.objects:
    if obj.type == 'MESH':
        assert obj.material_slots and all(s.material for s in obj.material_slots),obj.name

terrain = next(o for o in scene.objects if o.name.startswith('Twin ruts'))
assert all(k in terrain.data.attributes for k in ('wet','litter'))
pools = [o for o in scene.objects if o.name.startswith('Rain in wheel tracks')]
assert len(pools) == 4
down = Vector((0,0,-1))
for pool in pools:
    # Fan vertex zero is the visible middle. The rim must be buried at every sample.
    local = terrain.matrix_world.inverted() @ pool.matrix_world
    center,*rim = [local @ v.co for v in pool.data.vertices]
    def clearance(point):
        hit,location,_,_ = terrain.ray_cast(point-down,down)
        assert hit,pool.name
        return point.z-location.z
    assert clearance(center)>0,pool.name
    gap = max(clearance(p.lerp(rim[i-1],t)) for i,p in enumerate(rim) for t in (0,.25,.5,.75))
    print(pool.name,'highest edge relative to bed (mm)',round(gap*1000,2))
    assert gap<0,pool.name
print('PASS',len(images),'textures, 3 cameras, 4 pools,',len(terrain.data.vertices),'terrain vertices')
