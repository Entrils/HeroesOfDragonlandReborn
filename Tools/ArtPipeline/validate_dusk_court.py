"""Blender -b -P Tools/ArtPipeline/validate_dusk_court.py -- ROOT [--renders]."""
import sys
import struct
from pathlib import Path
import bpy
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parent))
from create_dusk_court import directory,GUARD,GUARD_VIEWS,ROYAL_VIEWS,selected,court_meshes
from validate_dusk_sentinels import bones,sample,measures

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()


def validate(name):
    folder=directory(root,name)
    out=folder/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(folder/f'SK_{name}.blend'),load_ui=False)
    skin,low=court_meshes(name)
    rig=skin.parent
    topology=bones(rig)
    bind={b.name:np.array(b.matrix_local) for b in rig.data.bones}
    original=len(skin.data.loop_triangles)
    poses=sample(rig,1)
    bpy.ops.wm.open_mainfile(filepath=str(out/f'SK_{name}_Dusk.blend'),load_ui=False)
    skin,low=court_meshes(name)
    rig=skin.parent
    scene=bpy.context.scene
    assert scene.camera and scene.unit_settings.scale_length==1
    assert bones(rig)==topology
    for b in rig.data.bones:
        assert np.allclose(b.matrix_local,bind[b.name])
    for im in bpy.data.images:
        if im.source=='FILE' and im.users and not im.packed_file:
            assert im.filepath.startswith('//') and Path(bpy.path.abspath(im.filepath)).is_file(),im.filepath
    if name==GUARD:
        sword=bpy.data.objects['SM_IronSword']
        assert sword.parent==rig and sword.parent_bone=='RightHand'
        scene.collection.objects.unlink(sword)
        for team in (1,0):
            scene['Team B']=team
            scene.update_tag()
            scene.frame_set(15)
            for mat in (skin.data.materials[0],bpy.data.materials['Dusk Mantle']):
                mix=next(n for n in mat.node_tree.nodes if n.type=='MIX_RGB')
                assert mix.inputs[0].default_value==team
    test=sample(rig,1)
    assert poses.keys()==test.keys()
    for key in poses:
        assert np.allclose(poses[key],test[key],atol=1e-5),key
    low.hide_set(False)
    bpy.context.view_layer.update()
    counts=measures(rig)
    total=sum(n for obj,n in counts.items() if obj!=low.name)
    detail=bpy.data.objects['Dusk court armour']
    detail.modifiers['Carved relief'].show_viewport=False
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get()
    expected={o.name:len(o.evaluated_get(deps).data.loop_triangles) for o in (detail,low)}
    print(name,len(topology),'bones',len(test),'poses',original,'->',total,'field',expected,flush=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/f'SK_{name}_Dusk.fbx'),use_anim=False)
    rig,=[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
    assert bones(rig)==topology
    for b in rig.data.bones:
        assert np.allclose(rig.matrix_world@b.head_local,bind[b.name][:3,3],atol=.0002),b.name
    imported=measures(rig)
    assert imported==expected,(imported,expected)
    if '--renders' in sys.argv:
        for shot,*_ in (GUARD_VIEWS if name==GUARD else ROYAL_VIEWS):
            for stage in ('Before','Dusk'):
                with (out/f'{name}_{stage}_{shot}.png').open('rb') as f:
                    header=f.read(24)
                assert header.startswith(b'\x89PNG') and struct.unpack('>II',header[16:])==(960,1200)
    print(name,'FBX',sum(imported.values()),'PASS',flush=True)


for name in selected():
    validate(name)
