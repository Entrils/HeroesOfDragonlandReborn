"""Anatomical details applied in the animal's rest pose."""
import math
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from character_art import material
from dusk_beast_coat import data,store


def dentition(mesh):
    ivory = next(i for i,m in enumerate(mesh.materials) if m.name.endswith(('_Ivory','_Teeth')))
    mat = mesh.materials[ivory]
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = mat.diffuse_color = (.326,.224,.128,1)
    for link in list(bsdf.inputs['Base Color'].links):
        mat.node_tree.links.remove(link)
    nose = next(m for m in mesh.materials if m.name.endswith('_Nose'))
    bump = nose.node_tree.nodes.get('Bump')
    bump.inputs['Distance'].default_value = .00135
    bump.inputs['Strength'].default_value = .74

    adjacent = {}
    for poly in mesh.polygons:
        if poly.material_index == ivory:
            for v in poly.vertices:
                adjacent.setdefault(v,set()).update(poly.vertices)
    coords = data(mesh.vertices,'co',3)
    count = 0
    while adjacent:
        island = set()
        queue = {next(iter(adjacent))}
        while queue:
            i = queue.pop()
            island.add(i)
            queue.update(adjacent.pop(i)-island)
        if len(island)!=84:
            continue
        ids = sorted(island)
        p = coords[ids]
        # Locate the broad root by girth, independent of vertex ordering.
        high,low = p[:,2].max(),p[:,2].min()
        upper = np.ptp(p[p[:,2]>high-.005,0])>np.ptp(p[p[:,2]<low+.005,0])
        base = high if upper else low
        root = p[np.abs(p[:,2]-base)<.005].mean(0)
        coords[ids] = root+(p-root)*(1.26,1.19,1.23 if upper else 1.14)
        count += 1
    assert count==4,count
    store(mesh.vertices,'co',coords)
    mesh.update()


def details(skin,wolf,collection):
    mesh = skin.data
    dentition(mesh)
    mesh.calc_loop_triangles()
    faces = [t.vertices[:] for t in mesh.loop_triangles if t.material_index==0]
    tree = BVHTree.FromPolygons(data(mesh.vertices,'co',3).tolist(),faces,all_triangles=True)
    rng = np.random.default_rng(411)
    verts,polys,slots = [],[],[]

    def bridge(rings,slot,wrap=False):
        first = len(verts)
        n = len(rings[0])
        for ring in rings:
            verts.extend(ring)
        for i in range(len(rings)-1):
            for j in range(n if wrap else n-1):
                k = first+i*n
                a,b = k+j,k+(j+1)%n
                polys.append((a,b,b+n,a+n))
                slots.append(slot)

    # Whiskers bend out of the muzzle, with shorter dark bristles between them.
    for sign in (-1,1):
        for i in range(24):
            y = (.983 if wolf else 1.137)+(.012 if wolf else .018)*(i%6)+rng.uniform(-.003,.003)
            z = (.941 if wolf else 1.057)+(.006 if wolf else .009)*(i//6)-.0018*(i%6)
            p,_,_,_ = tree.ray_cast((sign*.41,y,z),(-sign,0,0))
            if p is None:
                continue
            length = rng.uniform(.048,.107)*(1 if wolf else 1.22)
            tangent = Vector((sign,rng.uniform(-.45,.64),rng.uniform(-.36,.40)))
            axis = tangent.cross(Vector((0,0,1))).normalized()
            up = tangent.normalized().cross(axis)
            rings = []
            for t in np.linspace(-.08,1,10).tolist():
                center = p+length*(t*tangent+Vector((0,-.17,-.28))*t*t)
                r = (.00052 if wolf else .00066)*(1.02-t)
                rings.append([center+r*(math.cos(a)*axis+math.sin(a)*up) for a in np.arange(6)*math.tau/6])
            bridge(rings,i%2,True)

    # Trace the healed skin over the cheek. Break the line at the eyelid.
    for j in range(1 if wolf else 3):
        rings = []
        start,end = (.94,1.115) if wolf else (1.041+.025*j,1.269-.018*j)
        for t in np.linspace(0,1,64):
            z = start+(end-start)*t
            y = (.88-.55*(z-1.028)-.003*math.sin(z*115) if wolf else
                 .89+.033*j+.54*(z-1.139)-.004*math.cos(74*z+j))
            width = (.0046 if wolf else .0074)*(.08+math.sin(t*math.pi)**.64)*rng.uniform(.76,1.22)
            ring = []
            for u in (-1,-.54,0,.54,1):
                p,_,_,_ = tree.ray_cast((.48,y+width*u,z),(-1,0,0))
                if p is None or p.x<(.075 if wolf else .151) or (wolf and abs(z-1.025)<.015):
                    break
                p.x += (.001 if u==0 else .0027 if abs(u)<1 else -.001)
                ring.append(p)
            if len(ring)==5:
                rings.append(ring)
            else:
                if len(rings)>1:
                    bridge(rings,2)
                rings = []
        if len(rings)>1:
            bridge(rings,2)
    detail = bpy.data.meshes.new('Dusk_FacialDetail')
    detail.from_pydata(verts,[],polys)
    detail.materials.append(material('Dark vibrissae',(.032,.023,.019),0,.41,0,0,''))
    detail.materials.append(material('Silver vibrissae',(.168,.143,.111),0,.51,0,0,''))
    detail.materials.append(material('Healed scar',(.135,.057,.044),0,.56,410,.00028,'leather'))
    uv = detail.uv_layers.new(name='UV0')
    for poly,slot in zip(detail.polygons,slots):
        poly.material_index = slot
        poly.use_smooth = True
        for loop,co in zip(poly.loop_indices,((0,0),(1,0),(1,1),(0,1))):
            uv.data[loop].uv = co
    detail.update()
    obj = bpy.data.objects.new(detail.name,detail)
    collection.objects.link(obj)
    obj.parent = skin.parent
    obj.vertex_groups.new(name='Head').add(list(range(len(verts))),1,'REPLACE')
    obj.modifiers.new('Follow head','ARMATURE').object = obj.parent
