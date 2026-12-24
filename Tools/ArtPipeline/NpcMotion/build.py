"""Blender 5.3 headless authoring and export, without changing source files."""
import sys
import json
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector as V, Matrix
HERE=Path(__file__).resolve().parent
sys.path[:0]=[str(HERE),str(HERE.parent)]
import beasts,fighters
from export_fbx import export_collection

ROOT=HERE.parents[2]
OUT=ROOT/'ArtSource/Animations/Npc60'
SOURCES={p.stem[3:]:p for p in (ROOT/'ArtSource').rglob('SK*.blend')}
VARIANTS=['TimberWolf_DuskLarge','BrownBear_DuskLarge','NeutralKnight_Dusk','StoneWarden_Dusk']
KINDS=['TimberWolf','BrownBear',*fighters.STYLE,*VARIANTS]
LOOP={'Idle','Walk','Run','Trot','Gallop','Charge','Brace'}

def open_model(name):
    bpy.ops.wm.open_mainfile(filepath=str(SOURCES[name]),load_ui=False)
    scene=bpy.context.scene
    scene.render.fps=60
    scene.render.fps_base=1
    objects=list(bpy.data.collections['EXPORT'].all_objects)
    rig,=[o for o in objects if o.type=='ARMATURE']
    rig.animation_data_clear()
    rig.animation_data_create()
    for b in rig.pose.bones:
        b.rotation_mode='QUATERNION'
        b.matrix_basis=Matrix.Identity(4)
    for o in objects:
        if o.type=='MESH':
            o.hide_viewport=True
    return rig,objects

def library(kind):
    if kind in ('TimberWolf','BrownBear'):
        return beasts,kind=='TimberWolf'
    return fighters,kind

def action(rig,name,poses):
    tracks={}
    for b in rig.pose.bones:
        qs=[f[b.name] for f in poses]
        for j in range(1,len(qs)):
            qs[j].make_compatible(qs[j-1])
        tracks[b.path_from_id('rotation_quaternion')]=qs
    pivot=rig.data.bones['Hips' if 'Hips' in rig.data.bones else 'Pelvis']
    loc=[pivot.matrix_local.to_quaternion().inverted()@p['delta'] for p in poses]
    tracks[rig.pose.bones[pivot.name].path_from_id('location')]=loc
    a=bpy.data.actions.new(name)
    a.use_fake_user=True
    slot=a.slots.new('OBJECT',rig.name)
    bag=a.layers.new('Motion').strips.new(type='KEYFRAME').channelbag(slot,ensure=True)
    for path,track in tracks.items():
        for axis in range(len(track[0])):
            fc=bag.fcurves.new(data_path=path,index=axis)
            fc.keyframe_points.add(len(track))
            fc.keyframe_points.foreach_set('co',[v for i,value in enumerate(track) for v in (i+1,value[axis])])
            for point in fc.keyframe_points:
                point.interpolation='LINEAR'
            fc.update()
    return a

def sample(rig,kind,clip,count):
    module,key=library(kind)
    poses=[module.pose(rig,key,clip,i/count) for i in range(count+1)]
    # Resolve axial ambiguity near full adduction by carrying twist along the
    # actual bone path. Distribute residual twist to preserve the end pose.
    if module is fighters:
        for side in ('Left','Right'):
            for segment in ('UpperArm','LowerArm'):
                name=side+segment
                axis=V((1 if side=='Right' else -1,0,0))
                rotations=[p.q[name] for p in poses]
                for i in range(1,len(rotations)):
                    prev=rotations[i-1]
                    rotations[i]=(prev@axis).rotation_difference(rotations[i]@axis)@prev
                difference=rotations[-1].inverted()@poses[-1].q[name]
                from mathutils import Quaternion
                for i,p in enumerate(poses):
                    p.q[name]=rotations[i]@Quaternion().slerp(difference,i/count)
            if kind.startswith('Fortress') or kind=='StoneWarden' or (side=='Left' and kind not in ('NeutralMage','NeutralArcher')):
                for p in poses:
                    p.q[side+'Hand']=p.q[side+'LowerArm']
    # Small band limit on the quickest direction changes, using spherical
    # interpolation on orientation deltas, preserving locks and cycle seams.
    for bone in poses[0].q:
        if bone in ('Root','Hips','Pelvis') or 'Foot' in bone or 'Toe' in bone:
            continue
        rotations=[p.q[bone] for p in poses]
        for _ in range(4 if clip not in LOOP else 2):
            def filtered(i):
                if clip not in LOOP and i in (0,count):
                    return rotations[i]
                mid=rotations[(i-1)%count].slerp(rotations[i+1 if i<count else 1],.5)
                return rotations[i].slerp(mid,.5)
            rotations=[filtered(i) for i in range(count+1)]
        for p,q in zip(poses,rotations):
            p.q[bone]=q.normalized()
    local=[p.local() for p in poses]
    from math import acos,degrees
    peak=max((round(2*degrees(acos(min(1,abs(a[b].dot(c[b]))))),2),b,j+1)
             for j,(a,c) in enumerate(zip(local,local[1:])) for b in a)
    if clip in LOOP:
        assert all(abs(local[0][b].dot(local[-1][b]))>.99999 for b in local[0]),clip
        assert (poses[0].delta-poses[-1].delta).length<.0001
    if peak[0]>18:
        print(kind,clip,peak,flush=True)
    return poses,local

def build(name,check):
    rig,objects=open_model(name)
    kind=name.split('_Dusk')[0]
    module,key=library(kind)
    counts=module.clips(key)
    print('BUILD',name,flush=True)
    if not check:
        from review import Review
        review=Review(rig,objects,name)
        folder=OUT/name
        folder.mkdir(exist_ok=True,parents=True)
        actions=set()
    for clip,count in counts.items():
        poses,local=sample(rig,kind,clip,count)
        if check: continue
        review.add(clip,poses,clip in LOOP)
        for f,p in zip(local,poses):
            f['delta']=p.delta
        anim=action(rig,'AN_'+name+'60_'+clip,local)
        actions.add(anim)
        rig.animation_data.action=anim
        rig.animation_data.action_slot=anim.slots[0]
        scene=bpy.context.scene
        scene.frame_start=1
        scene.frame_end=count+1
        scene.frame_set(1)
        export_collection(folder/'FBX'/(anim.name+'.fbx'),animation_only=True,bake_animation=True)
    if not check:
        bpy.data.libraries.write(str(folder/(name+'60.blend')),actions,fake_user=True,compress=True)
        review.write(folder)

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    names=[arg for arg in args if arg in KINDS]
    for name in names or KINDS:
        build(name,'check' in args)
