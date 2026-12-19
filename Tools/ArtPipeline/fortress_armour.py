"""Parametric skinned plates, chasing and atlas UVs for the fortress armourers."""
import math
import bpy
import numpy as np

steel,edge,brass,mail,hide,wool,dark,quilt=range(8)

def atlas_material(name, folder, stem):
    material=bpy.data.materials.new(name)
    material.use_nodes=True
    nodes=material.node_tree.nodes
    links=material.node_tree.links
    shader=nodes.get('Principled BSDF')
    def atlas(kind):
        node=nodes.new('ShaderNodeTexImage')
        node.image=bpy.data.images.load(str(folder/f'{stem}_{kind}.png'))
        if kind!='BaseColor':
            node.image.colorspace_settings.name='Non-Color'
        return node
    links.new(atlas('BaseColor').outputs['Color'],shader.inputs['Base Color'])
    normal=nodes.new('ShaderNodeNormalMap')
    links.new(atlas('Normal').outputs['Color'],normal.inputs['Color'])
    links.new(normal.outputs['Normal'],shader.inputs['Normal'])
    mask=atlas('Mask')
    separate=nodes.new('ShaderNodeSeparateColor')
    links.new(mask.outputs['Color'],separate.inputs['Color'])
    links.new(separate.outputs['Red'],shader.inputs['Metallic'])
    rough=nodes.new('ShaderNodeMath'); rough.operation='SUBTRACT'; rough.inputs[0].default_value=1
    links.new(mask.outputs['Alpha'],rough.inputs[1]); links.new(rough.outputs[0],shader.inputs['Roughness'])
    return material


class Skin:
    def __init__(self,near,rig,collection,material,density=1):
        self.rig=rig
        self.collection=collection
        self.material=material
        self.density=density if near else 1
        self.near=near
        self.xyz=[]; self.faces=[]; self.uv=[]; self.weights={}
        self.count=0

    def grid(self,bone,kind,p,u,v,tile=None):
        rows,cols=p.shape[:2]
        indices=np.arange(rows*cols,dtype=np.int32).reshape(rows,cols)
        faces=np.stack([indices[:-1,:-1],indices[:-1,1:],indices[1:,1:],indices[1:,:-1]],axis=-1).reshape(-1,4)
        self.faces.append(faces+self.count)
        self.weights.setdefault(bone,[]).append(range(self.count,self.count+rows*cols))
        self.count+=rows*cols
        self.xyz.append(p.reshape(-1,3))
        if tile is None:
            tile=kind+(8 if kind<8 and len(self.xyz)%2 else 0)
        self.uv.append(np.stack(((tile%4+.016+.968*u)/4,(tile//4+.016+.968*v)/4),axis=-1).reshape(-1,2))

    def shell(self,bone,kind,center,radii,*,axis=0,arc=math.tau,point=0,flutes=0,
              shape=None,detail=1,tilt=0,offset=0):
        """Lathed or open forged shell. Flutes fade into rolled edges and pointed hems."""
        n=max(8,round((110*self.density if self.near else 24)*detail*arc/math.tau))
        m=max(4,round((34*self.density if self.near else 7)*detail))
        u,v=np.meshgrid(np.linspace(0,1,n+1),np.linspace(0,1,m+1))
        a=np.pi/2+(u-.5)*arc+offset
        rx,ry,h=radii
        stations=shape or [.025,.62,.86,.98,1,.95,.79,.53,.025]
        r=np.interp(v,np.linspace(0,1,len(stations)),stations)
        sweep=np.sin(np.pi*v)
        if flutes:
            r+=.068*(.5+.5*np.cos(flutes*a+tilt*v))**6*sweep
        if kind in (steel,edge,brass):
            r+=.026*np.exp(-((v-.12)/.04)**2)+.016*np.exp(-((v-.86)/.045)**2)
            if self.near:
                r+=.0025*np.sin(a*43+v*15)*np.sin(a*17-v*33)*sweep
        x=rx*r*np.cos(a); y=ry*r*np.sin(a)
        z=h*(v-.5)*2-point*np.maximum(0,np.sin(a))**5*(1-v)**2
        if axis:
            x,z=axis*z,-axis*x
        p=np.stack((x,y,z),axis=-1)+center
        self.grid(bone,kind,p,u,v)

    def wire(self,bone,kind,path,radius,segments=12):
        """Sweep a circular section down chased trim, hinges or a chain link."""
        path=np.asarray(path,dtype=float)
        path=path[np.r_[True,np.linalg.norm(np.diff(path,axis=0),axis=1)>1e-8]]
        if len(path)<2:
            return
        tang=np.gradient(path,axis=0); tang/=np.linalg.norm(tang,axis=1)[:,None]
        ref=np.eye(3)[np.argmin(np.max(np.abs(tang),axis=0))]
        a=np.cross(tang,ref); a/=np.maximum(.00001,np.linalg.norm(a,axis=1))[:,None]
        b=np.cross(tang,a)
        u,v=np.meshgrid(np.linspace(0,1,segments+1),np.linspace(0,1,len(path)))
        p=path[:,None,:]+radius*(a[:,None,:]*np.cos(u*math.tau)[:,:,None]+b[:,None,:]*np.sin(u*math.tau)[:,:,None])
        self.grid(bone,kind,p,u,v)

    def plaque(self,bone,kind,outline,peak,trim=None):
        """Chased repousse plate with a ridged crown and a rolled perimeter."""
        rim=np.array(outline,dtype=float)
        rim=np.concatenate([rim,rim[:1]])
        fractions=np.linspace(0,1,7 if self.near else 3,endpoint=False)
        boundary=(rim[:-1,None]+(rim[1:]-rim[:-1])[:,None]*fractions[None,:,None]).reshape(-1,3)
        boundary=np.vstack((boundary,boundary[0]))
        u,v=np.meshgrid(np.linspace(0,1,len(boundary)),np.linspace(0,1,12 if self.near else 5))
        p=boundary[None,:,:]*(1-v[:,:,None])+np.array(peak)*v[:,:,None]
        # Front is +Y. Reverse angular winding when mirrored on the other side.
        n=np.cross(p[0,1]-p[0,0],p[1,0]-p[0,0])
        if n[1]<0:
            p=p[:,::-1]
        self.grid(bone,kind,p,u,v)
        if trim:
            self.wire(bone,trim[0],boundary,trim[1],8)

    def finish(self,name):
        mesh=bpy.data.meshes.new(name)
        xyz=np.concatenate(self.xyz).astype('f')
        if not np.isfinite(xyz).all():
            raise ValueError(f"{name} contains a non-finite vertex")
        faces=np.concatenate(self.faces)
        mesh.vertices.add(len(xyz)); mesh.vertices.foreach_set('co',xyz.ravel())
        mesh.loops.add(faces.size); mesh.loops.foreach_set('vertex_index',faces.ravel())
        mesh.polygons.add(len(faces)); mesh.polygons.foreach_set('loop_start',np.arange(0,faces.size,4,dtype='i'))
        mesh.polygons.foreach_set('use_smooth',np.ones(len(faces),dtype=bool))
        mesh.update(calc_edges=True)
        uv=mesh.uv_layers.new()
        uv.data.foreach_set('uv',np.concatenate(self.uv)[faces].astype('f').ravel())
        obj=bpy.data.objects.new(name,mesh); self.collection.objects.link(obj)
        mesh.materials.append(self.material); obj.parent=self.rig
        for bone,ranges in self.weights.items():
            group=obj.vertex_groups.new(name=bone)
            for span in ranges:
                group.add(list(span),1,'REPLACE')
        skin=obj.modifiers.new('Plate articulations','ARMATURE'); skin.object=self.rig
        print(name,len(faces)*2,'triangles',flush=True)
        return len(faces)*2
