"""Package the review mesh and baked actions for local WebGL playback."""
import base64
import json
from pathlib import Path
import sys
import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).parent))
from border_scout_motion import OUT, FRAMES, LOOPS

def encode(values,dtype):
    return base64.b64encode(np.asarray(values,dtype=dtype).tobytes()).decode()

def colour(n):
    if n=='Body': return (.75,.52,.36)
    if n.startswith('Eyes'): return (.18,.14,.12)
    if n.startswith('Champion'): return (.46,.56,.63)
    if 'Buckle' in n or 'Eyelets' in n: return (.84,.61,.29)
    if n.startswith('Jerkin'): return (.49,.245,.14)
    if n.startswith('Shirt'): return (.71,.665,.56)
    if n.startswith('Breeches'): return (.265,.27,.325)
    return (.215,.145,.12)

r=bpy.data.objects['SK_PrototypeHumanoid']
r.animation_data_clear()
track=r.animation_data_create()
bones=list(r.data.bones)
indices={b.name:i for i,b in enumerate(bones)}
vertices=[]
triangles=[]
for obj in list(bpy.data.collections['EXPORT'].all_objects):
    if obj.type!='MESH': continue
    # Apply the source coverage masks before skinning, so bare feet and
    # covered limbs do not render through boots and clothing.
    if obj.name=='Body':
        for modifier in obj.modifiers:
            if modifier.type=='ARMATURE':
                modifier.show_viewport=False
        mesh=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    else:
        mesh=obj.data
    if obj.name.startswith(('Groom_Contour','Groom_Face','Brows_','Eyes_')): continue
    colour_rgb=colour(obj.name)
    offset=len(vertices)
    for v in mesh.vertices:
        pairs=sorted(((g.weight,indices[obj.vertex_groups[g.group].name]) for g in v.groups
                      if g.weight>0 and obj.vertex_groups[g.group].name in indices),
                     reverse=True)[:4]
        weight=sum(w for w,i in pairs)
        assert weight>0,obj.name
        pairs+=[(0,0)]*(4-len(pairs))
        vertices.append((*v.co,*v.normal,*colour_rgb,*(i for w,i in pairs),*(w/weight for w,i in pairs)))
    for face in mesh.loop_triangles:
        triangles.extend(offset+i for i in face.vertices)
    obj.hide_viewport=True
with bpy.data.libraries.load(str(OUT/'BorderScout60.blend')) as (src,dst):
    dst.actions=src.actions
poses=[]
clips=[]
verts=np.asarray(vertices)
coord=np.column_stack((verts[:,:3],np.ones(len(verts))))
for name,count in FRAMES.items():
    action=next(a for a in dst.actions if a.name=='AN_BorderScout60_'+name)
    track.action=action
    track.action_slot=action.slots[0]
    clips.append([name,len(poses),count,name in LOOPS])
    minimum=1
    for frame in range(1,count+2):
        bpy.context.scene.frame_set(frame)
        m=np.asarray([r.pose.bones[b.name].matrix@b.matrix_local.inverted() for b in bones])
        poses.append(m.transpose(0,2,1))
        heights=sum(np.einsum('ij,ij->i',coord,m[verts[:,9+i].astype(int),2,:])*verts[:,13+i] for i in range(4))
        minimum=min(heights.min(),minimum)
        if name=='Dodge':
            head=heights[verts[:,9]==indices['Head']].min()
            assert head>.05 and heights.min()<.035,(name,frame,head,heights.min())
    print(name,'floor',round(minimum,4))
    assert minimum>=0,(name,minimum)
data=dict(vertices=encode(vertices,'<f4'),faces=encode(triangles,'<u4'),poses=encode(poses,'<f4'),clips=clips)
source=Path(__file__).with_name('scout_review.html').read_text(encoding='utf8')
(OUT/'Preview.html').write_text(source.replace('/*PACK*/',json.dumps(data)),encoding='utf8')
