"""Render field models in one studio. Run with Blender --background -P ... -- ROOT."""
import sys
import math
from pathlib import Path
import bpy
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
from create_dusk_court import directory,GUARD,KINGS,guard_pose,royal_pose,aim

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()


def source(name):
    return directory(root,name)/'Dusk'/f'SK_{name}_Dusk.blend'


def field(obj):
    obj.hide_render=False
    obj.hide_set(False)
    for mod in obj.modifiers:
        if mod.type=='SUBSURF':
            mod.show_render=False


def second_guard(scene,guard):
    other=guard.copy()
    scene.collection.objects.link(other)
    for obj in guard.children:
        if obj.hide_render:
            continue
        copy=obj.copy()
        scene.collection.objects.link(copy)
        copy.parent=other
        for mod in copy.modifiers:
            if mod.type=='ARMATURE':
                mod.object=other
        for slot in copy.material_slots:
            mat=slot.material
            if mat and mat.node_tree and mat.node_tree.animation_data:
                slot.link='OBJECT'
                slot.material=mat.copy()
                tree=slot.material.node_tree
                tree.animation_data_clear()
                next(n for n in tree.nodes if n.type=='MIX_RGB').inputs[0].default_value=1
    return other


def lineup():
    bpy.ops.wm.open_mainfile(filepath=str(source(GUARD)),load_ui=False)
    scene=bpy.context.scene
    bpy.data.collections['Atelier'].hide_render=True
    blue=bpy.data.objects['SK_'+GUARD]
    guard_pose(scene,blue,'Idle',15)
    for obj in blue.children:
        if obj.name=='CastleGuard_Armor':
            obj.hide_render=True
        else:
            field(obj)
    red=second_guard(scene,blue)
    blue.location.x=.71
    red.location.x=-.58
    for i,name in enumerate(KINGS):
        with bpy.data.libraries.load(str(source(name)),link=False) as (_,dst):
            dst.collections=['EXPORT']
        coll=dst.collections[0]
        scene.collection.children.link(coll)
        rig=next(o for o in coll.objects if o.type=='ARMATURE')
        royal_pose(rig)
        rig.location.x=(2.07,-2.36)[i]
        for o in coll.objects:
            field(o)
    for lamp in [o for o in scene.objects if o.type=='LIGHT']:
        lamp.location*=1.6
        lamp.data.energy*=2.38
        lamp.data.size*=1.43
    scene.render.resolution_x,scene.render.resolution_y=2240,1120
    scene.cycles.samples=10
    for label,eye in [('Scale',(0,9,1.9)),('Distance',(0,5*math.cos(math.radians(20)),1.08+5*math.sin(math.radians(20))))]:
        camera=scene.camera
        aim(scene,(label,None,None,eye,(0,0,1.08),6.63))
        if label=='Distance':
            camera.data.type='PERSP'
            camera.data.sensor_fit='VERTICAL'
            camera.data.angle_y=math.radians(60)
        scene.render.filepath=str(source(GUARD).parent/f'DuskCourt_{label}.png')
        bpy.ops.render.render(write_still=True)


lineup()
