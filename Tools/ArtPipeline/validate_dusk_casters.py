"""Blender -b -P Tools/ArtPipeline/validate_dusk_casters.py -- ROOT [--archer|--mage] [--renders]."""
import sys
import struct
from pathlib import Path
import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
from validate_dusk_sentinels import bones,measures
from create_neutral_archer import NOCK,DRAW_DELTA,RIGHT_GRIP
from create_neutral_mage import STAFF_GRIP
from create_dusk_casters import SHOTS

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()


def point(rig,name,p):
    bone=rig.pose.bones[name]
    return bone.matrix@bone.bone.matrix_local.inverted()@p


def poses(rig,archer,variant):
    scene=bpy.context.scene
    action=rig.animation_data.action
    samples={}
    end=21 if archer else 31
    for frame in (1,1+end//4,1+end//2,end-end//4,end):
        scene.frame_set(frame)
        samples[action.name,frame]=np.array([b.matrix for b in rig.pose.bones])
        if archer:
            shape=bpy.data.objects['NeutralArcher_Surface'].data.shape_keys.key_blocks['BowDraw']
            if variant:
                hood=bpy.data.objects['Dusk_Leatherwork'].data.shape_keys.key_blocks['DrawClearance']
                assert abs(hood.value-shape.value)<1e-5,(frame,hood.value,shape.value)
            if frame==end:
                assert abs(shape.value-1)<1e-6
                diff=point(rig,'LeftHand',NOCK+DRAW_DELTA)-point(rig,'RightHand',RIGHT_GRIP)
                assert diff.length<.004,diff
                print('Full draw hand to string distance',diff.length,flush=True)
        elif frame in (1,end):
            goal=(.438,.147,1.009) if frame==1 else (.466,.170,1.047)
            assert np.allclose(point(rig,'RightHand',STAFF_GRIP),goal,atol=.004)
    scene.frame_set(1)
    return samples


def shape_delta(obj,key):
    keys=obj.data.shape_keys.key_blocks
    arrays=[]
    for layer in (keys['Basis'],keys[key]):
        xyz=np.empty(3*len(layer.data),np.float32)
        layer.data.foreach_get('co',xyz)
        arrays.append(xyz.reshape(-1,3))
    return np.linalg.norm(arrays[1]-arrays[0],axis=1)


def validate(name):
    archer=name=='NeutralArcher'
    directory=root/'ArtSource/Characters'/('SK_'+name)
    folder=directory/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(directory/f'SK_{name}.blend'),load_ui=False)
    skin=bpy.data.objects[name+'_Surface']
    rig=skin.parent
    topology=bones(rig)
    bind=np.array([b.matrix_local for b in rig.data.bones])
    actions={a.name:a.frame_range[:] for a in bpy.data.actions}
    samples=poses(rig,archer,False)
    if archer:
        original=shape_delta(skin,'BowDraw')
    print(name,'original',measures(rig),flush=True)
    bpy.ops.wm.open_mainfile(filepath=str(folder/f'SK_{name}_Dusk.blend'),load_ui=False)
    skin=bpy.data.objects[name+'_Surface']
    rig=skin.parent
    assert bones(rig)==topology
    assert np.allclose(bind,np.array([b.matrix_local for b in rig.data.bones]))
    assert all(bpy.data.actions[n].frame_range[:]==r for n,r in actions.items())
    assert bpy.context.scene.camera and bpy.context.scene.unit_settings.scale_length==1
    counts=measures(rig)
    assert len(counts)==3
    print(name,counts,'total',sum(counts.values()),flush=True)
    for o in rig.children:
        for mod in o.modifiers:
            if mod.type=='SUBSURF':
                mod.show_viewport=False
    bpy.context.view_layer.update()
    reduced=measures(rig)
    tests=poses(rig,archer,True)
    for key in samples:
        assert np.allclose(tests[key],samples[key],atol=1e-5),key
    if archer:
        bow=shape_delta(skin,'BowDraw')
        clearance=shape_delta(bpy.data.objects['Dusk_Leatherwork'],'DrawClearance')
        assert np.allclose(original,bow[:len(original)],atol=.00001)
        assert np.count_nonzero(bow[len(original):]>.0001)>100 and clearance.max()>.05
    print(name,len(topology),'bones',len(actions),'source actions',len(samples),'review poses OK',flush=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(folder/f'SK_{name}_Dusk.fbx'),use_anim=False)
    rig,=[obj for obj in bpy.context.scene.objects if obj.type=='ARMATURE']
    assert bones(rig)==topology
    for b in rig.data.bones:
        assert np.allclose(rig.matrix_world@b.head_local,bind[list(topology).index(b.name),:3,3],atol=.0002),b.name
    imported=measures(rig)
    print(name,'FBX',imported,sum(imported.values()),flush=True)
    assert imported==reduced,(imported,reduced)
    if archer:
        for obj,key,reference in [(name+'_Surface','BowDraw',bow),('Dusk_Leatherwork','DrawClearance',clearance)]:
            delta=shape_delta(bpy.data.objects[obj],key)
            assert np.allclose(delta,reference,atol=.00001),key
    if '--renders' in sys.argv:
        for shot,*_ in SHOTS[name]:
            for stage in ('Before','Dusk'):
                with (folder/f'{name}_{stage}_{shot}.png').open('rb') as f:
                    header=f.read(24)
                assert header.startswith(b'\x89PNG') and struct.unpack('>II',header[16:])==(1080,1350)
    print(name,'PASS',flush=True)


if '--mage' not in sys.argv:
    validate('NeutralArcher')
if '--archer' not in sys.argv:
    validate('NeutralMage')
