"""Botanical meshes for the published Ancient Forest prefab slots. Dimensions in metres."""
import math
import random

import bpy
from mathutils import Vector

UP = Vector((0,0,1))
TURN = 2.39996323


def radial(a):
    return Vector((math.cos(a),math.sin(a),0))


class Plant:
    def __init__(self, slots):
        self.slots = slots
        self.points, self.faces, self.uv, self.indices, self.smooth = [], [], [], [], []

    def tri(self, a, b, c, slot, uv, smooth=False):
        self.faces.append((a,b,c))
        self.uv.extend(uv)
        self.indices.append(self.slots.index(slot))
        self.smooth.append(smooth)

    def branch(self, path, radii, sides, slot='Bark', ribs=0):
        # Parallel transport prevents bark seams rotating abruptly at branch elbows.
        start = len(self.points)
        axis = Vector((1,0,0))
        length = 0
        for i,p in enumerate(path):
            tangent = (path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
            axis -= tangent*axis.dot(tangent)
            if axis.length < .01:
                axis = tangent.orthogonal()
            axis.normalize()
            cross = tangent.cross(axis)
            for k in range(sides):
                a = math.tau*k/sides
                w = 1+ribs*(.56*math.cos(7*a+.9*p.z)+.31*math.sin(11*a-1.6*p.z)+.13*math.cos(3*a))
                self.points.append(p+radii[i]*w*(math.cos(a)*axis+math.sin(a)*cross))
            if i:
                v0 = length*.5
                length += (p-path[i-1]).length
                v1 = length*.5
                for k in range(sides):
                    a = start+(i-1)*sides+k
                    b = start+(i-1)*sides+(k+1)%sides
                    u0,u1 = k/sides,(k+1)/sides
                    self.tri(a,b,b+sides,slot,[(u0,v0),(u1,v0),(u1,v1)],True)
                    self.tri(a,b+sides,a+sides,slot,[(u0,v0),(u1,v1),(u0,v1)],True)
        for i in (0,len(path)-1):
            base = start+i*sides
            for k in range(1,sides-1):
                order = (0,k,k+1) if i else (0,k+1,k)
                uv = [(.5+.43*math.cos(j*math.tau/sides),.5+.43*math.sin(j*math.tau/sides)) for j in order]
                self.tri(*(base+j for j in order),slot,uv)

    def blade(self, root, axis, width, slot, detail, roll=0):
        # Fold along a midrib with a drooping tip. Opaque foliage is two-sided in URP.
        lateral = UP.cross(axis).normalized()
        normal = axis.normalized().cross(lateral)
        side = width*(math.cos(roll)*lateral+math.sin(roll)*normal)
        p = len(self.points)
        mid = root+axis*.46+UP*(width*.52)
        tip = root+axis
        if not detail:
            self.points.extend((root,mid-side,tip,mid+side))
            self.tri(p,p+1,p+2,slot,[(.5,0),(0,.48),(.5,1)])
            self.tri(p,p+2,p+3,slot,[(.5,0),(.5,1),(1,.48)])
            return
        self.points.extend((root,root+axis*.30-side*.87,mid+axis*.17-side*.77,
                            tip,mid+axis*.16+side*.84,root+axis*.30+side*.9,mid+UP*(width*.31)))
        uv = [(.5,0),(.05,.3),(.11,.63),(.5,1),(.89,.62),(.95,.3),(.5,.46)]
        for j in range(6):
            k = (j+1)%6
            self.tri(p+j,p+k,p+6,slot,[uv[j],uv[k],uv[6]],True)

    def emit(self, material, tree):
        mesh = bpy.data.meshes.new('Woodland')
        if tree:
            # Compress the outer crown smoothly into the original cover envelope.
            for p in self.points:
                r = math.hypot(p.x,p.y)
                if r > 1.33:
                    factor = (1.33+.36*math.tanh((r-1.33)/.36))/r
                    p.x *= factor
                    p.y *= factor
        mesh.from_pydata(self.points,[],self.faces)
        for name in self.slots:
            mesh.materials.append(material(name))
        mesh.polygons.foreach_set('material_index', self.indices)
        mesh.polygons.foreach_set('use_smooth', self.smooth)
        uv = mesh.uv_layers.new(name='UVMap')
        uv.data.foreach_set('uv',[x for pair in self.uv for x in pair])
        mesh.update()
        obj = bpy.data.objects.new('Woodland',mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def grass(plant, seed, lod, base, slot, radius, count):
    rng = random.Random(seed)
    for i in range(count):
        a = i*TURN+rng.random()*.55
        r = radius*math.sqrt(rng.random())
        root = base+radial(a)*r
        lean = radial(a+rng.uniform(-1.35,1.35))
        side = UP.cross(lean)
        height = rng.uniform(.11,.32)*(1-.39*r/radius)
        width = rng.uniform(.005,.014)*(1,1.48,1.85)[lod]
        if seed%2:
            lean = lean*.68+Vector((.45,.14,0))
        p = len(plant.points)
        segments = (3,2,1)[lod]
        for j in range(segments):
            t = j/segments
            stem = root+UP*(height*t)+lean*(height*t*t*.64)
            edge = (side+.48*t*lean)*width*(1-.69*t)
            plant.points.extend([stem-edge,stem+edge])
            k = p+j*2
            if j:
                plant.tri(k-2,k-1,k+1,slot,[(0,t-.3),(1,t-.3),(1,t)],True)
                plant.tri(k-2,k+1,k,slot,[(0,t-.3),(1,t),(0,t)],True)
        tip = root+UP*height+lean*(height*.71)
        plant.points.append(tip)
        plant.tri(k,k+1,k+2,slot,[(0,t),(1,t),(.5,1)],True)
        if lod == 0 and i%15 == 0:
            stem = root+UP*height*1.35+lean*.045
            plant.branch([root,stem],[.0024,.0014],3,slot)
            for j in range(6):
                plant.blade(stem-UP*(j*.007),radial(j*TURN)*.011+UP*.024,.004,slot,False)


def bush(plant, seed, lod):
    rng = random.Random(seed)
    for i in range((21,14,9)[lod]):
        a = TURN*i+seed
        out = radial(a)
        side = UP.cross(out)
        h = rng.uniform(.34,.66)
        start = out*.025
        knee = out*.21+UP*(h*.62)
        tip = out*(.69-.62*(h-.32))+UP*h
        plant.branch([start,knee,tip],[.015,.009,.002],(5,4,3)[lod],'Heartwood')
        for j in range((8,5,3)[lod]):
            p = knee.lerp(tip,j/(8,5,3)[lod])
            axis = (side*(1 if j%2 else -1)+out*.59+UP*rng.uniform(-.35,.76)).normalized()
            size = (.17 if seed == 1 else .126)*(1,1.3,1.55)[lod]
            plant.blade(p,axis*size,size*(.21 if seed == 1 else .34),
                        'LeavesLight' if (j+i)%4==0 else 'Leaves',lod==0,rng.uniform(-.65,.65))
            if not lod and j%2:
                plant.blade(p,(out*.82+UP*.61)*.128,.032,'Leaves',True,.23)
    if lod < 2:
        grass(plant,seed+65,lod,Vector(), 'Leaves',.52,(90,34)[lod])


def tree(plant, seed, lod, dead):
    height = (6.6 if dead else 5.65)+.16*(seed%2)
    def trunk(z):
        f = z/height
        return Vector((.082*math.sin(2.2*z)*f+(.28 if seed%2 else -.32)*f*f,
                       .106*math.sin(z*1.7+seed)*f,z))
    steps = (23,13,7)[lod]
    levels = [height*(i/steps)**1.37 for i in range(steps+1)]
    plant.branch([trunk(z) for z in levels],
                 [.017+.354*(1-z/height)**.76+.145*math.exp(-3.85*z) for z in levels],
                 (38,19,9)[lod],ribs=.158)
    for i in range((10,7,4)[lod]):
        out = radial(seed+i*TURN)
        side = UP.cross(out)
        heel = .72+.24*math.sin(i*4.3)
        plant.branch([out*.21+UP*heel,out*.36+UP*.35,out*.53+side*.065+UP*.135,
                      out*.74+side*.04+UP*.047,out*(.96+.12*math.cos(i))+side*.15-UP*.023],
                     [.098,.127,.106,.067,.012],(10,6,4)[lod],ribs=.21)
    # The same ten branch origins are retained through the LOD chain.
    for i in range(10):
        rng = random.Random(seed*880+i)
        a = seed*.86+i*TURN
        out = radial(a)
        side = UP.cross(out)
        z = 3.48 + i*.195 + .09*math.sin(i)
        reach = (1.22 if not dead else 1.46) - .055*i
        origin = trunk(z)
        end = origin+out*reach+UP*(.55+rng.random()*.56)
        knee = origin.lerp(end,.48)-UP*.19+side*rng.uniform(-.26,.26)
        elbow = knee.lerp(end,.55)+UP*.12-side*.1
        path = [origin,origin.lerp(knee,.46)+UP*.056,knee,elbow,end]
        widths = [.148-i*.006,.102,.069,.043,.012]
        if lod==0:
            # Round the elbows without moving the branch junctions.
            curve, radii = [path[0]], [widths[0]]
            for j in range(4):
                head,tail = path[j:j+2]
                tangent0 = (tail-path[max(0,j-1)])*.5
                tangent1 = (path[min(4,j+2)]-head)*.5
                curve.extend([head.lerp(tail,.5)+(tangent0-tangent1)*.125,tail])
                radii.extend([(widths[j]+widths[j+1])*.5,widths[j+1]])
            path, widths = curve, radii
        plant.branch(path,widths,(12,7,4)[lod],ribs=.11)
        for j in range((7,5,3)[lod]):
            part,t = (2,j/3) if j<3 else (3,(j-3)/4)
            if lod==0:
                part,t = part*2+int(t*2), (t*2)%1
            start = path[part].lerp(path[part+1],t)
            axis = (side*(1 if j%2 else -1)*.52+out*rng.uniform(-.36,.41)+UP*rng.uniform(.18,.7))
            fork = start+axis*.58+out*.092
            tip = start+axis
            plant.branch([start,fork,tip],[.039,.019,.004],(6,4,3)[lod])
            for k in range((4,3,1)[lod]):
                tw = random.Random(seed*10000+i*500+j*10+k)
                point = fork.lerp(tip,k*.28)
                d = radial(a+k*TURN+j*.52)
                shoot = d*tw.uniform(.19,.41)+UP*tw.uniform(.04,.31)
                if lod<2 or dead:
                    plant.branch([point,point+shoot],[.011,.002],4 if lod==0 else 3)
                else:
                    point, shoot = fork, tip-fork
                if dead:
                    continue
                leaves = (10,7,6)[lod]
                for n in range(leaves):
                    anchor = point+shoot*((n+.25)/leaves)
                    tilt = tw.uniform(-.82,.32)
                    heading = radial(a+k*TURN+j*.52+(.9 if n%2 else -.9)+tw.uniform(-.53,.53))
                    size = tw.uniform(.15,.256)*(1,1.45,2.1)[lod]
                    slot = 'LeavesLight' if lod<2 and tw.random()<.30 else 'Leaves'
                    plant.blade(anchor,(heading+UP*tilt)*size,size*tw.uniform(.19,.32),
                                slot,lod==0,tw.uniform(-1.12,1.12))
    if not dead and lod<2:
        grass(plant,seed+50,lod,Vector((0,0,.009)),'Leaves',1.18,(310,82)[lod])
        for i in range((13,7)[lod]):
            out = radial(i*TURN+seed)
            p = out*(.61+.47*abs(math.sin(i)))
            # Paired leaflets form a low rosette along each buttress root.
            for j in range(9):
                d = radial(j*TURN+i)
                plant.blade(p+UP*.006,d*.22+UP*(.16+.11*math.sin(j)),
                            .042,'LeavesLight' if j%4==0 else 'Leaves',lod==0,j*.22)
            if lod==0:
                # Arching fern fronds with opposite pairs of pinnae.
                base = p+UP*.01
                middle = base+UP*.29+out*.13
                tip = middle+out*.24+UP*.056
                plant.branch([base,middle,tip],[.007,.004,.0015],3,'Leaves')
                for j in range(7):
                    for sign in (-1,1):
                        axis = UP.cross(out)*sign*(.13-.013*j)+out*.073+UP*.019
                        plant.blade(middle.lerp(tip,j/7),axis,.018,'LeavesLight',True,sign*.28)


def skyline(lod, material):
    plant = Plant(['Bark','Leaves'])
    # Keep all seven trunks at every distance, with openings between the windward boughs.
    for i in range(7):
        rng = random.Random(487+i)
        base = Vector(((i-3)*2+rng.uniform(-.3,.3),rng.uniform(-.69,.69),0))
        height = rng.uniform(4.4,6.85)
        tip = base+UP*height+radial(i*TURN)*.26
        plant.branch([base,base.lerp(tip,.51)-radial(i)*.08,tip],
                     [.158,.094,.018],(7,5,3)[lod])
        count = (86,43,23)[lod]
        for j in range(count):
            t = j/count
            a = TURN*j+i
            out = radial(a)
            start = base.lerp(tip,.22+.76*t)
            length = (.15+1.12*(1-t)**.74)*rng.uniform(.72,1.19)
            down = out*length+UP*(.12-.33*length)
            plant.blade(start,down,length*(.33,.51,.73)[lod],'Leaves',lod<2,rng.uniform(-.41,.41))
            if lod==0:
                for sign in (-1,1):
                    lateral = UP.cross(out)*sign
                    for k in range(3):
                        axis = (out*.29+lateral*(.36-.064*k)-UP*.135)*length
                        plant.blade(start+down*(.29+k*.2),axis,length*.12,'Leaves',False,sign*.48)
    return plant.emit(material,False)


def build_plant(kind, lod, material):
    if kind=='DistantTreeline':
        return skyline(lod, material)
    seed = int(kind[-2:])
    woody = 'Tree' in kind
    if woody:
        dead = kind.startswith('Dead')
        slots = ['Bark'] if dead else ['Bark','LeavesLight','Leaves'] if lod<2 else ['Bark','Leaves']
        plant = Plant(slots)
        tree(plant,seed+(2 if dead else 0),lod,dead)
    elif kind.startswith('Bush'):
        plant = Plant(['LeavesLight','Leaves','Heartwood'])
        bush(plant,seed,lod)
    else:
        plant = Plant(['Moss'])
        grass(plant,seed,lod,Vector(),'Moss',.425,(184,72,26)[lod])
    return plant.emit(material,woody)
