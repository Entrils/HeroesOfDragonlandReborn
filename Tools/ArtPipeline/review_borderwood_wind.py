"""Offline motion study of the battlefield meshes. Blender -b -P THIS -- ROOT [--draft]."""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
draft = '--draft' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
animated, sources = [], {}


def smooth(a,b,x):
    u = np.clip((x-a)/(b-a),0,1)
    return u*u*(3-2*u)


def gust(x,z,t):
    eddy = -.16*x+.31*z-.73*t
    front = .39*x+.115*z-1.45*t
    return .26+.74*smooth(-.55,1.12,np.sin(front+.57*np.sin(eddy))+.28*np.cos(eddy))


def plant(kind, x,y,z=0, angle=0, scale=1, moving=True):
    folder = {'AF':'AncientForest','BS':'Biomes','FR':'FortressRuins'}[kind[:2]]
    name = 'SM_'+kind
    if name not in sources:
        path = root/'ArtSource/Environment'/folder/(name+'.blend')
        with bpy.data.libraries.load(str(path)) as (_,load):
            load.objects = [name+'_LOD0']
        sources[name] = load.objects[0].data
    mesh = sources[name].copy() if moving else sources[name]
    obj = bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    obj.location = x,y,z
    obj.rotation_euler.z = angle
    obj.scale = (scale,)*3
    if not moving:
        return obj
    rest = np.empty(len(mesh.vertices)*3,dtype=np.float32)
    mesh.vertices.foreach_get('co',rest)
    rest = rest.reshape(-1,3)
    u,v,h = rest.T
    c,s = math.cos(angle),math.sin(angle)
    wx,wz = x+scale*(u*c-v*s),y+scale*(u*s+v*c)
    leaf = np.zeros_like(h)
    cloth = np.zeros(len(h),bool)
    for face in mesh.polygons:
        slot = mesh.materials[face.material_index].name
        if 'OldCloth' in slot:
            cloth[list(face.vertices)] = True
        if 'Leaves' in slot:
            for loop in face.loop_indices:
                leaf[mesh.loops[loop].vertex_index] = mesh.uv_layers.active.data[loop].uv.y
    def deform(t):
        p = rest.copy()
        if cloth.any():
            q = np.clip(np.abs(u)/1.18,0,1)
            g = gust(x,y,t)
            phase = x*.57+y*.31+8.4*q-t*5.6+1.65*(2.9-h)
            fold = np.sin(phase)+.29*np.sin(phase*1.84+t*.85+2.3*h)
            strength = (.34+.66*g)*q*cloth
            p[:,0] -= strength*.082*u*(.76+.24*np.cos(phase))
            p[:,1] += strength*(.146*fold+.048*g)
            p[:,2] += strength*(.043*np.sin(.68*phase)-.082*(1-g))
        else:
            g = gust(wx,wz,t)
            wave = 1.64*wx+.51*wz-4.28*t
            ripple = np.sin(4.3*wx+2.6*(h*scale+z)-3.2*wz-7.6*t)
            if 'Tree' in kind:
                crown = smooth(2.35,7.05,h)
                branch = np.sin(.73*wave+.86*h)
                tip = leaf*smooth(.015,.15,h)
                bend = crown*g*(.131+.068*branch)
                bend += g*(tip*(.019+.013*ripple)+(1-smooth(.55,1.2,h))*smooth(.015,.36,h)*.048*(leaf>0))
                side = crown*g*.044*np.cos(.52*wave+.29*h)+tip*g*.015*np.cos(wave+3.4*h)
                drop = -.027*crown*g*(1+.6*branch)+tip*g*.029*ripple
            else:
                flex = smooth(.012,.33,h)*.107 if 'Grass' in kind else smooth(.026,.75,h)*.086
                bend = flex*g*(.69+.33*np.sin(wave)+.16*ripple)
                side = flex*g*.21*np.cos(wave*.8)
                drop = -bend*bend/np.maximum(2*h,.08)
            dx,dz = bend-.24*side,.24*bend+side
            p[:,0] += (dx*c+dz*s)/scale
            p[:,1] += (dz*c-dx*s)/scale
            p[:,2] += drop/scale
        mesh.vertices.foreach_set('co',p.ravel())
        mesh.update()
    animated.append(deform)
    return obj


# Low camera on the verge, then a close view through the moving crown.
for i in range(-2,3):
    for j in range(-1,4):
        plant('AF_ForestFloorTile',4*i,4*j,moving=False)
flag = plant('BS_ShatteredStandard',.12,.13,angle=.28)
for mat in flag.data.materials:
    if 'OldCloth' in mat.name:
        mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value = (.14,.32,.53,1)
plant('AF_TreeAncient01',-1.63,.54,angle=.4)
plant('AF_TreeAncient02',2.8,3.9,angle=1.1)
plant('AF_DeadTree02',-4.3,5.3,angle=1.9)
plant('AF_DistantTreeline',0,10.9,-.17,moving=False)
plant('FR_RuinedArch',1.65,6.15,-.18,angle=-.2,moving=False)
plant('AF_RuinPillar01',-3.4,2.65,moving=False)
plant('AF_Rock01',1.94,.73,-.28,scale=.72,moving=False)
plant('AF_Bush01',1.29,-.18)
plant('AF_Bush02',-1.42,-.82)
for i,(x,y) in enumerate([(-1.04,-1.96),(-.42,-1.75),(.21,-1.84),(.82,-1.98),
                          (1.28,-1.15),(-.68,-.55),(.74,-.61),(-1.38,-1.72)]):
    plant('AF_GrassClump0'+str(i%2+1),x,y,.005,angle=i*1.17)

scene.world = bpy.data.worlds.new('Dusk')
scene.world.use_nodes = True
nodes = scene.world.node_tree.nodes
env = nodes.new('ShaderNodeTexEnvironment')
env.image = bpy.data.images.load(str(root/'Assets/Art/Environment/Resources/BorderwoodDusk.exr'))
scene.world.node_tree.links.new(env.outputs[0],nodes['Background'].inputs[0])
nodes['Background'].inputs[1].default_value = .78
bpy.ops.object.light_add(type='SUN')
sun = bpy.context.object
sun.rotation_euler = Vector((.8,.48,-.66)).to_track_quat('-Z','Y').to_euler()
sun.data.energy,sun.data.color,sun.data.angle = 4.4,(1,.76,.43),.13
bpy.ops.object.camera_add()
cam = scene.camera = bpy.context.object
scene.render.engine = 'CYCLES'
scene.cycles.samples = 2 if draft else 5
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 1
scene.cycles.use_animated_seed = False
scene.render.use_persistent_data = True
scene.render.resolution_x,scene.render.resolution_y = 896,504
scene.render.resolution_percentage = 75 if draft else 100
scene.render.fps = 20
scene.frame_start,scene.frame_end = 1,100
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.view_settings.exposure = .5


def animate(scene):
    t = (scene.frame_current-1)/scene.render.fps
    for deform in animated:
        deform(t)
    if t < 2.0:
        pos,target,lens = (-.77,-3.19,.51),(.83,-1.12,.26),42
    elif t < 3.5:
        pos,target,lens = (-.82,-3.25,4.66),(-1.39,.54,5.21),42
    else:
        pos,target,lens = (1.89,-3.42,2.19),(.59,.22,2.46),51
    cam.location = pos
    cam.rotation_euler = (Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens = lens


bpy.app.handlers.frame_change_pre.append(animate)
if draft:
    for frame in [1,43,75]:
        scene.frame_set(frame)
        scene.render.filepath = str(root/f'.utmp/breeze_{frame}.png')
        bpy.ops.render.render(write_still=True)
else:
    scene.render.image_settings.media_type = 'VIDEO'
    scene.render.image_settings.file_format = 'FFMPEG'
    scene.render.ffmpeg.format = 'MPEG4'
    scene.render.ffmpeg.codec = 'H264'
    scene.render.ffmpeg.constant_rate_factor = 'HIGH'
    scene.render.filepath = str(root/'Documentation/ArtDirection/BorderwoodWind.mp4')
    bpy.ops.render.render(animation=True)
bpy.app.handlers.frame_change_pre.remove(animate)
