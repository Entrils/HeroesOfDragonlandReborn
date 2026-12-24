"""Generate self-contained, offline WebGL reviews using the scout viewer."""
import base64,gzip,json
from pathlib import Path
import numpy as np
from mathutils import Vector as V

def colour(name,bone,v):
    if 'Wolf' in name or 'Bear' in name:
        shade=(.56,.54,.51) if 'Wolf' in name else (.46,.30,.195)
        if 'Ear' in bone or 'Toe' in bone: return tuple(x*.66 for x in shade)
        return shade
    if 'Warden' in name: return (.46,.50,.53)
    if 'King' in name and bone=='Head': return (.82,.59,.296)
    if bone in ('Chest','Spine','Hips'):
        if 'TeamB' in name: return (.54,.19,.16)
        if 'TeamA' in name: return (.19,.345,.58)
        if 'Mage' in name: return (.31,.24,.53)
        if 'Archer' in name: return (.26,.395,.305)
        return (.36,.29,.26)
    if 'Foot' in bone or 'Toe' in bone: return (.245,.18,.135)
    if 'Hand' in bone and ('Mage' in name or 'Archer' in name): return (.55,.32,.16)
    return (.53,.59,.64)

def encode(data,dtype):
    return base64.b64encode(np.asarray(data,dtype=dtype).tobytes()).decode()

class Review:
    def __init__(self,rig,objects,name):
        self.name=name
        bones=rig.data.bones
        self.n=len(bones)
        index={b.name:i for i,b in enumerate(bones)}
        # Field geometry on fortress assets. Dusk variants keep the base skin first.
        models=[o for o in objects if o.type=='MESH']
        obj=next((o for o in models if 'Field' in o.name),models[0])
        mesh=obj.data
        verts=[]
        for v in mesh.vertices:
            pairs=sorted([(g.weight,index[obj.vertex_groups[g.group].name]) for g in v.groups
                          if g.weight>0 and obj.vertex_groups[g.group].name in index],reverse=True)[:4]
            weight=sum(w for w,i in pairs)
            assert weight>0,(name,v.index)
            rgb=colour(name,bones[pairs[0][1]].name,v)
            pairs+=[(0,0)]*(4-len(pairs))
            verts.append((*v.co,*v.normal,*rgb,*(i for w,i in pairs),*(w/weight for w,i in pairs)))
        self.v=np.asarray(verts,dtype=np.float32)
        self.faces=[i for face in mesh.loop_triangles for i in face.vertices]
        self.coords=np.column_stack((self.v[:,:3],np.ones(len(verts),dtype=np.float32)))
        self.groups=[]
        for j in range(4):
            keep=self.v[:,13+j]>0
            self.groups.append((keep,self.v[keep,9+j].astype(int),self.coords[keep]*self.v[keep,13+j,None]))
        self.clips=[]
        self.poses=[]
        self.extent=rig.data.bones['Head'].head_local.z
        self.animal='Pelvis' in bones
        self.morph=None
        if mesh.shape_keys and 'BowDraw' in mesh.shape_keys.key_blocks:
            self.morph=np.array([v.co[:] for v in mesh.shape_keys.key_blocks['BowDraw'].data])-self.v[:,:3]

    def add(self,clip,poses,loop):
        ms=np.array([p.matrices() for p in poses],dtype=np.float32)
        lows=[]
        for m in ms:
            height=np.zeros(len(self.v),dtype=np.float32)
            for keep,ids,weighted in self.groups:
                if len(ids):
                    height[keep]+=np.einsum('ij,ij->i',weighted,m[ids,2,:])
            lows.append(height.min())
        # Smallest smooth vertical correction enveloping the skinned ground samples.
        offsets=np.maximum(.002-np.array(lows),0)
        for k in range(5):
            if loop:
                padded=np.r_[offsets[-2],offsets,offsets[1]]
            else:
                padded=np.pad(offsets,1,mode='edge')
            offsets=np.maximum(offsets,(padded[:-2]+2*padded[1:-1]+padded[2:])*.25)
        print('FLOOR',self.name,clip,round(min(lows),4),round(max(lows),4),flush=True)
        for m,p,offset in zip(ms,poses,offsets):
            p.delta.z+=float(offset)
            m[1:,2,3]+=offset
        assert min(lows+offsets)>.001,clip
        self.clips.append([clip,len(self.poses),len(poses)-1,loop])
        self.poses.extend(ms.transpose(0,1,3,2))

    def write(self,folder):
        from catalogue import LABELS,TITLES
        template=Path(__file__).parents[1].joinpath('scout_review.html').read_text(encoding='utf8')
        template=template.replace('Пограничный разведчик',TITLES[self.name]).replace('Border Scout',self.name)
        template=template.replace('bones[22]',f'bones[{self.n}]').replace('352',str(self.n*16))
        template=template.replace('choose(2);',"""const selection=new URLSearchParams(location.search);
choose(Number(selection.get('clip')??2));
if(selection.has('pose')){pause(true);frame=Math.round(clip[2]*Number(selection.get('pose')))}""")
        template=template.replace('const labels=', 'const labels='+json.dumps([LABELS[c[0]] for c in self.clips])+'; // ')
        template=template.replace('<header>', '<a style="color:#d9b786;text-decoration:none" href="../Preview.html">← Все персонажи</a><header>')
        extent=self.extent
        target=extent*(.60 if self.animal else .61)
        size=extent*(1.71 if self.animal else .81)
        template=template.replace('0.,0.,.94',f'0.,0.,{target:.5f}').replace('zoom=.88',f'zoom={1/size:.6f}')
        template=template.replace('Math.max(.5,zoom','Math.max(.15,zoom')
        if self.animal:
            template=template.replace('yaw=.65','yaw=1.15')
        data=dict(vertices=encode(self.v,'<f4'),faces=encode(self.faces,'<u4'),poses=encode(self.poses,'<f4'),clips=self.clips)
        if self.morph is not None:
            data['morph']=encode(self.morph,'<f4')
            template=template.replace('uniform mat4 bones','layout(location=5) in vec3 morph; uniform float drawAmount; uniform mat4 bones')
            template=template.replace('vec4(position,1.)','vec4(position+morph*drawAmount,1.)')
            template=template.replace('const uniform=n',"""buffer(gl.ARRAY_BUFFER,new Float32Array(bytes(data.morph)));
gl.enableVertexAttribArray(5);gl.vertexAttribPointer(5,3,gl.FLOAT,false,12,0);
const uniform=n""")
            template=template.replace('gl.uniform4f(view',"""gl.uniform1f(uniform('drawAmount'),clip[0]==='Draw'?index/count:0);
 gl.uniform4f(view""")
        packed=base64.b64encode(gzip.compress(json.dumps(data).encode(),compresslevel=3,mtime=0)).decode()
        template=template.replace('const data=/*PACK*/;',"""(async function(){
const raw=new Blob([bytes('"""+packed+"""')]).stream().pipeThrough(new DecompressionStream('gzip'));
const data=await new Response(raw).json();""").replace('</script>',"""})().catch(err=>document.querySelector('#info').textContent=err.message);
</script>""")
        (folder/'Preview.html').write_text(template,encoding='utf8')
