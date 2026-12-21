"""Small skinned geometry primitives for Dusk armour and carved stone. Metres, facing +Y."""
from math import sin,cos,tau,pi
from collections import defaultdict
import bpy
import numpy as np
from mathutils import Vector
from character_art import material

X,Y,Z = Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1))


def finish(name,base,highlight,metal,rough,scale,bump=0,glow=0):
    m=material('Dusk '+name,base,metal,rough,0,0,'')
    nodes,links=m.node_tree.nodes,m.node_tree.links
    bs=nodes.get('Principled BSDF')
    if glow:
        bs.inputs['Emission Color'].default_value=(*highlight,1)
        bs.inputs['Emission Strength'].default_value=glow
        return m
    coord=nodes.new('ShaderNodeTexCoord')
    coord.location=(-960,0)
    def noise(s,y):
        tex=nodes.new('ShaderNodeTexNoise')
        tex.location=(-720,y)
        tex.inputs['Scale'].default_value=s
        tex.inputs['Detail'].default_value=5.5
        tex.inputs['Roughness'].default_value=.68
        links.new(coord.outputs['Object'],tex.inputs['Vector'])
        return tex.outputs['Fac']
    tone=nodes.new('ShaderNodeValToRGB')
    tone.location=(-380,390)
    for t,col,e in zip((.285,.72),(base,highlight),tone.color_ramp.elements):
        e.position=t
        e.color=(*col,1)
    links.new(noise(scale,325),tone.inputs[0])
    links.new(tone.outputs[0],bs.inputs['Base Color'])
    if bump:
        relief=nodes.new('ShaderNodeBump')
        relief.location=(-310,-130)
        relief.inputs['Strength'].default_value=.54
        relief.inputs['Distance'].default_value=bump
        links.new(noise(scale*12,-80),relief.inputs['Height'])
        links.new(relief.outputs[0],bs.inputs['Normal'])
    return m


class Forge:
    def __init__(self,skin):
        self.skin=skin
        self.v=[]
        self.faces=[]
        self.indices=[]
        self.smooth=[]
        self.materials=[]
        self.groups=defaultdict(list)

    def grid(self,bone,mat,rows,wrap=False,smooth=True,seal=False):
        start=len(self.v)
        n=len(rows[0])
        assert all(len(row)==n for row in rows)
        self.v.extend(tuple(p) for row in rows for p in row)
        self.groups[bone].extend(range(start,len(self.v)))
        if mat not in self.materials:
            self.materials.append(mat)
        index=self.materials.index(mat)
        for k in range(len(rows)-1):
            o=start+k*n
            for j in range(n if wrap else n-1):
                a,b=o+j,o+(j+1)%n
                self.faces.append((a,b,b+n,a+n))
        size=len(self.faces)-len(self.indices)
        self.indices.extend([index]*size)
        self.smooth.extend([smooth]*size)
        if seal:
            self.faces.extend([tuple(reversed(range(start,start+n))),tuple(range(len(self.v)-n,len(self.v)))])
            self.indices.extend([index]*2)
            self.smooth.extend([False]*2)

    def tube(self,bone,mat,points,r,n=9,tip=1):
        p=[Vector(x) for x in points]
        rows=[]
        normal=None
        for i,c in enumerate(p):
            t=i/(len(p)-1)
            axis=(p[min(i+1,len(p)-1)]-p[max(0,i-1)]).normalized()
            if normal is None or abs(normal.dot(axis))>.999:
                normal=axis.orthogonal().normalized()
            bit=axis.cross(normal).normalized()
            normal=bit.cross(axis).normalized()
            radius=r[i] if isinstance(r,list) else r*(1-t+tip*t)
            rows.append([c+radius*(normal*cos(tau*j/n)+bit*sin(tau*j/n)) for j in range(n)])
        self.grid(bone,mat,rows,True)

    def bead(self,bone,mat,c,r,n=12):
        if isinstance(r,(int,float)):
            r=(r,r,r)
        x,y,z=c
        rows=[]
        for i in range(n//2+1):
            a=pi*(i/(n//2)-.5)*.995
            rows.append([(x+r[0]*cos(a)*cos(tau*j/n),y+r[1]*cos(a)*sin(tau*j/n),z+r[2]*sin(a))
                         for j in range(n)])
        self.grid(bone,mat,rows,True)

    def link(self,bone,mat,c,u,v,r,n=18,sides=7):
        self.tube(bone,mat,[Vector(c)+Vector(u)*cos(tau*i/n)+Vector(v)*sin(tau*i/n)
                            for i in range(n+1)],r,sides)

    def plate(self,bone,mat,poly,d,bevel=.07,relief=0):
        # A narrow bevel, then a pitched face meeting at the boss.
        p=list(map(Vector,poly))
        center=sum(p,Vector())/len(p)
        d=Vector(d)
        rows=[[center+(v-center)*f+d*t for v in p] for f,t in
              ((1-bevel,0),(1,.19),(1,.76),(1-bevel,1),(.025,1+relief))]
        self.grid(bone,mat,rows,True,False,True)

    def build(self,name,sub=0,rock=False):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.v,[],self.faces)
        mesh.update()
        for m in self.materials:
            mesh.materials.append(m)
        mesh.polygons.foreach_set('material_index',np.array(self.indices,np.int32))
        mesh.polygons.foreach_set('use_smooth',np.array(self.smooth,bool))
        # Tiled UVs for detail materials. Each polygon uses its dominant plane.
        uv=mesh.uv_layers.new(name='UV0')
        norm=np.empty(len(self.faces)*3,np.float32)
        mesh.polygons.foreach_get('normal',norm)
        proj=np.abs(norm.reshape(-1,3)).argmax(1)
        idx=np.empty(len(mesh.loops),np.int32)
        mesh.loops.foreach_get('vertex_index',idx)
        pts=np.asarray(self.v,np.float32)[idx]
        axis=np.repeat(proj,[len(f) for f in self.faces])
        coords=np.take_along_axis(pts,(axis[:,None]+[1,2])%3,axis=1)
        uv.data.foreach_set('uv',np.ascontiguousarray(coords).ravel())
        obj=bpy.data.objects.new(name,mesh)
        bpy.data.collections['EXPORT'].objects.link(obj)
        obj.parent=self.skin.parent
        for bone,indices in self.groups.items():
            assert bone in obj.parent.data.bones,bone
            obj.vertex_groups.new(name=bone).add(indices,1,'REPLACE')
        if sub:
            mod=obj.modifiers.new('Carved relief','SUBSURF')
            mod.subdivision_type='SIMPLE'
            mod.levels=mod.render_levels=sub
            mod.uv_smooth='NONE'
        if rock:
            tex=bpy.data.textures.new('Basalt fracture',type='CLOUDS')
            tex.noise_scale=.073
            tex.noise_depth=2
            mod=obj.modifiers.new('Chipped stone','DISPLACE')
            mod.texture=tex
            mod.strength=.024
        tri=obj.modifiers.new('Triangulate cap faces','TRIANGULATE')
        tri.min_vertices=5
        obj.modifiers.new('Bound to skeleton','ARMATURE').object=obj.parent
        return obj
