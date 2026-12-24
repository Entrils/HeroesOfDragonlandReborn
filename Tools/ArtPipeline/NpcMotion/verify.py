"""Compare every imported sample to the offline review, independently of authoring."""
import sys,json,base64,gzip,re
from pathlib import Path
import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).parent))
from build import OUT,SOURCES,KINDS,library,LOOP

def rest(name):
    with bpy.data.libraries.load(str(SOURCES[name])) as (src,dst):
        dst.armatures=src.armatures
    arm=next(a for a in dst.armatures if 'Root' in a.bones)
    return {b.name:(b.parent.name if b.parent else '',b.matrix_local.copy()) for b in arm.bones}

def verify(name):
    folder=OUT/name
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.render.fps=60
    scene.render.fps_base=1
    bones=rest(name)
    if name+'_Dusk' in SOURCES and name+'_Dusk' not in KINDS:
        other=rest(name+'_Dusk')
        assert set(bones)==set(other)
        for b,(parent,m) in bones.items():
            assert parent==other[b][0] and np.max(np.abs(np.array(other[b][1])-np.array(m)))<.0001,(name,b)
    page=(folder/'Preview.html').read_text(encoding='utf8')
    data=json.loads(gzip.decompress(base64.b64decode(re.search(r"Blob\(\[bytes\('([^']+)'",page)[1])))
    matrices=np.frombuffer(base64.b64decode(data['poses']),dtype='<f4').reshape(-1,len(bones),4,4).transpose(0,1,3,2)
    assert np.isfinite(matrices).all()
    module,key=library(name.split('_Dusk')[0])
    expected=module.clips(key)
    assert {c[0]:c[2] for c in data['clips']}==expected
    with bpy.data.libraries.load(str(folder/(name+'60.blend'))) as (src,dst):
        assert set(src.actions)=={'AN_'+name+'60_'+clip for clip in expected}
    peak_angle=peak_position=0
    rest_pose=np.array([b[1] for b in bones.values()])
    for clip,offset,count,loop in data['clips']:
        path=folder/'FBX'/('AN_'+name+'60_'+clip+'.fbx')
        bpy.ops.import_scene.fbx(filepath=str(path),anim_offset=0)
        rig,=[obj for obj in bpy.context.selected_objects if obj.type=='ARMATURE']
        # FBX has no Blender connected flag. Its importer auto-connects vertical
        # hips to Root on centred starts, suppressing the keyed hip location.
        if 'Hips' in bones and rig.data.bones['Hips'].use_connect:
            bpy.context.view_layer.objects.active=rig
            bpy.ops.object.mode_set(mode='EDIT')
            rig.data.edit_bones['Hips'].use_connect=False
            bpy.ops.object.mode_set(mode='OBJECT')
        assert set(rig.data.bones.keys())==set(bones)
        start,end=rig.animation_data.action.frame_range
        assert abs(end-start-count)<.01,(name,clip,start,end)
        reference=matrices[offset:offset+count+1]@rest_pose
        if loop:
            assert np.max(np.abs(reference[0]-reference[-1]))<.0002,(name,clip)
        for i in range(count+1):
            scene.frame_set(round(start)+i)
            actual=np.array([rig.matrix_world@rig.pose.bones[b].matrix for b in bones])
            delta=actual-reference[i]
            # Frobenius distance between rotation matrices = 2 sqrt(2) sin(theta/2).
            angle=np.degrees(2*np.arcsin(np.linalg.norm(delta[:,:3,:3],axis=(1,2)).max()/np.sqrt(8)))
            position=np.linalg.norm(delta[:,:3,3],axis=1).max()*1000
            assert angle<.02 and position<.25,(name,clip,i,angle,position)
            peak_angle=max(peak_angle,angle)
            peak_position=max(peak_position,position)
        bpy.data.objects.remove(rig,do_unlink=True)
    print('PASS',name,len(expected),len(matrices),round(peak_angle,4),round(peak_position,4),flush=True)

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    for name in args or KINDS:
        verify(name)
