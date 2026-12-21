"""Deterministic, skinned coat geometry for the two Dusk beast studies (Blender 5.3).
Coordinates are in metres, nose toward +Y. All sculpt masks operate in the bind pose.
"""
import bpy
import numpy as np


def ease(a,b,v):
    t = np.clip((v-a)/(b-a),0,1)
    return t*t*(3-2*t)


def mix(a,b,t):
    f = t[...,None]
    return a*(1-f)+np.asarray(b)*f


def unit(a):
    return a / np.maximum(np.linalg.norm(a,axis=1,keepdims=True),1e-8)


def data(seq,attr,size,dtype=np.float32):
    v = np.empty(len(seq)*size,dtype=dtype)
    seq.foreach_get(attr,v)
    return v.reshape(-1,size)


def store(seq,attr,v):
    seq.foreach_set(attr,np.ascontiguousarray(v,dtype=np.float32).ravel())


def markings(coords,wolf):
    x,y,z = coords.T
    a = np.abs(x)
    ripple = .48*np.sin(29*x-13*y+21*z)*np.cos(21*y+7*x)+.24*np.sin(57*z-18*x)+.21*np.cos(71*x+25*y)
    h = z+.036*ripple
    if wolf:
        # Frosted shoulders and a black saddle, with a warm transition below the silver ruff.
        saddle = ease(.58,.88,h)*ease(.78,.45,y)
        cheek = ease(.49,.72,y)*ease(.99,.84,y)*ease(1.03,.944,h)*ease(.83,.90,h)
        bib = ease(.30,.55,y)*ease(.78,.63,y)*ease(.92,.67,h)
        tail = ease(-.70,-.86,y)
        crown = ease(.92,1.08,h)*ease(.07,.38,y)*ease(.85,.67,y)
        mask = np.exp(-((a-.106)/.058)**2-((y-.85)/.115)**2-((z-1.024)/.04)**2)
        blaze = np.exp(-(x/.044)**2-((y-.843)/.18)**2)*ease(1.005,1.11,h)
        brow = np.exp(-((z-1.062+.28*(a-.091))/.017)**2-((a-.103)/.061)**2-((y-.846)/.066)**2)
        base = mix(np.array([.032,.026,.023]),(.083,.064,.043),ease(.25,.65,h))
        base = mix(base,(.011,.016,.024),saddle)
        base = mix(base,(.165,.176,.167),.87*tail*ease(-1.47,-1.03,y))
        base = mix(base,(.008,.012,.017),ease(-1.16,-1.42,y))
        base = mix(base,(.275,.274,.235),np.maximum(cheek,bib)*.92)
        base = mix(base,(.12,.148,.158),crown*.78)
        base = mix(base,(.234,.23,.184),np.maximum(blaze*.36,brow*.85))
        base = mix(base,(.012,.011,.014),np.minimum(1,mask*1.6))
        base = mix(base,(.02,.022,.028),ease(1.09,1.23,h)*ease(.75,.63,y))
        pale = crown+.45*saddle+.3*tail
    else:
        shoulder = ease(-.4,.28,y)*ease(.95,.62,y)*ease(.96,1.44,h)
        jowl = ease(.67,.87,y)*ease(1.10,.96,y)*ease(1.17,1.04,h)
        muzzle = ease(.997,1.21,y)*ease(1.21,1.11,h)
        tear = np.exp(-((y-1.027)/.117)**2-((z-1.187+.68*(y-1.01))/.044)**2-((a-.16)/.092)**2)
        crescent = np.exp(-((h-(.745+1.34*x*x))/.049)**2-(a/.235)**6)*ease(.51,.667,y)*ease(.82,.71,y)
        base = mix(np.array([.012,.007,.006]),(.038,.022,.016),ease(.36,.88,h))
        base = mix(base,(.055,.034,.023),shoulder*.81)
        base = mix(base,(.021,.014,.013),ease(.20,-.44,y)*ease(.88,1.27,h))
        base = mix(base,(.16,.093,.051),jowl*.63)
        base = mix(base,(.20,.119,.052),muzzle)
        base = mix(base,(.009,.005,.005),np.minimum(1,tear*1.56))
        base = mix(base,(.236,.16,.09),crescent*.84)
        pale = shoulder+.31*jowl+.17*muzzle
    return base*(.96+.36*ripple[:,None]),np.clip(pale,0,1)


def scars(pos,wolf):
    x,y,z = pos.T
    a = np.abs(x)
    if wolf:
        d = np.abs(y-.88+.55*(z-1.028)+.003*np.sin(z*115))
        zone = ease(.912,.951,z)*ease(1.142,1.085,z)*ease(.067,.093,x)
        return ease(.017,.003,d)*zone
    scar = np.zeros(len(x))
    for j in range(3):
        d = np.abs(y-(.89+.033*j)-.54*(z-1.139)+.004*np.cos(74*z+j))
        mask = ease(1.006+.026*j,1.092+.021*j,z)*ease(1.296-.018*j,1.222-.012*j,z)
        scar = np.maximum(scar,ease(.022,.006,d)*mask*ease(.137,.186,x))
    return scar


def sculpt(obj,wolf):
    mesh = obj.data
    coords = data(mesh.vertices,'co',3)
    x,y,z = coords.T.copy()
    a = np.abs(x)
    ids = {g.index for g in obj.vertex_groups if g.name.startswith('Ear.')}
    ear = np.array([max((g.weight for g in v.groups if g.group in ids),default=0.) for v in mesh.vertices])
    if wolf:
        tip = ear*ease(1.04,1.216,z)
        coords[:,2] += .042*tip
        coords[:,1] += .041*tip
        barrel = ease(.34,.72,z)*ease(-.22,.19,y)*ease(.72,.49,y)
        ruff = np.exp(-((y-.60)/.153)**2-((z-.96)/.185)**2)
        loin = np.exp(-((y+.53)/.22)**2-((z-.737)/.23)**2)
        coords[:,0] *= 1+.115*barrel+.19*ruff+.088*loin
        coords[:,2] += .067*barrel*ease(.79,1.017,z)+.043*loin*ease(.7,1.,z)
        # One folded, torn ear. Leave both ear bones and their bind axes intact.
        notch = ease(1.15,1.218,z)*ease(.10,.151,x)*ease(.74,.664,y)
        coords[:,0] += .034*notch
        coords[:,2] -= notch*(.017+.013*np.sin(251*y+91*x))
        coords[:,1] -= .032*notch
        # Add muscle around each limb's centreline without moving the paws.
        limb = ease(.077,.16,z)*ease(.535,.316,z)*ease(-.79,-.67,y)
        front = y>0
        axis_x = np.where(front,.105+.06*z,.114+.06*z)
        axis_y = np.where(front,.315-.16*z,np.interp(z,[.1,.22,.33,.41,.49],[-.60,-.65,-.55,-.46,-.36]))
        coords[:,0] += .32*np.sign(x)*(a-axis_x)*limb
        coords[:,1] += .23*(y-axis_y)*limb
        foot = ease(.193,.055,z)*ease(-.83,-.63,y)
        coords[:,0] += np.sign(x)*(a-.12)*foot*.20
        coords[:,2] *= 1+.115*foot
    else:
        tip = ear*ease(1.21,1.36,z)
        coords[:,2] += .041*tip
        coords[:,0] += (.037+.16*(a-.21))*tip*np.sign(x)
        coords[:,1] += .024*tip
        shoulder = ease(.45,1.07,z)*ease(-.28,.25,y)*ease(.833,.587,y)
        arm = ease(.81,.42,z)*ease(-.06,.19,y)*ease(.79,.57,y)
        coords[:,0] *= 1+.139*shoulder
        coords[:,0] += np.sign(x)*(a-.241)*arm*.22
        coords[:,1] += (y-.395)*arm*.126
        coords[:,2] += .026*shoulder*ease(1.15,1.56,z)
        coords[:,2] *= 1+.084*ease(.26,.08,z)
    # Enlarge the brows, lids and recessed eyeballs as one local feature.
    ex,ey,ez = (.107,.862,1.025) if wolf else (.166,.997,1.196)
    local = np.stack((a-ex,y-ey,z-ez),axis=1)
    f = ease(.101 if wolf else .129,.039 if wolf else .052,np.linalg.norm(local,axis=1))
    coords += local*np.stack((.124*np.sign(x),np.full(len(x),.094),np.full(len(x),.22)),axis=1)*f[:,None]
    # Subtle tendon ridges above the front wrists.
    tendon = np.exp(-((y-(.295 if wolf else .394))/.125)**2)*ease(.15,.23,z)*ease(.61,.35,z)
    coords[:,0] += .0056*np.sign(x)*tendon*np.cos(62*y+9*z)
    store(mesh.vertices,'co',coords)
    coat = mesh.color_attributes['CoatPigment' if wolf else 'BearCoat']
    rgb = data(coat.data,'color',4)
    tint,_ = markings(coords,wolf)
    presence = rgb[:,:3].max(axis=1)>0
    tint = mix(tint,(.128,.054,.042),scars(coords,wolf))
    rgb[presence,:3] = tint[presence]*.69
    store(coat.data,'color',rgb)
    iris = mesh.color_attributes['IrisPigment' if wolf else 'BearIris']
    iris_rgb = data(iris.data,'color',4)
    lit = iris_rgb[:,0]>.026
    iris_rgb[lit,:3] *= (2.31,1.42,.84) if wolf else (1.48,1.05,.68)
    if wolf:
        iris_rgb[lit & (x<0),:3] *= (.33,1.58,4.18)
    store(iris.data,'color',iris_rgb)
    eye = next(m for m in mesh.materials if 'Iris' in m.name)
    bsdf = eye.node_tree.nodes.get('Principled BSDF')
    eye.node_tree.links.new(bsdf.inputs['Base Color'].links[0].from_socket,bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = .19 if wolf else .052
    bsdf.inputs['Roughness'].default_value = .127
    mesh.update()


def coat_shader(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    surface = nodes.get('Principled BSDF')
    surface.inputs['Roughness'].default_value = .69
    surface.inputs['Specular IOR Level'].default_value = .15
    surface.inputs['Sheen Weight'].default_value = .058
    colour = nodes.new('ShaderNodeVertexColor')
    colour.layer_name = 'FibreTone'
    colour.location = (-390,220)
    mat.node_tree.links.new(colour.outputs['Color'],surface.inputs['Base Color'])
    return mat


def bind_fibres(obj,skin,roots,stride):
    # A fibre inherits the same weighted bone influences over its whole length.
    # Group equal weights so Blender does not need a separate call for every strand.
    for group in skin.vertex_groups:
        obj.vertex_groups.new(name=group.name)
    order = np.argsort(roots)
    donors,begins = np.unique(roots[order],return_index=True)
    by_weight = {}
    for vertex,start,end in zip(donors,begins,np.r_[begins[1:],len(roots)]):
        weights = sorted(skin.data.vertices[int(vertex)].groups,key=lambda g:-g.weight)[:4]
        if not weights:
            raise ValueError('Unweighted root')
        total = sum(g.weight for g in weights)
        rounded = [round(g.weight/total*1024) for g in weights]
        rounded[0] += 1024-sum(rounded)
        for group,w in zip(weights,rounded):
            if w:
                by_weight.setdefault((group.group,w),[]).extend(order[start:end].tolist())
    for (group,w),strands in by_weight.items():
        ids = np.asarray(strands)[:,None]*stride+np.arange(stride)
        obj.vertex_groups[group].add(ids.ravel().tolist(),w/1024,'REPLACE')
    obj.parent = skin.parent
    obj.modifiers.new('Follow quadruped','ARMATURE').object = skin.parent

def sample(skin,wolf,count,rng):
    mesh = skin.data
    mesh.calc_loop_triangles()
    faces = data(mesh.loop_triangles,'vertices',3,np.int32)
    slots = data(mesh.loop_triangles,'material_index',1,np.int32).ravel()
    faces = faces[slots==0]
    points = data(mesh.vertices,'co',3)[faces]
    normals = data(mesh.vertices,'normal',3)[faces]
    area = np.linalg.norm(np.cross(points[:,1]-points[:,0],points[:,2]-points[:,0]),axis=1)
    center = points.mean(1)
    face = ease(.62 if wolf else .71,.925 if wolf else 1.04,center[:,1])
    weight = area.astype(float)*(1+face*4.8)
    # The bear's old guard hairs are isolated eleven-vertex patches. Exclude these
    # as donors so a second coat cannot grow from their tips.
    if not wolf:
        first = np.arange(len(mesh.vertices))
        for _ in range(10):
            ids = np.min(first[faces],axis=1)
            for i in range(3):
                np.minimum.at(first,faces[:,i],ids)
            first = first[first]
        sizes = np.bincount(first)
        weight[sizes[first[faces[:,0]]]<55] = 0
    idx = rng.choice(len(points),size=count,p=weight/weight.sum())
    bary = rng.exponential(size=(count,3))
    bary /= bary.sum(1,keepdims=True)
    pos = (points[idx]*bary[:,:,None]).sum(1)
    normal = unit((normals[idx]*bary[:,:,None]).sum(1))
    donor = faces[idx,bary.argmax(1)]
    return pos,normal,donor


def fibres(skin,wolf,fine):
    rng = np.random.default_rng(5351+int(wolf)*97+int(fine)*123)
    count = (167000 if wolf else 228000) if fine else (22400 if wolf else 29700)
    pos,n,donor = sample(skin,wolf,count,rng)
    x,y,z = pos.T
    a = np.abs(x)
    rand = lambda: rng.random(count)
    # The lay of the outer coat turns at the cheeks and hocks.
    if wolf:
        eye = ((a-.107)/.036)**2+((y-.862)/.052)**2+((z-1.025)/.023)**2
        cheek = ease(.53,.674,y)*ease(.875,.755,y)*ease(.063,.147,a)*ease(.81,.914,z)
        hackle = ease(.72,.99,z)*ease(-.297,.203,y)*ease(.775,.556,y)
        beard = ease(.30,.52,y)*ease(.79,.63,y)*ease(.944,.733,z)
        mask = ease(.655,.874,y)
        leg = ease(.623,.295,z)*ease(-.823,-.656,y)
        ears = ease(1.09,1.187,z)*ease(.05,.106,a)*ease(.786,.65,y)
        tail = ease(-.717,-.851,y)
        gap = ease(.82,.874,y)*ease(.902,.937,z)*ease(.975,.952,z)
        length = (.050+.051*hackle+.053*cheek+.038*beard+.05*tail)
        length *= 1-.77*leg
        length = length*(1-mask)+.011*mask
        length = length*(1-ears)+ears*.015
        length *= 1-.84*gap
        length *= 1-.86*ease(.515,.65,y)*ease(1.002,1.10,z)
        lay = np.stack((.75*x+1.94*x*mask,-.88+.77*leg,
                        -.43-.67*cheek-.65*leg-.87*beard+.36*hackle+.27*tail+.41*mask),axis=1)
        lift = .31+.23*hackle+.09*cheek
        wave = .08
    else:
        eye = ((a-.166)/.047)**2+((y-.997)/.063)**2+((z-1.196)/.028)**2
        cheek = ease(.60,.845,y)*ease(1.008,.895,y)*ease(.102,.2,a)
        hackle = ease(.86,1.40,z)*ease(-.398,.192,y)*ease(.93,.601,y)
        beard = ease(.42,.744,y)*ease(.963,.821,y)*ease(1.01,.805,z)
        mask = ease(.836,1.114,y)
        leg = ease(.702,.18,z)
        ears = ease(1.304,1.401,z)*ease(.127,.197,a)*ease(.87,.75,y)
        length = (.081+.011*hackle+.049*cheek+.061*beard)*(1-.69*leg)
        length = length*(1-mask)+mask*.012
        length = length*(1-ears)+ears*.026
        length *= 1-.79*ease(.57,.752,y)*ease(1.166,1.288,z)
        length *= 1-.73*(ease(.86,1.05,y)*ease(.987,1.008,z)*ease(1.07,1.026,z))
        lay = np.stack((.79*x+1.23*x*mask,-.68+.72*leg,
                        -.68-.65*leg-.56*cheek-.66*beard+.41*hackle+.47*mask),axis=1)
        lift = .44+.114*hackle-.14*mask
        wave = .135
    scar = scars(pos,wolf)
    length *= (.76+.49*rand())*(1-.97*scar)*ease(.47,1.64,eye)*ease(.018,.075,z)
    length *= (.78+.43*rand()) if fine else .93
    length *= 1-.26*ease(.899,1.118,y)
    # Keep lips, eyelids and nose leather clear. Only short fibres cross the brows.
    length *= 1-.74*ease(.724,.97,y)*ease(.943 if wolf else 1.064,.846 if wolf else .942,z)
    curl = np.sin(68*x+18*y+8*z)*np.cos(21*x-48*y+59*z)
    lay[:,0] += .121*curl+.089*np.sin(52*z+27*y)
    lay[:,2] += .143*np.cos(49*y+13*z+26*x)
    tangent = unit(lay-(lay*n).sum(1)[:,None]*n)
    cross = unit(np.cross(tangent,n))
    twist = .275*curl+rng.normal(0,.154 if fine else .083,count)
    tangent = unit(tangent+cross*twist[:,None])
    cross = unit(np.cross(tangent,n))
    lift = lift+.165*rand()+.17*curl
    wave = wave*(.74*curl+.63*np.sin(79*x+14*z+6*y)+rng.normal(0,.22,count))
    radius = np.minimum(.141*length, (.00063 if wolf else .00084)*(.37+.96*rand())) if fine else length*(.012+.022*rand())
    keep = (length>.0028)&(eye>.48)&(np.linalg.norm(cross,axis=1)>.9)
    if not fine:
        keep &= (length>.019)&(mask<.7)
    color,pale = markings(pos,wolf)
    color *= np.clip(rng.lognormal(-.06,.40,count),.27,2.85)[:,None]
    tips = mix(color,(.29,.342,.36) if wolf else (.199,.147,.10),
               np.minimum(1,(.071+.72*pale)*(.13+.89*rand()**2)))
    color = mix(color,(.096,.039,.029),scar)
    tips = mix(tips,(.167,.081,.052),scar)
    length = length[:,None]
    # Tapered, bowed strips with staggered tips. Submerge roots in the skin.
    vertices,colors = [],[]
    roll = rng.uniform(-.72,.72,count)
    for t,width in ((0,.84),(.33,1),(.72,.53),(1,0)):
        profile = lift*t+.131*np.sin(t*np.pi)-.091*(1-t)**2-.11*t*t
        center = pos+length*(t*tangent+profile[:,None]*n+(wave*t*t)[:,None]*cross)
        axis = cross*np.cos(roll+.32*t)[:,None]+n*np.sin(roll+.32*t)[:,None]
        dye = (color*(1-t*t)+tips*(t*t))*(.36+.73*t)
        for side in (-1,1) if width else (0,):
            vertices.append((center+axis*(radius*width*side)[:,None])[keep])
            colors.append(dye[keep])
    return np.stack(vertices,1),np.stack(colors,1),donor[keep]


def build_layer(skin,wolf,fine,collection):
    verts,colors,donor = fibres(skin,wolf,fine)
    n = len(verts)
    base = np.arange(n,dtype=np.int32)[:,None,None]*7
    triangles = np.array([[0,1,2],[2,1,3],[2,3,4],[4,3,5],[4,5,6]],np.int32)
    faces = (triangles+base).reshape(-1,3)
    name = 'Dusk_FineCoat' if fine else 'Dusk_Locks'
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(n*7)
    store(mesh.vertices,'co',verts)
    mesh.loops.add(faces.size)
    mesh.loops.foreach_set('vertex_index',faces.ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set('loop_start',np.arange(0,faces.size,3,dtype=np.int32))
    mesh.polygons.foreach_set('use_smooth',np.ones(len(faces),dtype=bool))
    mesh.update(calc_edges=True)
    assert not mesh.validate(),name
    tone = mesh.color_attributes.new(name='FibreTone',type='BYTE_COLOR',domain='POINT')
    store(tone.data,'color',np.column_stack((colors.reshape(-1,3),np.ones(n*7))))
    tex = mesh.uv_layers.new(name='UV0')
    coords = np.array([[.15,0],[.85,0],[.03,.33],[.97,.33],[.25,.72],[.75,.72],[.5,1]])
    store(tex.data,'uv',np.tile(coords[triangles.ravel()],(n,1)))
    mesh.materials.append(coat_shader(name+' pigment'))
    obj = bpy.data.objects.new(name,mesh)
    collection.objects.link(obj)
    bind_fibres(obj,skin,donor,7)
    print(name,n,'strips',len(faces),'triangles',flush=True)
    return obj
