"""Round-trip the animation-only FBXs in Blender against the source armature."""
import sys
from pathlib import Path
import bpy
from mathutils import Matrix

sys.path.insert(0,str(Path(__file__).parent))
from border_scout_motion import OUT, FRAMES, FPS, LOOPS, GAIT, solve

rig=bpy.data.objects['SK_PrototypeHumanoid']
scene=bpy.context.scene
scene.render.fps=FPS
scene.render.fps_base=1
rig.animation_data_clear()
for o in bpy.data.objects:
    if o.type=='MESH':
        o.hide_viewport=True

def matrices(name,t):
    hip,local=solve(name,t,rig)
    world={}
    for b in rig.data.bones:
        transform=b.matrix_local.copy()
        if b.parent:
            transform=world[b.parent.name] @ b.parent.matrix_local.inverted() @ transform
        if b.name=='Hips':
            transform.translation=hip
        world[b.name]=transform @ local[b.name].to_matrix().to_4x4()
    return world

total=0
for name,count in FRAMES.items():
    path=OUT/'FBX'/('AN_BorderScout60_'+name+'.fbx')
    bpy.ops.import_scene.fbx(filepath=str(path),anim_offset=0)
    copy,=[o for o in bpy.context.selected_objects if o.type=='ARMATURE']
    assert set(copy.data.bones.keys())==set(rig.data.bones.keys())
    action=copy.animation_data.action
    start,end=action.frame_range
    assert abs(end-start-count)<.01,(name,start,end)
    peak=0
    for i in range(count+1):
        scene.frame_set(round(start)+i)
        expected=matrices(name,i/count)
        pose={b.name:copy.matrix_world@b.matrix for b in copy.pose.bones}
        if i==0:
            initial=pose
        if i==count and name in LOOPS:
            assert all((pose[b].translation-initial[b].translation).length<.0001 for b in pose)
        if name in GAIT:
            assert pose['RightFoot'].translation.x-pose['LeftFoot'].translation.x>.13
        if name=='Dodge':
            # The body turns over while the motor owns all root displacement.
            assert (pose['Root'].translation-initial['Root'].translation).length<.0001
            if i==16:
                assert pose['Head'].translation.z<pose['Hips'].translation.z-.2
                assert min(pose[side+'Foot'].translation.z for side in ('Left','Right'))>pose['Hips'].translation.z+.25
            if i==count:
                assert all((pose[b].translation-initial[b].translation).length<.0001 for b in pose)
        for b in expected:
            difference=pose[b]-expected[b]
            peak=max(peak,max(abs(x) for row in difference for x in row))
        total+=1
    print(name,start,end,peak,flush=True)
    assert peak<.0005,(name,peak)
    bpy.data.objects.remove(copy,do_unlink=True)
print('Verified',total,'samples across',len(FRAMES),'clips')
