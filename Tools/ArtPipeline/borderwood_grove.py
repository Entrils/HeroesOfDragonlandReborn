"""Old hill oaks and weather-broken snags for the second Borderwood study."""
import math
import random

import bpy
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
from borderwood_flora import Plant, radial, UP, TURN
from borderwood_road_materials import leaf

TAU = math.tau


def species_materials():
    return {
        'Bark':next(m for m in bpy.data.materials if m.name.startswith('Bark  ')),
        'Shade':bpy.data.materials['Leaves'],
        'Lime':bpy.data.materials['LeavesLight'],
        'Bronze':leaf('September oak',(.095,.038,.009),(.49,.238,.035),.33),
        'Tip':leaf('Gold-green shoots',(.065,.065,.012),(.38,.34,.062),.34),
        'Bracket':leaf('Bracket cap',(.07,.024,.008),(.35,.133,.029),.025,True),
        'Rim':leaf('Bracket edge',(.34,.18,.063),(.58,.42,.217),.015,True),
        'Ivy':leaf('Creeper',(.011,.026,.004),(.11,.166,.024),.19),
    }


def smooth_curve(points,radii,steps):
    curve,widths = [],[]
    for i,(p,q) in enumerate(zip(points,points[1:])):
        incoming = .5*(q-points[max(0,i-1)])
        outgoing = .5*(points[min(len(points)-1,i+2)]-p)
        for k in range(steps):
            t = k/steps
            curve.append(p.lerp(q,t*t*(3-2*t))+t*(1-t)*((1-t)*incoming-t*outgoing))
            widths.append(radii[i]*(1-t)+radii[i+1]*t)
    return curve+[points[-1]],widths+[radii[-1]]


def brackets(p,anchor,direction,size,phase):
    # A thin cream margin and broad, russet fan on old bark.
    side = UP.cross(direction)
    base = len(p.points)
    for k in range(9):
        for i in range(19):
            a = (i/18-.5)*3.71
            t = (.05,.29,.62,.94,1,.96,.69,.32,.05)[k]
            z = (.21,.28,.234,.119,.078,.031,-.025,-.113,-.13)[k]
            d = direction*math.cos(a)+side*math.sin(a)*1.12
            p.points.append(anchor+size*(d*t*(1+.056*math.cos(8*a+phase))+UP*(z+.05*t*math.sin(5*a))))
            if not k or not i:
                continue
            idx = base+k*19+i
            for tri in ((idx-20,idx-1,idx),(idx-20,idx,idx-19)):
                uv = [((j-base)%19/18,((j-base)//19)/8) for j in tri]
                p.tri(*tri,'Bracket' if k<4 else 'Rim',uv,True)


def oak(seed,dead,near,mats,tree,bed):
    rng = random.Random(seed)
    rand = rng.uniform
    p = Plant(list(mats))
    autumn = seed%3==0
    height = rand(5.62,6.27) if not dead else rand(5.16,5.92)
    def spine(t):
        return Vector((.24*math.sin(9*t+seed)*t+.19*math.sin(4*t),
                      .34*t*math.sin(6*t+seed)+.12*math.sin(5*t),t*height))
    def radius(t):
        return .027+.303*(1-t)**.81+.207*math.exp(-t*18)+.017*math.sin(16*t)

    levels = [(i/(50 if near else 18))**1.25 for i in range(51 if near else 19)]
    p.branch([spine(t) for t in levels],[radius(t) for t in levels],56 if near else 18,ribs=.23)
    if near:
        # Long raised folds run down into the buttresses. Small-scale bark comes from the scan.
        transform = tree.matrix_world.copy()
        local = transform.inverted()
        for j in range(13):
            twist = rand(-.75,.7)
            extent = rand(.27,.65)
            path,widths = [],[]
            for k in range(23):
                t = k/22
                f = t*extent
                d = radial(seed+j*TURN+twist*t+.052*math.sin(9*t+j))
                path.append(spine(f)+d*(radius(f)*.84+.31*(1-t)**10))
                widths.append(.014+.107*(1-t)**1.72+.021*math.sin(math.pi*t))
            foot = path[0]
            below = []
            for t in (1,.82,.59,.37,.16):
                tip = transform @ (foot+foot.normalized()*(t*.67))
                found,hit,_,_ = bed.ray_cast((tip.x,tip.y,4),(0,0,-1))
                if not found:
                    continue
                tip.z = (transform@foot).z*(1-t)**2 + (hit.z-.24)*(1-(1-t)**2)
                below.append(local@tip)
            p.branch(below+path,[.009+.103*(i/len(below)) for i in range(len(below))]+widths,10,ribs=.18)
        for vertex in p.points:
            vertex += noise.noise_vector(vertex*4.8)*.015
        bark = BVHTree.FromPolygons(p.points,p.faces,all_triangles=True)
        detail = random.Random(9714+seed)
        def surface(angle,f):
            d = radial(angle)
            start = spine(f)+d*1.54
            hit,_,_,_ = bark.ray_cast(start,-d,1.52)
            return hit if hit is not None else spine(f)+d*radius(f)
        for i in range(3):
            a = i*TURN+seed
            f = detail.uniform(.11,.29)
            for k in range(detail.randint(3,7)):
                angle = a+.29*math.sin(2.4*k)
                brackets(p,surface(angle,f+k*.011),radial(angle),detail.uniform(.036,.086),k)
        for j in range(7):
            a = seed+TURN*j
            extent = rand(.16,.52)
            path = []
            for k in range(25):
                f = (k/24)*extent
                angle = a+1.6*k/24+.11*math.sin(k*.53)
                pos = surface(angle,f)+radial(angle)*.008
                path.append(pos)
                for side in (-1,1):
                    direction = radial(angle+side*1.01)*rand(.061,.098)-UP*rand(.022,.086)
                    roll = rand(-.78,.78)
                    if detail.random()<.18:
                        continue
                    p.blade(pos,direction,.039,'Ivy' if k%4 else 'Lime',True,roll)
                    if detail.random()<.58:
                        axis = radial(angle+side*1.46)*detail.uniform(.07,.154)-UP*detail.uniform(.01,.093)
                        p.blade(pos,axis,.044,'Ivy',True,roll+.37)
            p.branch(path,[.008-.006*k/24 for k in range(25)],5)

    def shoot(start,direction,breadth,depth):
        # Extend the parent tangent, bend into the light, then fork asymmetrically.
        length = direction.length
        tangent = direction.normalized()
        side = tangent.cross(UP).normalized()
        if side.length<.05:
            side = radial(rand(0,TAU))
        points = [start]
        count = (3,3,4,6)[depth]
        for k in range(1,count+1):
            t = k/count
            offset = side*(.083*math.sin(t*5)+rand(-.07,.07))
            offset += UP*(.31*t*(t-1)+rand(-.048,.048))
            points.append(start+direction*t+offset*length)
        widths = [breadth*(1-.83*(i/count)**.87) for i in range(count+1)]
        if depth>=2 and near:
            curve,widths = smooth_curve(points,widths,3)
        else:
            curve = points
        p.branch(curve,widths,((3,5,9,16) if near else (3,3,5,8))[depth],ribs=.09 if depth>1 else 0)
        if depth:
            forks = (0,4 if near else 3,4,5 if near else 4)[depth]
            for j in range(forks):
                idx = min(len(curve)-1,max(1,round((.24+.76*j/(forks-1))*(len(curve)-1))))
                out = (curve[idx]-curve[idx-1]).normalized()
                angle = rand(.34,.72) if j==forks-1 else rand(.75,1.39)
                ortho = side*(1 if j%2 else -1)+UP*rand(-.55,.97)
                axis = out*math.cos(angle)+ortho.normalized()*math.sin(angle)+UP*rand(.02,.46)
                size = length*rand(.42,.71)*(1.12 if j==forks-1 else 1)
                shoot(curve[idx],axis.normalized()*size,breadth*rand(.32,.54),depth-1)
            return
        if dead:
            return
        colour = rng.choice(['Shade','Shade','Lime','Bronze' if autumn else 'Shade','Tip'])
        for j in range(11 if near else 7):
            t = (j+1)/12 if near else (j+1)/8
            f = t*count
            idx = int(f)
            at = points[idx].lerp(points[idx+1],f-idx)
            d = radial(j*TURN+seed)*.72+tangent*.54+UP*rand(-.67,.24)
            size = rand(.082,.154) if near else rand(.14,.226)
            p.blade(at,d.normalized()*size,size*rand(.21,.32),
                    colour if j<9 else 'Tip',near,rand(-.74,.74))

    for j in range(12 if near else 10):
        f = (.265 if near else .35)+j*(.060 if near else .068)
        d = radial(j*TURN+seed*.74)
        span = rand(1.45,2.14)*(1.18-.62*f)
        rise = rand(.48,1.32)+f*.34
        if dead:
            rise += .23
        # On the open side of the road, older limbs turn upward above the verge.
        # Keep the branching pattern, while tapering the reach of lower lateral growth.
        if near:
            sign = 1 if tree.location.x<0 else -1
            azimuth = tree.rotation_euler.z
            toward = sign*(d.x*math.cos(azimuth)-d.y*math.sin(azimuth))
            exposed = max(0,min(1,(toward+.36)*1.46))
            reduction = (.58 if tree.location.y<0 else .77)*exposed
            span *= 1-reduction
            rise *= 1-.22*reduction
        shoot(spine(f),d*span+UP*rise,.143*(1-f*.68),3)
    obj = p.emit(mats.__getitem__,False)
    bpy.context.scene.collection.objects.unlink(obj)
    mesh = obj.data
    mesh.name = ('Pollard snag' if dead else 'Border oak')+('  •  near ' if near else '  •  far ')+str(seed)
    return mesh


def rebuild_grove(scene):
    mats = species_materials()
    variants = {}
    bed = next(o for o in scene.objects if o.name.startswith('Twin ruts'))
    trees = sorted([o for o in scene.objects if o.name.startswith(('SM_AF_TreeAncient','SM_AF_DeadTree'))],
                   key=lambda o:(o.location.x,o.location.y))
    for index,obj in enumerate(trees):
        dead = 'DeadTree' in obj.name
        near = abs(obj.location.x)<6.65
        seed = (index+37 if near else 201+index%3)
        key = (seed,dead,near)

        if near and obj.location.x<0:
            obj.rotation_euler.y -= .13
            if obj.location.y>0:
                obj.scale *= .78
                obj.rotation_euler.y -= .21
        if near and dead and obj.location.x>0:
            obj.rotation_euler.y += .24
        if key not in variants:
            bpy.context.view_layer.update()
            variants[key] = oak(*key,mats,obj,bed)
        obj.data = variants[key]
        obj.name = obj.data.name
    print('Grove',len(trees),'trees',len(variants),'distinct meshes',flush=True)
