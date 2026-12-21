"""Blender -b -P Tools/ArtPipeline/create_dusk_court.py -- ROOT [--before|--draft|--export] [--guard|--blue|--red]."""
import sys
import math
from pathlib import Path
import bpy
from mathutils import Quaternion,Vector,Matrix
sys.path.insert(0,str(Path(__file__).resolve().parent))
import create_dusk_sentinels as studio
from export_fbx import export_collection

GUARD='CastleGuard'
KINGS=('FortressKing_TeamA','FortressKing_TeamB')
GUARD_VIEWS=[
    ('Blue','Idle',15,(2.53,6.1,1.78),(0,.1,1.051),2.392),
    ('Red','Idle',15,(2.53,6.1,1.78),(0,.1,1.051),2.392),
    ('Detail','Idle',20,(-2.87,5.25,1.94),(0,0,1.657),1.028),
    ('March','March',9,(2.7,4.7,1.8),(0,.12,1.068),2.474),
    ('Cleave','Cleave',28,(3.4,4.0,1.83),(0,.28,1.079),2.73)]
ROYAL_VIEWS=[
    ('Body',None,1,(1.72,6.33,1.73),(.068,0,1.099),2.534),
    ('Portrait',None,1,(-1.41,5.37,1.975),(0,.02,1.783),1.045),
    ('Back',None,1,(-1.57,-6.32,1.983),(.068,-.06,1.105),2.555)]


def directory(root,name):
    base=root/'ArtSource/Characters'
    return base/'SK_CastleGuard' if name==GUARD else base/'FortressKings'/name[-5:]


def court_meshes(name):
    if name==GUARD:
        return bpy.data.objects['CastleGuard_Armor'],bpy.data.objects['CastleGuard_FieldArmor']
    return tuple(bpy.data.objects['SK_'+name+suffix] for suffix in ('_Surface','_Field'))


def royal_pose(rig):
    for side,s in [('Left',-1),('Right',1)]:
        for part,axis,angle in [('UpperArm',(0,1,0),s*68),('LowerArm',(0,0,1),s*22)]:
            p=rig.pose.bones[side+part]
            rest=p.bone.matrix_local.to_quaternion()
            p.rotation_mode='QUATERNION'
            p.rotation_quaternion=rest.inverted()@Quaternion(axis,math.radians(angle))@rest
    rig.update_tag()
    bpy.context.view_layer.update()


def guard_pose(scene,rig,clip,frame):
    act=bpy.data.actions['AN_CastleGuard_'+clip]
    rig.animation_data_create()
    rig.animation_data.action=act
    rig.animation_data.action_slot=act.slots[0]
    scene.frame_start,scene.frame_end=map(int,act.frame_range)
    scene.frame_set(frame)
    bpy.context.view_layer.update()


def sword_preview(root,rig,scene):
    # The game attaches this asset separately. A bone parent keeps the preview aligned when scrubbing.
    with bpy.data.libraries.load(str(root/'ArtSource/Weapons/SM_IronSword/SM_IronSword.blend')) as (_,dst):
        dst.objects=['SM_IronSword']
    obj=dst.objects[0]
    scene.collection.objects.link(obj)
    bone=rig.pose.bones['RightHand']
    obj.parent=rig
    obj.parent_type='BONE'
    obj.parent_bone=bone.name
    bpy.context.view_layer.update()
    obj.matrix_world=bone.matrix@bone.bone.matrix_local.inverted()@Matrix.Translation((.849,.022,1.42))@Matrix.Rotation(math.pi/2,4,'X')@Matrix.Scale(.85,4)
    return obj


def aim(scene,shot):
    _,_,_,eye,target,width=shot
    camera=scene.camera
    camera.location=eye
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale=width
    bpy.context.view_layer.update()


def export_field(out,name):
    objs=bpy.data.collections['EXPORT'].all_objects
    mods=[m for o in objs for m in o.modifiers if m.type in ('SUBSURF','DISPLACE')]
    for mod in mods:
        mod.show_render=mod.show_viewport=False
    export_collection(out/('SK_'+name+'_Dusk.fbx'),bake_animation=False)
    for mod in mods:
        mod.show_render=mod.show_viewport=True


def build(name):
    base=directory(root,name)
    guard=name==GUARD
    out=base/'Dusk'
    folder=root/'.utmp' if draft else out
    folder.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.open_mainfile(filepath=str(base/('SK_'+name+'.blend')),load_ui=False)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    rig=bpy.data.objects['SK_'+name]
    skin,field=court_meshes(name)
    shots=GUARD_VIEWS if guard else ROYAL_VIEWS
    field.hide_render=True
    if guard:
        guard_pose(scene,rig,'Idle',15)
        images=[bpy.data.images.load(str(root/f'Assets/Art/Textures/Characters/CastleGuard/T_CastleGuard_Team{t}_BaseColor.png'),check_existing=True) for t in 'AB']
        # Blender remaps relative paths when saving the Dusk copy in its subdirectory.
        for image in images:
            image.filepath=bpy.path.relpath(image.filepath)
        atlas=next(n for n in skin.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE' and 'BaseColor' in n.image.name)
        atlas.image=images[0]
    else:
        royal_pose(rig)
    if not before:
        from dusk_court import dress
        close=bpy.data.collections.new('Atelier')
        scene.collection.children.link(close)
        close.objects.link(skin)
        bpy.data.collections['EXPORT'].objects.unlink(skin)
        dress(skin,close,images if guard else None,name==KINGS[0])
        if '--export' in sys.argv and not draft:
            rig.data.pose_position='REST'
            bpy.context.view_layer.update()
            export_field(out,name)
            rig.data.pose_position='POSE'
    field.hide_set(True)
    studio.draft=draft
    studio.studio(scene,True)
    scene.cycles.samples=4 if draft else 11
    scene.render.resolution_x,scene.render.resolution_y=960,1200
    scene.render.resolution_percentage=50 if draft else 100
    scene.render.use_persistent_data=True
    if guard:
        sword_preview(root,rig,scene)
    aim(scene,shots[0])
    deps=bpy.context.evaluated_depsgraph_get()
    parts=[o.evaluated_get(deps) for o in rig.children if o.type=='MESH' and not o.hide_render and o.parent_type!='BONE']
    heights=[c[2] for o in parts for c in o.bound_box]
    print(name,min(heights),max(heights),{o.name:len(o.data.loop_triangles) for o in parts},flush=True)
    scene.objects['Studio shadow floor'].location.z=.009
    if not draft and not before:
        scene.render.filepath='//Review/'
        bpy.ops.wm.save_as_mainfile(filepath=str(out/('SK_'+name+'_Dusk.blend')),compress=True,relative_remap=True)
    for shot in shots:
        label,clip,frame=shot[:3]
        if '--views' in sys.argv and label not in sys.argv[sys.argv.index('--views')+1:]:
            continue
        if guard:
            red=label in ('Red','Cleave')
            if before:
                atlas.image=images[int(red)]
            else:
                scene['Team B']=int(red)
                scene.update_tag()
            guard_pose(scene,rig,clip,frame)
            if not before:
                for mat in (skin.data.materials[0],bpy.data.materials['Dusk Mantle']):
                    tree=mat.node_tree
                    tree.update_tag()
                    mat.update_tag()
                bpy.context.view_layer.update()
                assert next(n for n in tree.nodes if n.type=='MIX_RGB').inputs[0].default_value==int(red)
        aim(scene,shot)
        scene.render.filepath=str(folder/(name+('_Before_' if before else '_Dusk_')+label+'.png'))
        bpy.ops.render.render(write_still=True)


def selected():
    names={'--guard':GUARD,'--blue':KINGS[0],'--red':KINGS[1]}
    return [v for k,v in names.items() if k in sys.argv] or list(names.values())


if __name__=='__main__':
    root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
    draft='--draft' in sys.argv
    before='--before' in sys.argv
    for name in selected():
        build(name)
