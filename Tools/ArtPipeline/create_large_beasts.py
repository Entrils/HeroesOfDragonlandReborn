"""Blender -b -P Tools/ArtPipeline/create_large_beasts.py -- ROOT [--bear|--wolf]."""
import sys
from pathlib import Path
import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0,str(Path(__file__).resolve().parent))
from dusk_beast_coat import data,ease,store
from export_fbx import export_collection

FACTORS = {'BrownBear':1.36,'TimberWolf':1.16}


def broaden(coords,wolf):
    # Apply the same continuous deformation to the skin, whiskers and both fur layers.
    x,y,z = coords.T.copy()
    a = np.abs(x)
    front = y>0
    if wolf:
        chest = ease(-.45,.14,y)*ease(.76,.44,y)*ease(.28,.65,z)
        hips = ease(-.88,-.58,y)*ease(-.15,-.44,y)*ease(.34,.61,z)
        girth = .17*chest+.09*hips
        coords[:,2] += chest*(.034*ease(.78,1.08,z)-.028*ease(.76,.45,z))
        leg = ease(.55,.29,z)*ease(-.78,-.67,y)
        cx = np.where(front,.106+.06*z,.114+.06*z)
        cy = np.where(front,.315-.16*z,np.interp(z,[.1,.22,.33,.41,.49],[-.60,-.65,-.55,-.46,-.36]))
        thick = .16*leg
        stance = .009*leg
        skull = .038*ease(.59,.79,y)
    else:
        shoulder = ease(-.64,.15,y)*ease(.83,.51,y)*ease(.38,.85,z)
        trunk = ease(-1.16,-.71,y)*ease(.68,.24,y)*ease(.32,.68,z)
        girth = .165*shoulder+.109*trunk
        # Reinforce the withers, lower the brisket and carry more mass over the hips.
        coords[:,2] += shoulder*.044*ease(1.09,1.52,z)
        coords[:,2] -= (.083*trunk+.043*shoulder)*ease(.94,.58,z)
        leg = ease(.78,.423,z)
        cx = np.where(front,.232+.031*z,.253+.035*z)
        cy = np.where(front,.33+.047*ease(.22,.08,z),
                      np.interp(z,[.08,.2,.26,.38,.50,.58],[-.632,-.738,-.72,-.63,-.54,-.48]))
        thick = leg*np.where(front,.286,.245)
        stance = .033*leg
        skull = .087*ease(.52,.795,y)
    # Radial expansion around the limb axes keeps claws attached and stance grounded.
    # Blend out the independent limb expansions across the ventral midline.
    # Otherwise opposite legs pull the same belly surface in different directions.
    influence = (ease(0,.134,np.abs(y))*ease(0,.057,a) if wolf else
                 ease(0,.22,np.abs(y))*ease(0,.133,a))
    thick *= influence
    stance *= influence
    coords[:,0] += x*(girth+skull)+np.sign(x)*(stance+(a-cx)*thick)
    coords[:,1] += (y-cy)*thick*.68


def resize(rig,name):
    factor = FACTORS[name]
    for obj in rig.children:
        if obj.type!='MESH':
            continue
        coords = data(obj.data.vertices,'co',3)
        for start in range(0,len(coords),150000):
            broaden(coords[start:start+150000],name=='TimberWolf')
        store(obj.data.vertices,'co',coords*factor)
        obj.data.update()
    rig.data.transform(Matrix.Scale(factor,4))
    # Root bounce in Trot is authored in metres. Preserve its amplitude relative to size.
    for action in bpy.data.actions:
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for curve in bag.fcurves:
                        if curve.data_path.endswith('.location'):
                            for point in curve.keyframe_points:
                                point.co.y *= factor
                                point.handle_left.y *= factor
                                point.handle_right.y *= factor
                            curve.update()


def build(root,name):
    folder = root/'ArtSource/Creatures'/('SK_'+name)/'Dusk'
    bpy.ops.wm.open_mainfile(filepath=str(folder/f'SK_{name}_Dusk.blend'),load_ui=False)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    rig = bpy.data.objects[name+'_Surface'].parent
    factor = FACTORS[name]
    resize(rig,name)
    scene.frame_set(12)
    # Export in bind pose. Restore the animated preview for the saved study.
    rig.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    export_collection(folder/f'SK_{name}_DuskLarge.fbx',bake_animation=False)
    rig.data.pose_position = 'POSE'
    for label in ('Soft key','Front fill','Rim','Back fill'):
        light = bpy.data.objects[label]
        light.location *= factor
        light.data.energy *= factor**2
        light.data.size *= factor
    scene.camera.location *= factor
    scene.camera.data.ortho_scale *= factor*1.04
    bpy.context.view_layer.update()
    ground = min(v[2] for v in bpy.data.objects[name+'_Surface'].evaluated_get(
        bpy.context.evaluated_depsgraph_get()).bound_box)
    bpy.data.objects['Studio shadow floor'].location.z = ground+.001
    scene.render.filepath = '//ReviewLarge/'
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/f'SK_{name}_DuskLarge.blend'),compress=True)


if __name__=='__main__':
    root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
    if '--wolf' not in sys.argv:
        build(root,'BrownBear')
    if '--bear' not in sys.argv:
        build(root,'TimberWolf')
