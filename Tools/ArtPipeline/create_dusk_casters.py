"""Blender -b -P Tools/ArtPipeline/create_dusk_casters.py -- ROOT [--before|--draft|--export]."""
import sys
from pathlib import Path
import bpy
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
import create_dusk_sentinels as studio
from create_neutral_archer import Archer,preview_arrow
from export_fbx import export_collection

SHOTS={
    'NeutralArcher':[
        ('Body',(2.19,6.31,1.93),(0,.04,.946),2.185,1),
        ('Detail',(1.13,5.50,1.704),(0,.035,1.536),.925,1),
        ('Draw',(5.27,4.75,2.1),(0,.207,1.04),2.46,21),
        ('Back',(2.55,-5.8,1.92),(0,0,.948),2.217,1)],
    'NeutralMage':[
        ('Body',(-2.44,6.6,1.94),(.106,.01,1.103),2.51,1),
        ('Detail',(-1.26,5.48,1.861),(.075,.035,1.626),1.132,1),
        ('Cast',(-3.92,4.94,2.01),(.052,.19,1.127),2.627,31),
        ('Back',(2.91,-5.92,1.97),(.09,0,1.098),2.57,1)]
}


def aim(scene,shot):
    _,eye,target,width,frame=shot
    scene.frame_set(frame)
    camera=scene.camera
    camera.location=eye
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale=width
    bpy.context.view_layer.update()


def arrow_preview(skin):
    # The shot uses the project's original review arrow. It stays out of the saved scene and FBX.
    helper=Archer.__new__(Archer)
    helper.rig=skin.parent
    helper.scene=bpy.context.scene
    helper.parts=[]
    helper.collection=bpy.data.collections['EXPORT']
    if before:
        helper.sap,helper.edge,helper.feather=[skin.data.materials[i] for i in (12,4,13)]
    else:
        helper.sap,helper.edge,helper.feather=[bpy.data.materials['Dusk '+k] for k in ('Yew','Blued steel','Carved bone')]
    return preview_arrow(helper)


def build(name):
    archer=name=='NeutralArcher'
    directory=root/'ArtSource/Characters'/('SK_'+name)
    bpy.ops.wm.open_mainfile(filepath=str(directory/('SK_'+name+'.blend')),load_ui=False)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.frame_set(1)
    skin=bpy.data.objects[name+'_Surface']
    rig=skin.parent
    out=directory/'Dusk'
    folder=root/'.utmp' if draft else out
    folder.mkdir(exist_ok=True,parents=True)
    if not before:
        rig.data.pose_position='REST'
        bpy.context.view_layer.update()
        if archer:
            from dusk_archer import dress
        else:
            from dusk_mage import dress
        dress(skin)
        bpy.context.view_layer.update()
        if '--export' in sys.argv and not draft:
            mods=[m for o in rig.children for m in o.modifiers if m.type in ('SUBSURF','DISPLACE')]
            for mod in mods:
                mod.show_viewport=mod.show_render=False
            export_collection(out/('SK_'+name+'_Dusk.fbx'),bake_animation=False)
            for mod in mods:
                mod.show_viewport=mod.show_render=True
        rig.data.pose_position='POSE'
    studio.draft=draft
    studio.studio(scene,True)
    aim(scene,SHOTS[name][0])
    deps=bpy.context.evaluated_depsgraph_get()
    parts=[o.evaluated_get(deps) for o in rig.children if o.type=='MESH']
    bounds=[p[2] for obj in parts for p in obj.bound_box]
    print(name,min(bounds),max(bounds),{o.name:len(o.data.loop_triangles) for o in parts},flush=True)
    bpy.data.objects['Studio shadow floor'].location.z=.009
    if not draft and not before:
        scene.render.filepath='//Review/'
        bpy.ops.wm.save_as_mainfile(filepath=str(out/('SK_'+name+'_Dusk.blend')),compress=True)
    for shot in SHOTS[name]:
        if '--views' in sys.argv and shot[0] not in sys.argv[sys.argv.index('--views')+1:]:
            continue
        aim(scene,shot)
        props=arrow_preview(skin) if shot[0]=='Draw' else []
        scene.render.filepath=str(folder/(name+('_Before_' if before else '_Dusk_')+shot[0]+'.png'))
        bpy.ops.render.render(write_still=True)
        for obj in props:
            obj.hide_render=True


if __name__=='__main__':
    root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
    draft='--draft' in sys.argv
    before='--before' in sys.argv
    if '--mage' not in sys.argv:
        build('NeutralArcher')
    if '--archer' not in sys.argv:
        build('NeutralMage')
