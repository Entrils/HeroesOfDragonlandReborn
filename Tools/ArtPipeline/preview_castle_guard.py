"""Render the production source, held sword and both faction liveries in the art review studio."""
from pathlib import Path
import math
import sys
import bpy
from mathutils import Matrix, Vector
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(Path(__file__).parent))
from character_art import studio_camera

folder=root/'ArtSource/Characters/SK_CastleGuard'
bpy.ops.wm.open_mainfile(filepath=str(folder/'SK_CastleGuard.blend'))
scene=bpy.context.scene
rig=bpy.data.objects['SK_CastleGuard']
bpy.data.objects['CastleGuard_FieldArmor'].hide_render=True
with bpy.data.libraries.load(str(root/'ArtSource/Weapons/SM_IronSword/SM_IronSword.blend')) as (src,dst):
    dst.objects=['SM_IronSword']
sword=dst.objects[0]; scene.collection.objects.link(sword)
camera=studio_camera(scene)
scene.cycles.samples=16
scene.render.resolution_percentage=80
material=bpy.data.objects['CastleGuard_Armor'].data.materials[0]
color=next(n for n in material.node_tree.nodes if n.type=='TEX_IMAGE' and 'BaseColor' in n.image.name)
views=[
    ('','TeamB','Idle',15,(2.3,5.2,1.56),(0,.12,.99),2.27),
    ('Blue','TeamA','Brace',24,(-2.2,5.3,1.62),(0,.12,1.0),2.3),
    ('Detail','TeamB','Idle',20,(-1.5,4.6,1.88),(0,0,1.51),.99),
    ('Back','TeamB','Idle',35,(-2.2,-4.8,1.7),(0,0,1),2.3),
    ('Run','TeamA','March',9,(2.7,4.7,1.8),(0,.12,.98),2.3),
    ('Attack','TeamB','Cleave',28,(3.4,4.0,1.83),(0,.28,1),2.5)]
if '--motion' in sys.argv:
    folder=root/'.utmp/guard-motion'
    folder.mkdir(exist_ok=True,parents=True)
    scene.render.resolution_percentage=42
    scene.cycles.samples=6
    views=[(f'{frame:02d}','TeamB','Cleave',frame,(3.4,4.0,1.83),(0,.20,1),2.7)
           for frame in range(1,44,2)]
for suffix,team,clip,frame,eye,target,size in views:
    color.image=bpy.data.images.load(str(root/f'Assets/Art/Textures/Characters/CastleGuard/T_CastleGuard_{team}_BaseColor.png'),check_existing=True)
    act=bpy.data.actions['AN_CastleGuard_'+clip]
    rig.animation_data.action=act; rig.animation_data.action_slot=act.slots[0]
    scene.frame_set(frame)
    hand=rig.pose.bones['RightHand']
    sword.matrix_world=hand.matrix @ hand.bone.matrix_local.inverted() @ Matrix.Translation((.849,.022,1.42)) @ Matrix.Rotation(math.pi/2,4,'X') @ Matrix.Scale(.85,4)
    camera.location=eye
    camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.ortho_scale=size
    scene.render.filepath=str(folder/f'CastleGuardPreview{suffix}.png')
    bpy.ops.render.render(write_still=True)
