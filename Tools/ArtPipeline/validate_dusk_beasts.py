"""Blender -b -P Tools/ArtPipeline/validate_dusk_beasts.py -- ROOT [--wolf|--bear] [--renders] [--large]."""
import sys
import struct
from pathlib import Path
import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
from create_large_beasts import FACTORS

large = '--large' in sys.argv
root = Path(sys.argv[sys.argv.index('--')+1]).resolve()


def bones(rig):
    return {b.name:b.parent.name if b.parent else None for b in rig.data.bones}


def sample_animation(rig):
    # Compare every bone in three poses per action. Copy values before opening another file.
    samples = {}
    scene = bpy.context.scene
    rig.animation_data_create()
    for clip in bpy.data.actions:
        rig.animation_data.action = clip
        rig.animation_data.action_slot = clip.slots[0]
        lo,hi = map(int,clip.frame_range)
        for t in (lo,(lo+hi)//2,hi):
            scene.frame_set(t)
            samples[clip.name,t] = np.array([b.matrix for b in rig.pose.bones])
    return samples


def measure(obj,rig):
    assert obj.parent == rig and any(m.type=='ARMATURE' and m.object==rig for m in obj.modifiers)
    mesh = obj.data
    assert len(mesh.uv_layers) and len(mesh.materials)
    assert all(g.name in rig.data.bones for g in obj.vertex_groups)
    # Check every vertex, including tips of the two layers of guard hairs.
    for v in mesh.vertices:
        weights = [g.weight for g in v.groups if g.weight>0]
        assert weights and abs(sum(weights)-1)<.001, (obj.name,v.index,weights)
        if obj.name.startswith('Dusk_'):
            assert len(weights)<=4
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    coords = np.empty(len(evaluated.vertices)*3,np.float32)
    evaluated.vertices.foreach_get('co',coords)
    assert np.isfinite(coords).all() and np.abs(coords).max()<3
    return len(evaluated.loop_triangles)


def validate(name):
    stem = 'SK_'+name
    variant = 'DuskLarge' if large else 'Dusk'
    factor = FACTORS[name] if large else 1
    directory = root/'ArtSource/Creatures'/stem
    folder = directory/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(directory/(stem+'.blend')),load_ui=False)
    skin = bpy.data.objects[name+'_Surface']
    rig = skin.parent
    original = len(skin.data.loop_triangles)
    skeleton = bones(rig)
    rest = np.array([b.matrix_local for b in rig.data.bones])
    rest[:,:3,3] *= factor
    transform = np.array(rig.matrix_world)
    samples = sample_animation(rig)
    assert samples
    for pose in samples.values():
        pose[:,:3,3] *= factor
    bpy.ops.wm.open_mainfile(filepath=str(folder/(stem+'_'+variant+'.blend')),load_ui=False)
    skin = bpy.data.objects[name+'_Surface']
    rig = skin.parent
    assert bones(rig)==skeleton
    assert np.allclose(transform,np.array(rig.matrix_world))
    actual = np.array([b.matrix_local for b in rig.data.bones])
    print('Rest matrix max error',np.abs(actual-rest).max(),flush=True)
    assert np.allclose(rest,actual,atol=1e-5)
    assert bpy.context.scene.unit_settings.scale_length==1
    assert bpy.context.scene.camera
    deps = bpy.context.evaluated_depsgraph_get()
    bounds = np.array([corner for obj in rig.children if obj.type=='MESH'
                       for corner in obj.evaluated_get(deps).bound_box])
    print(name,variant,'Idle 12 XYZ metres',np.ptp(bounds,axis=0).round(4),flush=True)
    assert abs(bounds[:,2].min())<.025
    counts = {o.name:measure(o,rig) for o in rig.children if o.type=='MESH'}
    print(name,'original',original,'new',counts,'total',sum(counts.values()),flush=True)
    export = {o.name for o in bpy.data.collections['EXPORT'].all_objects if o.type=='MESH'}
    assert export=={name+'_Surface','Dusk_FacialDetail','Dusk_Locks'}
    assert counts.keys()-export=={'Dusk_FineCoat'}
    poses = sample_animation(rig)
    assert poses.keys()==samples.keys()
    for key in poses:
        assert np.allclose(poses[key],samples[key],atol=1e-5),key
    print(name,len(skeleton),'bones',len(poses),'pose samples OK',flush=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(folder/(stem+'_'+variant+'.fbx')),use_anim=False)
    rig, = [o for o in bpy.context.scene.objects if o.type=='ARMATURE']
    assert bones(rig)==skeleton
    for b in rig.data.bones:
        position = rig.matrix_world@b.head_local
        assert np.allclose(position,rest[list(skeleton).index(b.name),:3,3],atol=.0002), (b.name,position)
    imported = {o.name:measure(o,rig) for o in bpy.context.scene.objects if o.type=='MESH'}
    print(name,'reimported FBX',imported,'total',sum(imported.values()),flush=True)
    assert imported=={k:counts[k] for k in export}
    if '--renders' in sys.argv:
        shots = ('Scale',) if large else ('Body','Face','Trot' if name=='TimberWolf' else 'Profile')
        stages = ('Dusk','DuskLarge') if large else ('Before','Dusk')
        dimensions = (1800,1020) if large else (1500,1050)
        for shot in shots:
            for stage in stages:
                path = folder/f'{name}_{stage}_{shot}.png'
                with path.open('rb') as f:
                    header = f.read(24)
                assert header.startswith(b'\x89PNG') and struct.unpack('>II',header[16:])==dimensions,path
    print(name,'PASS',flush=True)


if '--bear' not in sys.argv:
    validate('TimberWolf')
if '--wolf' not in sys.argv:
    validate('BrownBear')
