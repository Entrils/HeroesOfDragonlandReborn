"""Small linked botanical meshes. Reuse the forest kit's tapered stems and folded leaf UVs."""
import math
import random

import bpy
from mathutils import Vector
from borderwood_flora import Plant, radial, UP, TURN


def finish(plant, name, mats):
    obj = plant.emit(mats.__getitem__,False)
    data = obj.data
    data.name = name
    # Keep a reusable mesh, without a prototype at the world origin.
    bpy.context.scene.collection.objects.unlink(obj)
    return data


def fern(seed, mats):
    rng = random.Random(seed)
    p = Plant(['Fern','Fern tip'])
    for j in range(10):
        d = radial(j*TURN+rng.uniform(-.17,.17))
        side = UP.cross(d)
        h = rng.uniform(.26,.41)
        reach = rng.uniform(.32,.54)
        if j>6:
            h,reach = h*1.35,reach*.59
        def at(t):
            return d*reach*(t**1.27)+UP*(h*math.sin(2.26*t)-.022)+side*(.028*t*t)
        p.branch([at(i/12) for i in range(13)],[.0042-.0036*i/12 for i in range(13)],4,'Fern')
        for k in range(14):
            t = .16+k*.057
            length = .106*math.sin(math.pi*t)**.66*(1-.45*t)
            for sign in (-1,1):
                u = t+sign*.007
                axis = (sign*side*.94+d*(.35+.46*t)+UP*(.36-.61*t)).normalized()
                p.blade(at(u),axis*length,length*.148,'Fern tip' if k>=11 or j==8 else 'Fern',
                        True,sign*rng.uniform(-.2,.35))
        p.blade(at(.94),at(1)-at(.94),.009,'Fern tip',True)
    return finish(p,'Lady fern '+str(seed),mats)


def wildflowers(seed,mats):
    rng = random.Random(seed)
    p = Plant(['Fern','Sedge','Bloom','Ochre'])
    for j in range(8):
        d = radial(j*TURN)
        base = d*rng.uniform(.012,.115)-UP*.026
        top = base+UP*rng.uniform(.21,.46)+d*.073
        p.branch([base,(base+top)*.5-d*.026,top],[.002,.0016,.0008],4,'Sedge')
        for i in range(5):
            p.blade(base.lerp(top,.10+.12*i)-d*(.008+i*.002),radial(i*TURN+j)*.06+UP*.044,.008,'Fern',True)
        for k in range(6):
            p.blade(top,radial(k*math.pi/3+j)*.021+UP*rng.uniform(.003,.013),.0085,'Bloom',True)
        p.blade(top,d*.005+UP*.016,.007,'Ochre',True)
    return finish(p,'Starwort '+str(seed),mats)


def litter(seed,mats):
    p = Plant(['Copper','Ochre','Ash'])
    slot = p.slots[seed%3]
    # Curled leaf with an undulating margin and a raised midrib.
    steps = 20
    def point(t,f):
        width = .032*math.sin(math.pi*t)**.79*(1+.049*math.cos(10*math.pi*t)+.06*math.sin(5*t+seed))
        z = .014*(2*t-1)**2+.004*math.sin(4*t+seed)+.007*f*f+.006*f*math.sin(7*t+seed)
        return Vector((.124*t-.061,width*f+.008*math.sin(3*t+seed),z))
    uv = []
    for j in range(steps+1):
        t = .001+.998*j/steps
        for i in range(5):
            p.points.append(point(t,(i-2)/2))
            uv.append((i/4,t))
            if i and j:
                k = len(p.points)-1
                for a,b,c in [(k-6,k-1,k),(k-6,k,k-5)]:
                    p.tri(a,b,c,slot,[uv[a],uv[b],uv[c]],True)
    p.branch([point(0,0)-Vector((.023,0,.005))]+[point(i/10,0) for i in range(11)],
             [.0008]+[.00081-.000056*i for i in range(11)],4,'Ash')
    for sign in (-1,1):
        for j in range(1,7):
            t = .11*j
            p.branch([point(t,0),point(t+.045,.48*sign),point(t+.112,.97*sign)],
                     [.00036,.00028,.000085],3,'Ash')
    return finish(p,'Fallen beech '+str(seed),mats)


def roots(x,y,radius,ground,mats,rng):
    p = Plant(['Bark'])
    for j in range(8):
        d = radial(TURN*j+.26)
        aside = UP.cross(d)
        length = rng.uniform(.9,1.66)*radius
        width = rng.uniform(.072,.144)*radius
        points = []
        for k in range(16):
            t = k/15
            pos = Vector((x,y,0))+d*(.18*radius+length*t)+aside*(math.sin(11*t+j)*.14*t)
            pos.z = ground(pos.x,pos.y)+width*(2.2*(1-t)**10+.23*math.sin(10*t)-.24*t)
            points.append(pos)
        p.branch(points,[width*(1.025-k/15)**1.17 for k in range(16)],10,'Bark',.11)
    return finish(p,'Exposed buttress roots',mats)

def ivy(x,y,z,length,seed,mats):
    p = Plant(['Bark','Leaves','LeavesLight'])
    rng = random.Random(seed)
    for j in range(13):
        top = Vector((x+rng.uniform(-.48,.48),y+rng.uniform(-.025,.025),z+rng.uniform(-.12,.12)))
        span = length*rng.uniform(.25,1)
        path = [top+Vector((.12*math.sin(7*t+j),-.055*math.sin(t*4),-span*t)) for t in (k/14 for k in range(15))]
        p.branch(path,[.015-.0009*k for k in range(15)],4,'Bark')
        for k,pos in enumerate(path):
            width = (.061-.0026*k)*rng.uniform(.61,1.31)
            axis = Vector((width*(1 if k%2 else -1),-width*.72,-width*1.52))
            p.blade(pos,axis,width,'LeavesLight' if j%4==0 else 'Leaves',True,rng.uniform(-.5,.5))
    return finish(p,'Trailing ivy',mats)

def oat_grass(seed,mats):
    rng = random.Random(seed)
    p = Plant(['Sedge','Straw','Ochre'])
    for j in range(34):
        d = radial(TURN*j)
        root = d*rng.uniform(.02,.14)-UP*.018
        lean = d*rng.uniform(.03,.24)+Vector((.058,.01,0))
        length = rng.uniform(.14,.37)
        if j%7:
            p.blade(root,lean+UP*length,.006,'Sedge',True,rng.uniform(-.6,.6))
            continue
        tip = root+lean+UP*(length+.16)
        p.branch([root,root.lerp(tip,.63)-lean*.28,tip],[.0016,.0012,.00052],3,'Straw')
        for k in range(9):
            axis = radial(k*TURN)*.013+UP*.025+lean*.072
            p.blade(tip-(tip-root)*(.024*k),axis,.0045,'Straw',False)
    return finish(p,'Oat grass '+str(seed),mats)
