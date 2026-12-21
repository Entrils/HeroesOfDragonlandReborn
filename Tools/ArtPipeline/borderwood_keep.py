"""Stonework, copper roofs and heraldry of the Borderwood west gate. Coordinates in metres."""
import math
import random

import bpy
import bmesh
from mathutils import Vector
from borderwood_road_materials import Surface
from borderwood_understory import ivy

TAU = math.tau
sin,cos = math.sin,math.cos


def materials():
    mats = {'Iron':bpy.data.materials['Hammered dark iron'],
            'Gold':bpy.data.materials['Tarnished bronze'],
            'Dark':bpy.data.materials['Oxidised portcullis']}
    stone = next(m for m in bpy.data.materials if m.name.startswith('Limestone  '))
    for name,value in [('Ashlar',(.82,.77,.66)),('Damp',(.49,.53,.48)),
                       ('Dress',(1.37,1.22,1.02)),('Chalk',(1.7,1.57,1.37)),('Grit',(.77,.71,.61))]:
        m = stone.copy()
        m.name = 'Keep  •  '+name
        mix = next(n for n in m.node_tree.nodes if n.type=='MIX_RGB')
        mix.inputs[2].default_value = (*value,1)
        mats[name] = m
    for name,c,r,metal in [('Slate',(.052,.086,.102),.5,.21),('Blue',(.031,.054,.084),.46,.32),
                           ('Verdigris',(.101,.207,.185),.51,.49),('Patina',(.164,.138,.07),.51,.58),
                           ('Brass',(.65,.338,.075),.32,.71),('Pennant',(.017,.095,.173),.82,0),
                           ('Pitch',(.009,.007,.006),.95,0),('Glow',(.71,.198,.016),.48,.21)]:
        s = Surface('Keep  •  '+name,c,r)
        s.set('Metallic',metal)
        if name=='Glow':
            s.set('Emission Color',(1,.282,.041,1))
            s.set('Emission Strength',3.4)
        mats[name] = s.mat
    return mats


class Masonry:
    def __init__(self,mats,seed=537):
        self.mats = mats
        self.names = list(mats)
        self.rng = random.Random(seed)
        self.verts,self.faces,self.slots = [],[],[]

    def draw(self,vertices,faces,material):
        off = len(self.verts)
        self.verts.extend(vertices)
        self.faces.extend(tuple(off+k for k in f) for f in faces)
        self.slots.extend([self.names.index(material)]*len(faces))

    def solid(self,a,b,material):
        n = len(a)
        faces = [tuple(reversed(range(n))),tuple(range(n,2*n))]
        for i in range(n):
            j = (i+1)%n
            faces.append((i,j,n+j,n+i))
        self.draw(a+b,faces,material)

    def slab(self,outline,y,depth,material):
        self.solid([(x,y,z) for x,z in outline],[(x,y+depth,z) for x,z in outline],material)

    def block(self,x,y,z,w,d,h,material):
        self.slab([(x-w/2,z-h/2),(x+w/2,z-h/2),(x+w/2,z+h/2),(x-w/2,z+h/2)],y-d/2,d,material)

    def radial(self,center,a,b,r0,r1,z,h,mat,taper=0):
        x,y = center
        def at(r,t,e):
            return (x+sin(t)*r,y-cos(t)*r,e)
        self.solid([at(r,t,z) for r,t in ((r0,a),(r1,a),(r1,b),(r0,b))],
                   [at(r-taper,t,z+h) for r,t in ((r0,a),(r1,a),(r1,b),(r0,b))],mat)

    def ring(self,c,r,z,h,mat,n=36,thick=.23):
        for i in range(n):
            self.radial(c,TAU*i/n,TAU*(i+1)/n,r-thick,r,z,h,mat)

    def shaft(self,start,end,r1,r2,mat,n=10):
        a,b = Vector(start),Vector(end)
        along = (b-a).normalized()
        u = along.orthogonal().normalized()
        v = along.cross(u)
        circle = [u*cos(i*TAU/n)+v*sin(i*TAU/n) for i in range(n)]
        self.solid([a+x*r1 for x in circle],[b+x*r2 for x in circle],mat)

    def stone(self):
        return self.rng.choice(['Ashlar','Ashlar','Ashlar','Grit','Damp','Dress'])

    def emit(self,collection,name,radius=.014):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts,[],self.faces)
        for material in self.mats.values():
            mesh.materials.append(material)
        mesh.polygons.foreach_set('material_index',self.slots)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj = bpy.data.objects.new(name,mesh)
        collection.objects.link(obj)
        if radius:
            mod = obj.modifiers.new('Worn arrises','BEVEL')
            mod.width = radius
            mod.segments = 2
            mod.use_clamp_overlap = False
            mod.harden_normals = True
        self.verts,self.faces,self.slots = [],[],[]
        return obj


def standard(m,c,z,height,width):
    x,y = c
    m.shaft((x,y,z-.32),(x,y,z+height),.037,.022,'Patina')
    m.shaft((x,y,z+height),(x,y,z+height+.19),.061,.003,'Brass')
    for j in range(7):
        for i in range(30):
            def pos(i,j):
                u,v = i/30,j/7
                return (x+u*width*(1-.28*min(v,1-v)),
                        y+.145*u*sin(10*u+1.6*v)+.14*u,
                        z+height-.095-.31*width*v-.19*u+.069*u*cos(8*u-1.6*v))
            m.draw([pos(i,j),pos(i+1,j),pos(i+1,j+1),pos(i,j+1)],[(0,1,2,3)],
                   'Brass' if j in (0,6) or i in (4,5) else 'Pennant')


def roof(m,c,z,r,h):
    x,y = c
    def radius(t):
        return r*(.047+.953*(1-t)**1.39)
    for k in range(18):
        t = k/18
        low,high = radius(t),radius(t+1/18)
        count = 32 if k<9 else 16
        for j in range(count):
            angle = TAU*(j+.5*(k%2))/count
            outer = low+.032
            m.radial(c,angle,angle+TAU/count,outer-.066,outer,z+t*h,h/18+.014,
                     m.rng.choice(['Blue','Slate','Slate','Slate','Verdigris']),outer-high)
        if k in (0,5,12,16):
            m.ring(c,low+.046,z+t*h,.059,'Patina',32,.082)
    for j in range(8):
        a = TAU*j/8
        def corner(t):
            return x+sin(a)*(radius(t)+.031),y-cos(a)*(radius(t)+.031),z+t*h
        for k in range(9):
            m.shaft(corner(k/9),corner((k+1)/9),.041,.035,'Verdigris',6)
    m.shaft((x,y,z+h-.3),(x,y,z+h+.33),.17,.064,'Brass',12)
    standard(m,c,z+h+.21,1.27,1.86)


def tower(m,col,c,r,rows,cap,ruin=False):
    x,y = c
    n = 24
    step = TAU/n
    level = .37
    # Inset core closes the mortar joints. Arrow loops pass through the outer stone skin.
    top = rows*level
    m.shaft((x,y,-.27),(x,y,top),r-.19,r-.205,'Damp',48)
    windows = (8,rows-6) if rows>=20 else (rows-6,)
    for k in range(-1,rows):
        base = r+max(0,4-k)*.056
        for i in range(n):
            angle = step*(i+(k%2)*.5)
            loop = i%4==0 and any(v<=k<v+3 for v in windows)
            a,b = angle-step/2+.003,angle+step/2-.003
            if loop or i%4==1 and k%2 and any(v<=k<v+3 for v in windows):
                continue
            if i%4==3 and k%2 and any(v<=k<v+3 for v in windows):
                b -= .5*step
            if i%4==2 and k%2 and any(v<=k<v+3 for v in windows):
                a -= 1.5*step
            m.radial(c,a,b,r-.26,base+m.rng.uniform(-.026,.028),k*level,.359,m.stone())
    for k in windows:
        for i in range(0,n,4):
            a = step*i
            for sign in (-1,1):
                edges = sorted([a+.043*sign,a+.5*step*sign])
                m.radial(c,*edges,r-.28,r+.052,level*k,3*level-.01,'Dress')
            m.radial(c,a-.045,a+.045,r-.214,r-.119,level*k,3*level,'Pitch')
            if m.rng.random()<.66:
                m.radial(c,a-.024,a+.024,r-.12,r-.11,level*k+.09,3*level-.24,'Glow')
            for z in (k*level-.116,(k+3)*level):
                m.radial(c,a-.187,a+.187,r-.06,r+.15,z,.116,'Chalk')
    for z,over,h in [(1.26,.105,.15),(2.49,.084,.085),(top-.87,.082,.14),(top-.21,.22,.21),
                     (top,.34,.15),(top+.15,.3,.13)]:
        m.ring(c,r+over,z,h,'Dress',32,.4)
    for i in range(24):
        a = step*i
        m.radial(c,a-.056,a+.056,r-.068,r+.136,top-.69,.31,'Ashlar',-.117)
        m.radial(c,a-.067,a+.067,r-.011,r+.32,top-.38,.18,'Dress')
    for i in range(15):
        a = TAU*i/15
        if ruin and i in (2,3,4,11):
            continue
        h = m.rng.uniform(.28,.65) if ruin and i%3==0 else .77
        m.radial(c,a-.117,a+.117,r-.25,r+.24,top+.28,h,'Ashlar')
        m.radial(c,a-.128,a+.128,r-.27,r+.29,top+.28+h,.108,'Dress')
    m.emit(col,'Watchtower  •  '+str(c),.012)
    if cap:
        roof(m,c,top+.41,r+.035,cap)
        m.emit(col,'Fish-scale slate  •  '+str(c),.003)
    elif ruin:
        standard(m,(x-.61,y-.68),top+.14,2.25,2.18)
        m.emit(col,'West pennant',0)

def gatehouse(m,col):
    # The timber stop and side rebates close the seam against bright sky.
    m.block(0,8.74,2,.81,.21,4.19,'Pitch')
    for sign in (-1,1):
        m.block(sign*3,8.69,1.39,.77,.31,3.04,'Dark')
    spring = 2.45
    def inner(z):
        return math.sqrt(max(0,3.37**2-max(0,z-spring)**2))
    for k in range(20):
        bottom = -.13+k*.37
        top = bottom+.361
        if k>=16:
            for j in range(11):
                m.block((j-5)*.84,8,(bottom+top)/2,.831,1.08,.361,m.stone())
            continue
        for sign in (-1,1):
            l,r = inner(bottom),inner(top)
            div = 2 if k%2 else 3
            if k>11:
                div += 1
            def span(x,i):
                return sign*(x+(4.65-x)*i/div)
            for i in range(div):
                face = [(span(l,i),bottom),(span(l,i+1)-sign*.008,bottom),
                        (span(r,i+1)-sign*.008,top),(span(r,i),top)]
                m.slab(face,7.44+m.rng.uniform(-.021,.021),1.04,m.stone())
    # Three concentric masonry rings, including a projecting keystone.
    def arc(radius,a):
        return radius*cos(a),spring+radius*sin(a)
    for count,r0,r1,y,depth,key in [(33,2.95,3.09,7.22,.47,'Dress'),
                                    (31,3.08,3.49,7.28,.39,'Ashlar'),
                                    (37,3.472,3.595,7.166,.35,'Chalk')]:
        for j in range(count):
            a,b = math.pi*j/count+.0017,math.pi*(j+1)/count-.0017
            center = j==count//2
            outline = [arc(r0,a),arc(r1,a),arc(r1,b),arc(r0,b)]
            m.slab(outline,y-(.06 if center else 0),depth,
                   'Chalk' if center else 'Dress' if j%3==0 else key)
    for sign in (-1,1):
        for j in range(7):
            m.block(3.3*sign,7.418,.129+j*.35,.654,.51,.34,'Dress' if j%2 else 'Ashlar')
        for x,r in ((3.072,.125),(3.618,.139),(3.88,.18)):
            m.shaft((x*sign,7.22,.03),(x*sign,7.22,2.48),r+.034,r,'Dress',12)
        for z,h in ((.22,.44),(.535,.11),(2.28,.086),(2.437,.17)):
            m.block(3.55*sign,7.325,z,1.27,.68,h,'Chalk' if h<.15 else 'Ashlar')
        # Narrow windows in the spandrels, with an inset amber slit and pitched lintel.
        x = sign*3.73
        for j in range(2):
            h = 4.07+j*1.52
            m.block(x,7.36,h,.353,.145,1.015,'Pitch')
            m.block(x,7.27,h,.084,.06,.94,'Glow')
            for side in (-1,1):
                m.block(x+side*.224,7.27,h,.12,.324,1.095,'Dress')
            m.slab([(x-.31,h+.51),(x,h+.91),(x+.31,h+.51)],7.08,.35,'Chalk')
            m.block(x,7.22,h-.553,.72,.44,.121,'Dress')
        for x in (4.22,):
            for j in range(12):
                m.block(x*sign,7.241,.22+j*.541,.57,.72,.526,'Dress' if j%3==0 else 'Ashlar')
    for j in range(20):
        x = (j-9.5)*.44
        m.slab([(x-.124,6.42),(x+.124,6.42),(x+.181,6.9),(x-.181,6.9)],7.10,.48,'Dress')
    for h,w,d in [(6.89,.145,.82),(7.045,.16,.974),(7.212,.17,1.23)]:
        m.block(0,7.59,h,8.96,d,w,'Dress')
    for j in range(-5,6):
        x = j*.819
        m.block(x,7.7,7.64,.49,.79,.702,'Ashlar')
        m.block(x,7.7,8.019,.586,.877,.094,'Chalk')
    m.emit(col,'Gatehouse  •  coursed ashlar and carved voussoirs',.012)

    # The eclipse seal repeats the sky motif in chased bronze over a blue enamel field.
    z = 6.37
    for radius,y,mat in [(1.018,6.91,'Dress'),(.874,6.792,'Patina'),(.796,6.747,'Pennant')]:
        m.shaft((0,y,z),(0,7.38,z),radius,radius,mat,48)
    for i in range(24):
        a = i*TAU/24
        def at(t,r):
            return r*cos(t),z+r*sin(t)
        m.slab([at(a-.079,.427),at(a,.75 if i%2==0 else .581),at(a+.079,.427)],6.683,.079,'Brass')
    m.shaft((0,6.64,z),(0,6.77,z),.394,.409,'Brass',36)
    m.shaft((0,6.613,z+.014),(0,6.66,z+.014),.309,.309,'Blue',36)
    for sign in (-1,1):
        for i in range(4):
            h = 6.63-i*.196
            m.slab([(sign*.9,h-.133),(sign*(2.95-i*.362),h+.085),(sign*(2.32-i*.35),h-.104),
                    (sign*.91,h-.202)],6.99,.53,'Patina')
    m.emit(col,'West gate  •  bronze eclipse seal',.006)


def flags(m,col):
    for sign in (-1,1):
        x = sign*5.68
        m.shaft((x-.72,6.24,5.91),(x+.72,6.24,5.91),.046,.046,'Patina')
        for dx in (-.58,.58):
            m.shaft((x+dx,6.24,5.91),(x+dx,7.27,5.91),.053,.06,'Iron')
        def pos(i,j):
            u = i/24
            # Bend two full rows of gold fabric along the chevron instead
            # of tracing its diagonals with stepped faces.
            hem = 2.44+.56*(1-2*abs(.5-u))+.062*sin(15*u)
            ridge = (.86+abs(u-.5)*1.18)/hem
            if j<=12:
                v = ridge*j/12
            elif j<=14:
                v = ridge+.067*(j-12)/hem
            else:
                v = 1-(1-ridge-.134/hem)*(34-j)/20
            return (x+1.01*(u-.5)+.095*v*sin(5*v),
                    6.236-.061*sin(15*u+3*v)-.118*v-.098*v*sin(v*9+4*u),
                    5.92-v*hem)
        for j in range(34):
            for i in range(24):
                gold = i in (1,22) or j in (1,32) or (j in (12,13) and 4<=i<=19)
                m.draw([pos(i,j),pos(i,j+1),pos(i+1,j+1),pos(i+1,j)],[(0,1,2,3)],
                       'Brass' if gold else 'Pennant')
    m.emit(col,'Gate standards',0)


def rebuild_keep(scene):
    old = bpy.data.collections['02  Western keep']
    for obj in list(old.objects):
        if obj.name.startswith(('SM_FR_Tower','SM_FR_Gate','Trailing ivy','SM_BS_ShatteredStandard')):
            obj.hide_render = True
            obj.hide_viewport = True
    col = bpy.data.collections.new('10  Keep of the eclipse')
    scene.collection.children.link(col)
    m = Masonry(materials())
    # Separate drapes at the tower sides leave the heraldry visible from the path.
    greenery = {k:bpy.data.materials[k] for k in ('Leaves','LeavesLight')}
    greenery['Bark'] = next(mat for mat in bpy.data.materials if mat.name.startswith('Bark  '))
    for i,(x,y,z,drop) in enumerate([(-6.87,6.51,7.53,3.42),(-5.09,6.63,7.49,2.4),
                                    (6.91,6.48,7.14,3.78),(4.59,6.96,6.99,2.14),
                                    (-3.04,7.04,6.97,1.71),(3.36,7.04,6.98,1.31)]):
        mesh = ivy(x,y,z,drop,25+i,greenery)
        obj = bpy.data.objects.new('Curtain ivy',mesh)
        col.objects.link(obj)
    gatehouse(m,col)
    tower(m,col,(-6.15,8.94),2.235,20,None)
    tower(m,col,(6.15,8.94),2.235,19,None,True)
    tower(m,col,(-3.82,18),2.03,30,5.32)
    tower(m,col,(3.82,18),2.04,27,4.23)
    flags(m,col)
    print('Gatehouse and towers',len(col.objects),'modules',flush=True)
