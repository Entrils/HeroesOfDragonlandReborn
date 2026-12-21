"""Blender -b -P Tools/ArtPipeline/create_borderwood_road.py -- . [--draft] [--views Game Detail Vista]."""
import bmesh
import math
import random
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

sys.path.insert(0,str(Path(__file__).resolve().parent))
import borderwood_understory as plants
from borderwood_road_materials import palette, Surface

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
source = root/'ArtSource/Environment/BorderwoodRoad'
draft = '--draft' in sys.argv
output = root/('.utmp' if draft else 'Documentation/ArtDirection')
output.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
rng = random.Random(79213)
rand = rng.uniform
mats = palette(source/'Scans')
groups = {}
cache = {}


def link(obj,group):
    if group not in groups:
        groups[group] = bpy.data.collections.new(group)
        scene.collection.children.link(groups[group])
    groups[group].objects.link(obj)
    return obj


def place(key,x,y,z,yaw=0,scale=1,group='05  Forest'):
    if isinstance(key,str):
        if key not in cache:
            folder = {'AF':'AncientForest','FR':'FortressRuins','BS':'Biomes'}[key[:2]]
            name = 'SM_'+key
            with bpy.data.libraries.load(str(source.parent/folder/(name+'.blend'))) as (_,loaded):
                loaded.objects = [name+'_LOD0']
            mesh = loaded.objects[0].data
            mesh.name = name
            if key.startswith('AF_Rock'):
                bm = bmesh.new()
                bm.from_mesh(mesh)
                bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=2,use_grid_fill=True)
                bmesh.ops.smooth_vert(bm,verts=list(bm.verts),factor=.54,use_axis_x=True,use_axis_y=True,use_axis_z=True)
                bm.normal_update()
                for v in bm.verts:
                    v.co += v.normal*(.021*noise.noise(v.co*13)+.043*noise.noise(v.co*5))
                for face in bm.faces:
                    face.smooth = True
                bm.to_mesh(mesh)
                bm.free()
                mesh.update()
            for i,slot in enumerate(mesh.materials):
                label = slot.name.split('.')[0][5:]
                replacement = {'Stone':'Limestone','Rock':'Boulder','Bark':'Bark','Leaves':'Leaves',
                               'LeavesLight':'LeavesLight','Moss':'Boulder'}.get(label)
                if 'GrassClump' in key:
                    replacement = 'Sedge' if key.endswith('1') else 'Straw'
                if replacement:
                    mesh.materials[i] = mats[replacement]
            cache[key] = mesh
        data = cache[key]
    else:
        data = key
    obj = link(bpy.data.objects.new(data.name,data),group)
    obj.location = (x,y,z)
    obj.rotation_euler.z = math.radians(yaw)
    obj.scale = (scale,)*3 if isinstance(scale,(float,int)) else scale
    return obj


def smooth(a,b,x):
    t = min(1,max(0,(x-a)/(b-a)))
    return t*t*(3-2*t)


def n(x,y,k=1,seed=.39):
    return noise.noise(Vector((x*k,y*k,seed)))


def road(y):
    return (1.29*math.sin((y+13.3)*.355)-.18)*smooth(8,3,y)


def profile(x,y):
    # The grooves wander independently and vanish before the stone threshold.
    d = abs(x-road(y))
    coarse = n(x,y,.21)
    middle = n(x,y,1.23)
    edge = d+.19*middle+.34*coarse+.067*n(x,y,4.7)
    litter = smooth(.97,1.94,edge)
    bank = smooth(1.38,4.9,d+.55*coarse)
    rut = (d-.768-.046*middle-.034*math.sin(y*1.7+x))/.216
    groove = math.exp(-rut*rut)
    puddle = math.exp(-((y+9.4)/1.16)**2-((x-road(y)+.72)/.51)**2)
    wet = min(1, max(0,.27+middle*.28+.64*groove+coarse*.58+puddle))*(1-litter)
    z = (.041*math.sin(y*.75)+coarse*.093+.026*middle+.012*n(x,y,6)
         +bank*(.43+.58*coarse+.11*middle)+.102*litter
         -.076*groove-.081*puddle)
    fade = smooth(7.5,4.7,y)
    return z*fade-.032, litter, wet


def ground(x,y):
    return profile(x,y)[0]


def surface(name,verts,faces,mat):
    m = bpy.data.meshes.new(name)
    m.from_pydata(verts,[],faces)
    m.materials.append(mat)
    m.polygons.foreach_set('use_smooth',[True]*len(faces))
    m.update()
    place(m,0,0,0,group='01  Road and rain')
    return m


def height_samples(name,uv):
    image = bpy.data.images[name+'_disp_2k.jpg']
    pixels = np.empty(2048*2048*4,dtype=np.float32)
    image.pixels.foreach_get(pixels)
    xy = np.floor(uv*2048).astype(int)%2048
    return pixels.reshape(-1,4)[xy[:,1]*2048+xy[:,0],0]


def terrain():
    # Keep the dense grid around the track. Only the distant margins need large faces.
    xs = np.unique(np.round(np.r_[np.arange(-30,-6,.6),np.arange(-6,6,.043),np.arange(6,31,.6)],5))
    ys = np.r_[np.arange(-23,-15,.4),np.arange(-15,2,.043),np.arange(2,9,.089),np.arange(9,49,.7)]
    verts,faces,uv1,uv2,values = [],[],[],[],[]
    for j,y in enumerate(ys.tolist()):
        for i,x in enumerate(xs.tolist()):
            z,l,w = profile(x,y)
            verts.append((x,y,z))
            values.append((l,w))
            uv1.append(((x-.28*road(y))*.39,y*.36))
            uv2.append((x*.416+y*.113,y*.416-x*.113))
            if i and j:
                k = len(verts)-1
                faces.append((k-len(xs)-1,k-len(xs),k,k-1))
    v = np.array(verts)
    l,w = np.array(values).T
    uv1,uv2 = np.array(uv1),np.array(uv2)
    v[:,2] += ((height_samples('brown_mud',uv1)-.5)*(1-l)*.042+
               (height_samples('forest_floor',uv2)-.5)*l*.048)
    # Close each depression before inserting the water. Submerge its entire
    # perimeter in the bank even when the wheel rut runs downhill.
    pools = []
    centerline = np.array([road(y) for y in ys.tolist()]).repeat(len(xs))
    for sign,cy,radius,width,depth in [(-1,-9.43,1.27,.55,.078),(1,-7.2,.98,.36,.031),
                                      (-1,-5.15,.92,.35,.025),(1,-11.78,.93,.35,.022)]:
        level = ground(road(cy)+.76*sign,cy)+depth
        pools.append((sign,cy,radius,width,level))
        distance = np.hypot((v[:,0]-centerline-.76*sign)/width,(v[:,1]-cy)/radius)
        weight = np.clip(np.minimum((distance-.53)/.36,(1.53-distance)/.4),0,1)
        v[:,2] += np.maximum(level+.014-v[:,2],0)*weight*weight*(3-2*weight)
    m = surface('Twin ruts  •  clay to fallen leaves',v.tolist(),faces,mats['Soil'])
    indices = np.empty(len(m.loops),dtype=np.int32)
    m.loops.foreach_get('vertex_index',indices)
    for name,coords in [('Clay',uv1),('Litter',uv2)]:
        layer = m.uv_layers.new(name=name)
        layer.data.foreach_set('uv',coords[indices].astype(np.float32).ravel())
    for name,data in [('litter',l),('wet',w)]:
        m.attributes.new(name,'FLOAT','POINT').data.foreach_set('value',data.astype(np.float32))
    bed = BVHTree.FromPolygons(v.tolist(),faces)
    # Flat water intersects the relief. The track itself defines the shoreline.
    for sign,cy,radius,width,h in pools:
        points = [(road(cy)+.76*sign,cy,h)]
        for i in range(90):
            a = i*math.tau/90
            y = cy+math.sin(a)*radius
            x = road(y)+.76*sign+math.cos(a)*width
            points.append((x,y,h))
        surface('Rain in wheel tracks',points,[(0,i+1,(i+1)%90+1) for i in range(90)],mats['Rain'])


    return bed


def ruins():
    def wall(key,x,y,z=-.11,yaw=0,scale=1):
        return place('FR_'+key,x,y,z,yaw,scale,'02  Western keep')
    wall('Gate',0,8,-.05)
    with bpy.data.libraries.load(str(source.parent/'SM_FortressGate/SM_FortressGate.blend')) as (_,loaded):
        loaded.objects = ['FortressGate_TeamA']
    doors = link(loaded.objects[0],'02  Western keep')
    doors.location = (0,8.12,-.08)
    doors.rotation_euler.z = math.pi
    doors.scale = (1.045,1,1.07)
    metal = Surface('Oxidised portcullis',(.088,.064,.043),.43)
    metal.set('Metallic',.83)
    def bar(x,z,width,height):
        bpy.ops.mesh.primitive_cube_add(size=1,location=(x,8.48,z))
        obj = bpy.context.object
        obj.name = 'Portcullis'
        obj.dimensions = (width,.125,height)
        obj.data.materials.append(metal.mat)
    for i in range(-9,10):
        x = i*.252
        height = 2.45+math.sqrt(3.14**2-x*x)-3.36
        bar(x,3.36+height*.5,.076,height)
    for z in (3.81,4.35,4.89,5.36):
        bar(0,z,2*math.sqrt(3.12**2-(z-2.45)**2),.079)
    for i,(x,y,z,span) in enumerate([(-3.59,7.36,2.51,1.94),(3.4,7.36,2.5,1.64),
                                      (-6.14,6.65,6.14,3.71),(6.7,6.65,5.31,2.98),
                                      (-5.85,-1.34,4.47,2.44)]):
        place(plants.ivy(x,y,z,span,i,mats),0,0,0,group='02  Western keep')
    for side in (-1,1):
        for i in range(3):
            wall('WallStraight' if i!=1 else 'WallDamaged',side*(6+4*i),8)
            if i!=1:
                wall('Battlement',side*(6+4*i),8,2.875)
        wall('Tower',side*6.15,8.94,-.15,0,(1.05,1.05,1.18 if side<0 else 1.02))
        wall('Tower',side*3.82,18,-.08,0,(1,1,1.68 if side<0 else 1.32))
        wall('TorchHolder',side*3.22,7.17,2,180)
    wall('RuinedArch',-5.73,-.64,.12,22,1.28)
    wall('BrokenWall',5.38,-3,.03,-31,1.17)
    wall('CollapsedPillar',-3.1,-5,.005,-48,.98)
    for i in range(21):
        x,y = rng.choice([(-4.35,-1),(4.85,-3),(-3.58,-5.1),(3.3,4.8)])
        x,y = x+rand(-1.32,1.32),y+rand(-1,1)
        if abs(x-road(y))>1.47:
            wall('Rubble0'+str(i%3+1),x,y,ground(x,y)-.075,rand(-180,180),rand(.4,1.04))
    place('BS_ShatteredStandard',-3.16,2.3,.03,23,1.11,'02  Western keep')

def forest():
    for side in (-1,1):
        for i in range(75):
            y = rand(-19,22)
            x = side*rand(6.7,26)
            if y>4 and abs(x)<17:
                continue
            key = ('DeadTree01','TreeAncient01','TreeAncient02','TreeAncient01','TreeAncient02')[i%5]
            tree = place('AF_'+key,x,y,ground(x,y)-.12,rand(0,360),rand(1,2.14))
            tree.rotation_euler.y = rand(-.22,.22)
    for i in range(6):
        place('AF_DistantTreeline',(i-3)*12,rand(29,38),-.62,rand(-9,9),rand(.96,1.53))
    for i,(x,y,scale,lean) in enumerate([(-2.97,-9.6,1.64,-.18),(4.91,-8.25,1.54,.21),
            (-4.2,-4.55,1.32,-.04),(4.06,-.48,1.44,.09),(-3.81,2.4,1.05,-.21),
            (4.95,-11.88,1.52,.11),(-4.5,-13.6,1.81,-.12),(-6.54,-8.9,1.61,.12)]):
        key = 'DeadTree02' if i in (3,6) else 'TreeAncient0'+str(i%2+1)
        tree = place('AF_'+key,x,y,ground(x,y)-.17,rand(-90,90),scale)
        tree.rotation_euler.y = lean
        place(plants.roots(x,y,scale,ground,mats,rng),0,0,0)
    for x,y,size in [(-1.91,-8.14,1.11),(3.88,-9.5,1.14),(-2.81,-10.51,.91),
                     (2.01,-3,.72),(-3.21,-.6,.89),(3.96,-11.63,.69)]:
        place('AF_Rock02',x,y,ground(x,y)-size*.51,rand(0,360),(size,size*.86,size*.91))
    place('AF_FallenLog01',3.24,-6.14,ground(3.24,-6.14)-.17,116,.88)
    place('AF_Stump01',-1.42,-6.53,ground(-1.42,-6.53)-.09,12,.87)


def scatter(bed):
    ferns = [plants.fern(i,mats) for i in range(3)]
    stars = [plants.wildflowers(i,mats) for i in range(2)]
    litter = [plants.litter(i,mats) for i in range(6)]
    for i in range(1700):
        y = rand(-15,6.65)
        d = rand(1.34,8.4)
        x = road(y)+rng.choice((-1,1))*d
        z = ground(x,y)
        patch = n(x,y,.82,8.73)
        if patch<-.32:
            continue
        if d>2.65 and i%7==0:
            place('AF_Bush0'+str(i%2+1),x,y,z-.068,rand(0,360),rand(.69,1.48))
        elif d>2 and i%9==0:
            place(rng.choice(ferns),x,y,z-.013,rand(0,360),rand(.67,1.43),'04  Ferns and flowers')
        else:
            size = rand(.54,1.36)*(.52+.48*smooth(1.34,2.14,d))
            key = 'AF_GrassClump02' if patch>.28 or i%6==0 else 'AF_GrassClump01'
            place(key,x,y,z-.036,rand(0,360),(size,size,size*rand(.97,1.71)),'03  Sedge')
    for i in range(285):
        y = rand(-14,6.4)
        d = rand(-.36,.36) if i%4==0 else rng.choice((-1,1))*rand(1.06,1.77)
        x = road(y)+d
        if n(x,y,.86)>.01:
            place('AF_GrassClump0'+str(i%2+1),x,y,ground(x,y)-.02,rand(0,360),rand(.19,.52),'03  Sedge')
    for x,y,count in [(-.507,-8.65,4),(-1.68,-9.69,5),(3.04,-9.21,6),(-1.57,-6.73,3),
                      (1.71,-3.01,6),(-3.33,-2.62,5),(-1.94,4.35,4),(2.21,2.1,3)]:
        place(rng.choice(ferns),x,y,ground(x,y),rand(0,360),1.25,'04  Ferns and flowers')
        for i in range(count):
            u,v = x+rand(-.44,.44),y+rand(-.35,.35)
            place(stars[i%2],u,v,ground(u,v)-.016,rand(0,360),rand(.62,1.32),'04  Ferns and flowers')
    # Use a second seed so density edits do not move the fallen leaves.
    sprigs = [plants.oat_grass(i,mats) for i in range(3)]
    edge = random.Random(4991)
    for i in range(645):
        y = edge.uniform(-14,4)
        d = edge.uniform(1.19,2.38)*edge.choice((-1,1))
        x = road(y)+d
        if n(x,y,1.08) < -.29:
            continue
        size = edge.uniform(.36,1.27)*smooth(.92,1.65,abs(d))
        place(sprigs[i%3],x,y,ground(x,y)-.015,edge.uniform(0,360),size,'03  Sedge')
    for x,y,size in [(-.73,-9.41,1.45),(-.28,-8.19,1.25),(2.92,-9.5,1.29),
                     (-1.6,-7.41,.84),(-1.3,-9.22,1.2),(3.38,-10.65,1.34)]:
        place(ferns[2],x,y,ground(x,y)-.018,16,size,'04  Ferns and flowers')
    for i in range(1180):
        y = rand(-14.46,6)
        d = rng.choice((-1,1))*(rand(.22,1.23) if i%4==0 else rand(1.12,2.37))
        x = road(y)+d
        hit,normal,_,_ = bed.ray_cast((x,y,3),(0,0,-1))
        if i%3:
            size = rand(.52,1.38)
            obj = place(rng.choice(litter),x,y,hit.z+.001,rand(0,360),size,'06  Fallen leaves')
            obj.rotation_euler.x = rand(-.105,.105)
            obj.rotation_euler = (normal.to_track_quat('Z','Y') @ obj.rotation_euler.to_quaternion()).to_euler()
        else:
            size = rand(.016,.073)*(1 if abs(d)<1.2 else 1.7)
            place('AF_Rock0'+str(rng.randint(1,3)),x,y,hit.z-.006,rand(0,360),
                  (size,size*.78,size*rand(.29,.64)),'07  Gravel')


def light(kind,loc,colour,power):
    obj = link(bpy.data.objects.new(kind,bpy.data.lights.new(kind,kind)),'08  Dusk')
    obj.location = loc
    obj.data.energy,obj.data.color = power,colour
    return obj


def dusk():
    scene.world = bpy.data.worlds.new('Borderwood eclipse')
    scene.world.use_nodes = True
    tree = scene.world.node_tree
    nodes = tree.nodes
    coord = nodes.new('ShaderNodeTexCoord')
    rot = nodes.new('ShaderNodeVectorRotate')
    rot.rotation_type = 'Z_AXIS'
    rot.inputs['Angle'].default_value = math.pi
    sky = nodes.new('ShaderNodeTexEnvironment')
    sky.image = bpy.data.images.load(str(root/'Assets/Art/Environment/Resources/BorderwoodDusk.exr'))
    tree.links.new(coord.outputs['Generated'],rot.inputs['Vector'])
    tree.links.new(rot.outputs[0],sky.inputs[0])
    tree.links.new(sky.outputs[0],nodes['Background'].inputs[0])
    nodes['Background'].inputs[1].default_value = .82
    for i,node in enumerate((coord,rot,sky)):
        node.location = (-1200+i*310,260)
    sun = light('SUN',(0,0,12),(1,.733,.394),4.4)
    sun.rotation_euler = Vector((.271,-.887,-.375)).to_track_quat('-Z','Y').to_euler()
    sun.data.angle = .068
    fill = light('AREA',(0,-7,11),(.56,.74,1),1270)
    fill.data.shape,fill.data.size = 'DISK',17
    rim = light('AREA',(.58,-6.76,3.48),(1,.72,.36),164)
    rim.data.shape,rim.data.size = 'DISK',2.4
    rim.rotation_euler = Vector((-1.37,-2,-3)).to_track_quat('-Z','Y').to_euler()
    fire = Surface('Gate fires',(1,.34,.058))
    fire.set('Emission Color',(1,.34,.046,1))
    fire.set('Emission Strength',19)
    for sign in (-1,1):
        pos = (sign*3.22,6.85,2.76)
        light('POINT',pos,(1,.31,.05),204).data.shadow_soft_size = .32
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=.087,location=pos)
        core = bpy.context.object
        core.scale.z = 1.84
        core.data.materials.append(fire.mat)
    # Tiny pollen glints in the sun, mostly at the treeline.
    motes = Surface('Suspended pollen',(1,.48,.079))
    motes.set('Emission Color',(1,.55,.105,1))
    motes.set('Emission Strength',3.7)
    vert,faces = [],[]
    for i in range(230):
        x,y,z = rand(-8,8),rand(-11,6),rand(.27,8)
        r = rand(.003,.014)
        k = len(vert)
        vert.extend([(x-r,y,z),(x,y,z-r),(x+r,y,z),(x,y,z+r)])
        faces.append((k,k+1,k+2,k+3))
    dust = bpy.data.meshes.new('Low sun motes')
    dust.from_pydata(vert,[],faces)
    dust.materials.append(motes.mat)
    place(dust,0,0,0,group='08  Dusk')
    bpy.ops.mesh.primitive_cube_add(size=1,location=(0,12,8))
    air = bpy.context.object
    air.name = 'Cool haze'
    air.display_type = 'WIRE'
    air.scale = (74,70,21)
    fog = Surface('Blue hour')
    fog.tree.nodes.remove(fog.shader)
    scatter = fog.node('VolumeScatter',560,200)
    scatter.inputs['Density'].default_value = .0068
    scatter.inputs['Color'].default_value = (.61,.72,.83,1)
    scatter.inputs['Anisotropy'].default_value = .44
    fog.put(fog.tree.nodes['Material Output'].inputs['Volume'],scatter.outputs[0])
    air.data.materials.append(fog.mat)


def camera(name,pos,focus,lens):
    obj = link(bpy.data.objects.new(name,bpy.data.cameras.new(name)),'09  Cameras')
    obj.location = pos
    obj.rotation_euler = (Vector(focus)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    obj.data.lens = lens
    return obj


bed = terrain()
ruins()
forest()
scatter(bed)
dusk()
y = -9.14
pivot = Vector((road(y)+.48,y,ground(road(y),y)+.6))
pitch = math.radians(20)
game = camera('Game',pivot+Vector((0,-5*math.cos(pitch),5*math.sin(pitch))),pivot,12/math.tan(math.radians(30)))
game.data.sensor_fit = 'VERTICAL'
game.data.sensor_height = 24
game.data.passepartout_alpha = 1
vista = camera('Vista',(1.24,-16.17,1.12),(.04,6.2,4.38),26)
detail = camera('Detail',(1.46,-10.96,.59),(.035,-8.48,.31),39)
detail.data.dof.use_dof = True
detail.data.dof.focus_distance = (detail.location-Vector((-.51,-8.65,.32))).length
detail.data.dof.aperture_fstop = 5.6
views = [game,detail,vista]
scene.camera = game
scene.render.engine = 'CYCLES'
scene.cycles.samples = 4 if draft else 16
scene.cycles.use_denoising = True
scene.render.use_persistent_data = True
scene.cycles.max_bounces = 3
scene.cycles.diffuse_bounces = 1
scene.cycles.volume_bounces = 0
scene.cycles.use_adaptive_sampling = True
scene.cycles.adaptive_threshold = .055
scene.render.resolution_x,scene.render.resolution_y = 1600,900
scene.render.resolution_percentage = 45 if draft else 100
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.view_settings.exposure = .61
print('Road built:',len(scene.objects),'objects',flush=True)
if not draft:
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            area.spaces.active.region_3d.view_perspective = 'CAMERA'
            area.spaces.active.overlay.show_overlays = False
    for index,view in enumerate(views):
        marker = scene.timeline_markers.new(view.name,frame=1+index*40)
        marker.camera = view
    scene.frame_end = 120
    bpy.data.orphans_purge(do_recursive=True)
    for image in bpy.data.images:
        if image.source == 'FILE' and image.filepath:
            path = Path(bpy.path.abspath(image.filepath)).resolve()
            if not path.is_file():
                raise FileNotFoundError(path)
            image.filepath = bpy.path.relpath(str(path),start=str(source))
    scene.render.filepath = '//Review/'
    bpy.ops.wm.save_as_mainfile(filepath=str(source/'BorderwoodRoad.blend'),compress=True,relative_remap=False)
for view in views:
    if '--build-only' in sys.argv:
        break
    if '--views' in sys.argv and view.name not in sys.argv[sys.argv.index('--views')+1:]:
        continue
    scene.frame_set(1+views.index(view)*40)
    scene.camera = view
    scene.render.filepath = str(output/('BorderwoodRoad_'+view.name+'.png'))
    print('Rendering',view.name,flush=True)
    bpy.ops.render.render(write_still=True)
