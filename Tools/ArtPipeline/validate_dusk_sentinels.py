"""Blender -b -P Tools/ArtPipeline/validate_dusk_sentinels.py -- ROOT [--knight|--warden] [--renders]."""
import sys
import struct
from pathlib import Path
import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
from create_dusk_sentinels import SIZES

def bones(rig):
    return {b.name:b.parent.name if b.parent else None for b in rig.data.bones}


def sample(rig,scale):
    samples={}
    rig.animation_data_create()
    for clip in bpy.data.actions:
        if 'Prototype' in clip.name and clip.name.split('_')[-1] not in ('Attack','Block','Idle','HeavyAttack'):
            continue
        rig.animation_data.action=clip
        rig.animation_data.action_slot=clip.slots[0]
        lo,hi=map(int,clip.frame_range)
        for t in (lo,(lo+hi)//2,hi):
            bpy.context.scene.frame_set(t)
            p=np.array([b.matrix for b in rig.pose.bones])
            p[:,:3,3]*=scale
            samples[clip.name,t]=p
    return samples


def measures(rig):
    result={}
    deps=bpy.context.evaluated_depsgraph_get()
    for obj in bpy.context.scene.objects:
        if obj.type!='MESH' or obj.name=='Studio shadow floor':
            continue
        assert any(mod.type=='ARMATURE' and mod.object==rig for mod in obj.modifiers),obj.name
        assert obj.data.uv_layers and obj.data.materials
        indices={g.index for g in obj.vertex_groups if g.name in rig.data.bones}
        for v in obj.data.vertices:
            total=sum(g.weight for g in v.groups if g.group in indices)
            assert abs(total-1)<.001,(obj.name,v.index,total)
        geo=obj.evaluated_get(deps).data
        xyz=np.empty(3*len(geo.vertices),np.float32)
        geo.vertices.foreach_get('co',xyz)
        assert np.isfinite(xyz).all() and np.abs(xyz).max()<7
        result[obj.name]=len(geo.loop_triangles)
    return result


def validate(name):
    knight=name=='NeutralKnight'
    scale=SIZES[name]
    folder=root/'ArtSource/Characters'/('SK_'+name)
    bpy.ops.wm.open_mainfile(filepath=str(folder/f'SK_{name}.blend'),load_ui=False)
    skin=bpy.data.objects[name+'_Surface']
    rig=skin.parent
    topology=bones(rig)
    actions={a.name:a.frame_range[:] for a in bpy.data.actions}
    bind=np.array([b.matrix_local for b in rig.data.bones])
    bind[:,:3,3]*=scale
    original=measures(rig)
    check=sample(rig,scale)
    folder=folder/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(folder/f'SK_{name}_Dusk.blend'),load_ui=False)
    rig=bpy.data.objects[name+'_Surface'].parent
    assert bones(rig)==topology
    assert np.allclose(bind,np.array([b.matrix_local for b in rig.data.bones]),atol=1e-5)
    assert actions=={a.name:a.frame_range[:] for a in bpy.data.actions}
    assert bpy.context.scene.unit_settings.scale_length==1 and rig.scale[:]==(1,1,1)
    assert bpy.context.scene.camera
    counts=measures(rig)
    assert len(counts)==(2 if knight else 3),counts
    print(name,original,counts,'total',sum(counts.values()),flush=True)
    if not knight:
        for power in (2.18,5.6):
            rig['Fissure strength']=power
            rig.update_tag()
            bpy.context.view_layer.update()
            tree=bpy.data.materials['Dusk Luminous veins'].node_tree
            value=tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value
            assert abs(value-power)<.001,(value,power)
    tests=sample(rig,1)
    assert tests.keys()==check.keys() and len(tests)>=9
    for key in tests:
        assert np.allclose(tests[key],check[key],atol=2e-5),key
    print(name,len(topology),'bones',len(actions),'actions',len(tests),'pose samples OK',flush=True)
    for obj in rig.children:
        for mod in obj.modifiers:
            if mod.type in ('SUBSURF','DISPLACE'):
                mod.show_viewport=False
    bpy.context.view_layer.update()
    reduced=measures(rig)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(folder/f'SK_{name}_Dusk.fbx'),use_anim=False)
    rig,=[obj for obj in bpy.context.scene.objects if obj.type=='ARMATURE']
    assert bones(rig)==topology
    for b in rig.data.bones:
        assert np.allclose(rig.matrix_world@b.head_local,bind[list(topology).index(b.name),:3,3],atol=.0002),b.name
    imported=measures(rig)
    print(name,'FBX',imported,sum(imported.values()),flush=True)
    assert imported==reduced,(imported,reduced)
    if '--renders' in sys.argv:
        images={f'{name}_{variant}_{shot}.png':(1080,1350) for variant in ('Before','Dusk')
                for shot in ('Body','Detail','Guard' if knight else 'Cleave')}
        if not knight:
            images.update({'DuskSentinels_Scale.png':(1920,1280),'StoneWarden_Dusk_Phase2.png':(1080,1350)})
        for img,dimensions in images.items():
            with (folder/img).open('rb') as f:
                h=f.read(24)
            assert h.startswith(b'\x89PNG') and struct.unpack('>II',h[16:])==dimensions,img
    print(name,'PASS',flush=True)


if __name__=='__main__':
    root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
    if '--warden' not in sys.argv:
        validate('NeutralKnight')
    if '--knight' not in sys.argv:
        validate('StoneWarden')
