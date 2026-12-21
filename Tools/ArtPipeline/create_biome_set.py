"""M57 shared biome extension. Run inside Blender with -- PROJECT_ROOT.

Reuses AF geometry/maps, one FBX profile and URP Lit. No gameplay scene edits.
Writes only generated BS assets. Do not regenerate over hand-edited sources.
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector, noise

sys.path.insert(0,str(Path(__file__).resolve().parent))
from export_fbx import export_collection
from environment_mesh_names import preserve_mesh_names
from borderwood_surfaces import biome_surfaces

ROOT=Path(sys.argv[sys.argv.index('--')+1]).resolve()
SOURCE=ROOT/'ArtSource/Environment/Biomes'
MODELS=ROOT/'Assets/Art/Environment/Models/Biomes'
TEXTURES=ROOT/'Assets/Art/Textures/Environment/Biomes'
PREVIEW=ROOT/'Documentation/Biomes'
for path in (SOURCE,MODELS,TEXTURES,PREVIEW):
    path.mkdir(parents=True,exist_ok=True)
PALETTE={
    'HighlandGravel':('797D78',.87),'BattlefieldPaving':('756F64',.88),
    'CorruptedAsh':('625D68',.91),'StrataStone':('747C79',.86),
    'WarIron':('444B50',.55),'OldCloth':('978970',.94),
    'CorruptedStone':('574F5D',.87),'PaleVein':('9D94A3',.7),
}
PAIRS=[('Forest','Ruins'),('Highlands','Ruins'),('Forest','Corrupted'),
       ('Highlands','Corrupted'),('Ruins','Corrupted')]
BIOMES={'Forest':'AF_ForestFloor','Highlands':'BS_HighlandGravel',
        'Ruins':'BS_BattlefieldPaving','Corrupted':'BS_CorruptedAsh'}


def rgb(value):
    return [int(value[i:i+2],16)/255 for i in (0,2,4)]


def decode(v):
    return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4


bpy.ops.wm.read_factory_settings(use_empty=True)
review_only = '--lookdev-only' in sys.argv
standard_only = '--standard-only' in sys.argv
if not review_only and not standard_only:
    biome_surfaces(TEXTURES, PAIRS, BIOMES)
if '--surfaces-only' in sys.argv:
    sys.exit(0)
transitions = [dict(name='M_BS_Transition'+a+b,first=a,second=b,stem='BS_Transition'+a+b)
               for a,b in PAIRS]


def source_lod(name,index):
    directory='AncientForest' if name.startswith('SM_AF_') else 'FortressRuins'
    path=ROOT/f'ArtSource/Environment/{directory}/{name}.blend'
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        dst.objects=[name+'_LOD'+str(index)]
    mesh=dst.objects[0].data.copy()
    return mesh


def material(kind):
    value=bpy.data.materials.get('M_BS_'+kind)
    if value:
        return value
    color,roughness=PALETTE[kind]
    value=bpy.data.materials.new('M_BS_'+kind)
    value.use_nodes=True
    value.diffuse_color=(*[decode(c) for c in rgb(color)],1)
    node=value.node_tree.nodes['Principled BSDF']
    node.inputs['Base Color'].default_value=value.diffuse_color
    node.inputs['Roughness'].default_value=roughness
    node.inputs['Metallic'].default_value=.7 if kind=='WarIron' else 0
    return value


def box(center,size,kind):
    bpy.ops.mesh.primitive_cube_add(size=1,location=center)
    obj=bpy.context.object
    obj.scale=size
    obj.data.materials.append(material(kind))
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    return obj


def asset_parts(kind,lod):
    parts=[]
    if kind=='StrataOutcrop':
        for i in range(3):
            mesh=source_lod('SM_AF_Rock02',lod)
            obj=bpy.data.objects.new('SharedRockStratum',mesh)
            bpy.context.scene.collection.objects.link(obj)
            for vertex in mesh.vertices:
                vertex.co.x*=1.4-i*.15
                vertex.co.y*=1.2-i*.1
                vertex.co.z=vertex.co.z*.6+i*.65
            mesh.materials.clear()
            mesh.materials.append(material('StrataStone'))
            parts.append(obj)
    elif kind=='ShatteredStandard':
        parts.extend([box((0,0,1.6),(.12,.12,3.2),'WarIron'),box((0,0,.15),(.6,.6,.3),'StrataStone')])
        # Opaque torn banner, deliberately neutral. No ownership/interaction marker.
        mesh=bpy.data.meshes.new('TornNeutralCloth')
        # Both distances need interior columns for the travelling wind wave.
        verts=[]
        cols,rows=(36,10) if lod==0 else (12,4)
        for j in range(rows+1):
            for i in range(cols+1):
                u,v=i/cols,j/rows
                hem=2.12+.19*abs(math.sin(3*math.pi*u))+.12*u
                verts.append((1.18*u,.065*u*math.sin(9*u+2*v)+.028*u*math.sin(19*u-v),
                              2.9+(hem-2.9)*v))
        faces=[(k,k+1,k+cols+2,k+cols+1) for j in range(rows) for i in range(cols)
               for k in [j*(cols+1)+i]]
        mesh.from_pydata(verts,[],faces)
        mesh.materials.append(material('OldCloth'))
        for face in mesh.polygons:
            face.use_smooth=True
        obj=bpy.data.objects.new('NeutralWarRelic',mesh)
        bpy.context.scene.collection.objects.link(obj)
        parts.append(obj)
    elif kind=='CorruptedSpire':
        mesh=source_lod('SM_AF_Rock03',lod)
        obj=bpy.data.objects.new('SharedRockSpire',mesh)
        bpy.context.scene.collection.objects.link(obj)
        for vertex in mesh.vertices:
            h=vertex.co.z
            vertex.co.x=vertex.co.x*.48*(1-h*.22)+h*.11
            vertex.co.y*=.48*(1-h*.2)
            vertex.co.z*=2.4
        mesh.materials.clear()
        mesh.materials.append(material('CorruptedStone'))
        # Pale upper facets, never an emissive attack-shaped ground ring.
        mesh.materials.append(material('PaleVein'))
        for face in mesh.polygons:
            p=face.center
            if abs(math.sin(4.7*p.z+2.2*p.x+.55*math.sin(6*p.y)))<.11:
                face.material_index=1
        parts.append(obj)
    elif kind=='TwistedRoot':
        mesh=source_lod('SM_AF_DeadTree02',lod)
        obj=bpy.data.objects.new('SharedDeadwoodRoot',mesh)
        bpy.context.scene.collection.objects.link(obj)
        for vertex in mesh.vertices:
            h=vertex.co.z
            vertex.co.x+=math.sin(h*.8)*.55
            vertex.co.z*=.45
        mesh.materials.clear()
        mesh.materials.append(material('CorruptedStone'))
        parts.append(obj)
    elif kind=='TerrainTile':
        mesh=bpy.data.meshes.new('SharedTerrainSurface')
        verts=[(x/3-2,y/3-2,.018*math.sin(math.pi*x/12)*math.sin(math.pi*y/12)*
                math.sin(x*.82+y*.33)) for y in range(13) for x in range(13)]
        mesh.from_pydata(verts,[],[(k,k+1,k+14,k+13) for y in range(12) for x in range(12)
                                   for k in [13*y+x]])
        mesh.materials.append(material('HighlandGravel'))
        obj=bpy.data.objects.new('SharedTerrainSurface',mesh)
        bpy.context.scene.collection.objects.link(obj)
        parts.append(obj)
    return parts


assets=json.loads((SOURCE/'Biomes.manifest.json').read_text())['assets'] if review_only else []
modules = ('StrataOutcrop','ShatteredStandard','CorruptedSpire','TwistedRoot','TerrainTile')
if standard_only:
    modules = ('ShatteredStandard',)
for kind in (() if review_only else modules):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    scene.unit_settings.scale_length=1
    export=bpy.data.collections.new('EXPORT')
    scene.collection.children.link(export)
    name='SM_BS_'+kind
    root=bpy.data.objects.new(name,None)
    export.objects.link(root)
    lods=[]
    count=1 if kind=='TerrainTile' else 2 if kind=='ShatteredStandard' else 3
    for index in range(count):
        parts=asset_parts(kind,index)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in parts:
            obj.hide_set(False)
            obj.select_set(True)
        bpy.context.view_layer.objects.active=parts[0]
        if len(parts)>1:
            bpy.ops.object.join()
        obj=bpy.context.object
        for collection in list(obj.users_collection):
            collection.objects.unlink(obj)
        export.objects.link(obj)
        obj.name=name+'_LOD'+str(index)
        scene.cursor.location=(0,0,0)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        obj.parent=root
        if kind=='ShatteredStandard' and index==0:
            mod=obj.modifiers.new('EdgeBevel','BEVEL')
            mod.width=.012
            mod.segments=1
            bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bm=bmesh.from_edit_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bmesh.update_edit_mesh(obj.data)
        bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.025)
        bpy.ops.mesh.quads_convert_to_tris(quad_method='BEAUTY',ngon_method='BEAUTY')
        bpy.ops.object.mode_set(mode='OBJECT')
        if kind=='TerrainTile':
            uv=obj.data.uv_layers.active
            for loop in obj.data.loops:
                vertex=obj.data.vertices[loop.vertex_index].co
                uv.data[loop.index].uv=(vertex.x/4+.5,vertex.y/4+.5)
        obj.hide_render=index>0
        obj.hide_set(index>0)
        lods.append(obj)
    # Markers support the existing importer calibration, even for symmetric rocks.
    for axis,loc in [('Front',(0,1,0)),('Right',(1,0,0)),('Up',(0,0,1))]:
        socket=bpy.data.objects.new('Socket_'+axis,None)
        export.objects.link(socket)
        socket.parent=root
        socket.location=loc
    triangles=[len(o.data.polygons) for o in lods]
    assert all(a>b for a,b in zip(triangles,triangles[1:])),(kind,triangles)
    assert all(p.area>1e-10 for o in lods for p in o.data.polygons),kind
    low=Vector(tuple(min(v.co[i] for v in lods[0].data.vertices) for i in range(3)))
    high=Vector(tuple(max(v.co[i] for v in lods[0].data.vertices) for i in range(3)))
    entry=dict(name=name,fbx=f'Assets/Art/Environment/Models/Biomes/{name}.fbx',triangles=triangles,
               minimumBlender=list(low),maximumBlender=list(high),dimensionsUnity=[high.x-low.x,high.z-low.z,high.y-low.y])
    for index,obj in enumerate(lods):
        entry[f'lod{index}Materials']=[m.name for m in obj.data.materials]
    assets.append(entry)
    bpy.ops.object.select_all(action='DESELECT')
    lods[0].select_set(True)
    bpy.context.view_layer.objects.active=lods[0]
    preserve_mesh_names(name, export)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/(name+'.blend')),compress=True)
    export_collection(MODELS/(name+'.fbx'))

if standard_only:
    path=SOURCE/'Biomes.manifest.json'
    saved=json.loads(path.read_text())
    old=next(item for item in saved['assets'] if item['name']==assets[0]['name'])
    assert all(old[k]==assets[0][k] for k in ('lod0Materials','lod1Materials','dimensionsUnity'))
    old.update(assets[0])
    path.write_text(json.dumps(saved,indent=2)+'\n')
    print('Standard LODs',old['triangles'],flush=True)
    sys.exit(0)

# Shared-material comparison board; not a proposed replacement map layout.
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
meshes={}
names=['SM_AF_TreeAncient01','SM_AF_DeadTree01','SM_AF_Rock01','SM_AF_RuinWall01',
       'SM_AF_RuinPillar01','SM_AF_CampCairn01','SM_AF_GrassClump01','SM_FR_Crate']+[a['name'] for a in assets]
for name in names:
    directory='Biomes' if name.startswith('SM_BS_') else 'AncientForest' if name.startswith('SM_AF_') else 'FortressRuins'
    with bpy.data.libraries.load(str(ROOT/f'ArtSource/Environment/{directory}/{name}.blend'),link=False) as (src,dst):
        dst.objects=[name+'_LOD0']
    meshes[name]=dst.objects[0].data


def textured_material(stem):
    name='M_'+stem
    old=bpy.data.materials.get(name)
    # TerrainTile ships with a constant gravel material under the same name.
    if old and old.node_tree and any(node.type=='TEX_IMAGE' for node in old.node_tree.nodes):
        return old
    value=old or bpy.data.materials.new(name)
    value.use_nodes=True
    node=value.node_tree.nodes['Principled BSDF']
    node.inputs['Roughness'].default_value=.9
    directory='AncientForest' if stem.startswith('AF_') else 'Biomes'
    for suffix in ('BaseColor','Normal','Mask'):
        path=ROOT/f'Assets/Art/Textures/Environment/{directory}/T_{stem}_{suffix}.png'
        tex=value.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(path),check_existing=True)
        tex.image.colorspace_settings.name='sRGB' if suffix=='BaseColor' else 'Non-Color'
        tex.image.pack()
        if suffix=='BaseColor':
            value.node_tree.links.new(tex.outputs['Color'],node.inputs['Base Color'])
        elif suffix=='Normal':
            normal=value.node_tree.nodes.new('ShaderNodeNormalMap')
            normal.inputs['Strength'].default_value=.45
            value.node_tree.links.new(tex.outputs['Color'],normal.inputs['Color'])
            value.node_tree.links.new(normal.outputs['Normal'],node.inputs['Normal'])
    return value


placements=[]
def place(name,x,y,z=0,yaw=0,mat=None):
    obj=bpy.data.objects.new(name+f'_Board{len(placements):03}',meshes[name])
    scene.collection.objects.link(obj)
    obj.location=(x,y,z)
    obj.rotation_euler.z=math.radians(yaw)
    if mat:
        obj.data=obj.data.copy()
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        for p in obj.data.polygons:
            p.material_index=0
    placements.append(dict(asset=name,position=[x,z,y],yaw=-yaw,material=mat.name if mat else ''))


centers={'Forest':(-8,8),'Highlands':(8,8),'Ruins':(-8,-8),'Corrupted':(8,-8)}
for biome,(cx,cy) in centers.items():
    for dx in (-4,0,4):
        for dy in (-4,0,4):
            place('SM_BS_TerrainTile',cx+dx,cy+dy,mat=textured_material(BIOMES[biome]))
    place('SM_AF_CampCairn01',cx+3,cy+3)
    place('SM_AF_Rock01',cx-3,cy+3)
    if biome=='Forest':
        for dx,dy in [(-4,-3),(4,1),(-2,3)]:
            place('SM_AF_TreeAncient01',cx+dx,cy+dy)
        place('SM_AF_GrassClump01',cx-2,cy-3)
    elif biome=='Highlands':
        place('SM_BS_StrataOutcrop',cx-3,cy+1)
        place('SM_BS_StrataOutcrop',cx+3,cy-2,yaw=90)
        place('SM_AF_DeadTree01',cx+4,cy+3)
    elif biome=='Ruins':
        place('SM_AF_RuinWall01',cx-3,cy+1)
        place('SM_AF_RuinPillar01',cx+3,cy+2)
        place('SM_BS_ShatteredStandard',cx-2,cy-3)
        place('SM_FR_Crate',cx+3,cy-3)
    else:
        for dx,dy in [(-3,1),(3,2)]:
            place('SM_BS_CorruptedSpire',cx+dx,cy+dy)
        place('SM_BS_TwistedRoot',cx-3,cy-3)
        place('SM_AF_RuinWall01',cx+3,cy-2,mat=material('CorruptedStone'))
    # Legible stage label only; no labels are added to the gameplay map.
    curve=bpy.data.curves.new(biome,'FONT')
    curve.body=biome.upper()
    curve.align_x='CENTER'
    curve.size=.65
    label=bpy.data.objects.new('Label_'+biome,curve)
    scene.collection.objects.link(label)
    label.location=(cx,cy-5.5,.04)

for index,item in enumerate(transitions):
    x=-10+index*5
    place('SM_BS_TerrainTile',x,20,.02,mat=textured_material(item['stem']))
    curve=bpy.data.curves.new('TransitionLabel','FONT')
    curve.body=item['first']+' > '+item['second']
    curve.align_x='CENTER'
    curve.size=.25
    label=bpy.data.objects.new(curve.body,curve)
    scene.collection.objects.link(label)
    label.location=(x,17.7,.05)

manifest=dict(version=1,milestone=57,blender=bpy.app.version_string,
              status='Offline biome-set candidate; Unity setup, map application and production acceptance pending',
              assets=assets,placements=placements,transitions=transitions,
              palette=[dict(name='M_BS_'+name,color=value[0],roughness=value[1],
                            stem='BS_'+name if name in ('HighlandGravel','BattlefieldPaving','CorruptedAsh') else '')
                       for name,value in PALETTE.items()],
              reuse=[name for name in names if not name.startswith('SM_BS_')],
              accents=[dict(biome='Forest',color='C6D0B7',intensity=.15,range=4),
                       dict(biome='Highlands',color='C2CED4',intensity=.15,range=4),
                       dict(biome='Ruins',color='D4BB91',intensity=.25,range=4),
                       dict(biome='Corrupted',color='B2A1BD',intensity=.15,range=4)])
if not review_only:
    (SOURCE/'Biomes.manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
scene.world=bpy.data.worlds.new('SharedOvercast')
scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.24,.30,.38,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.51
for item in manifest['accents']:
    cx,cy=centers[item['biome']]
    bpy.ops.object.light_add(type='POINT',location=(cx,cy,1.5))
    lamp=bpy.context.object
    lamp.name='AccentReference_'+item['biome']
    lamp.data.color=tuple(decode(c) for c in rgb(item['color']))
    lamp.data.energy=250*item['intensity']
    lamp.data.shadow_soft_size=.4
bpy.ops.object.light_add(type='AREA',location=(-4,-10,25))
key=bpy.context.object
key.data.energy=5000
key.data.color=(1,.83,.64)
key.data.shape='DISK'
key.data.size=18
key.rotation_euler=(Vector((0,0,0))-key.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='CYCLES'
scene.cycles.samples=20
scene.render.resolution_x=1600
scene.render.resolution_y=1100
scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard'
views=[]
for name,pos,target in [('Overview',(34,-44,38),(0,3,0))]+[(name,(cx+12,cy-16,12),(cx,cy,1)) for name,(cx,cy) in centers.items()]+[('Transitions',(3,12,14),(0,20,0))]:
    bpy.ops.object.camera_add(location=pos)
    camera=bpy.context.object
    camera.name=name
    camera.data.lens=43
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    views.append(camera)
scene.camera=views[0]
scene['M57_Status']=manifest['status']
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Biomes_LookDev.blend'),compress=True)
for camera in views:
    if '--views' in sys.argv and camera.name not in sys.argv[sys.argv.index('--views')+1:]:
        continue
    scene.camera=camera
    scene.render.filepath=str(PREVIEW/(camera.name+'.png'))
    bpy.ops.render.render(write_still=True)
print('[M57] Saved four biome comparison panels and five transitions.',flush=True)
