"""Build the Cathedral Warden on the shared humanoid armature. +Y faces forward.
Run paint_castle_guard_teams.py first, then run this script in background Blender.
"""
import math
from pathlib import Path
import sys
import bpy
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(Path(__file__).resolve().parent))
from fortress_armour import Skin, atlas_material, steel, edge, brass, mail, hide, wool, dark, quilt
from castle_guard_motion import author
from export_fbx import export_collection

bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/SK_PrototypeHumanoid/SK_PrototypeHumanoid.blend'))
collection=bpy.data.collections['EXPORT']
rig=next(o for o in collection.objects if o.type=='ARMATURE')
rig.name='SK_CastleGuard'
rig.data.name='CastleGuardSkeleton'
rig.animation_data_clear()
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
author(rig, ROOT)
for o in list(collection.objects):
    if o.type=='MESH':
        bpy.data.objects.remove(o,do_unlink=True)

material=atlas_material('Warden etched plate atlas', ROOT/'Assets/Art/Textures/Characters/CastleGuard','T_CastleGuard')

def build(near):
    s=Skin(near,rig,collection,material)
    shell=s.shell
    # Deep, pointed cuirass with a raised medial keel, half-plackart and floating faulds.
    bell=[.74,.94,1,.99,.96,.91,.85,.77,.42]
    shell('Chest',steel,(0,0,1.323),(.284,.179,.172),flutes=12,point=.062,shape=[.57,.79,.93,1,1,.99,.90,.70,.38])
    shell('Chest',quilt,(0,-.015,1.413),(.303,.142,.089),flutes=24)
    for sign in (-1,1):
        def breast(points):
            return [(sign*x,.012+.186*math.sqrt(max(.08,1-(x/.295)**2)),z) for x,z in points]
        # Layered raven vanes meet at a central heraldic spearhead.
        for i in range(4):
            x=.019+i*.019; z=1.293+i*.036
            rim=breast([(x,z),(x+.043,z+.018),(.208+i*.007,z+.074),(.176+i*.012,z+.025),(x+.018,z-.032)])
            s.plaque('Chest',steel,rim,(sign*(x+.035),rim[1][1]+.010,z+.012),(brass,.0018))
        for x,z in [( .084,1.366),(.134,1.391),(.191,1.423)]:
            cx,cy,cz=breast([(x,z)])[0]
            shell('Chest',brass,(cx,cy+.003,cz),(.006,.004,.006),detail=.27)
        for i in range(3):
            t=np.linspace(0,1,40 if near else 15)
            path=np.stack((sign*(.018+.182*t),.18-.065*t*t-.009*i,
                           1.332+.097*t-.022*i+.022*np.sin(np.pi*t)),axis=-1)
            s.wire('Chest',brass if i==0 else edge,path,.0028 if i==0 else .004)
    shell('Spine',steel,(0,.005,1.159),(.216,.15,.116),flutes=14,point=.045,shape=bell)
    s.plaque('Chest',edge,[(0,.155,1.474),(.025,.19,1.373),(.016,.197,1.314),
        (0,.157,1.244),(-.016,.197,1.314),(-.025,.19,1.373)],(0,.216,1.355),(brass,.003))
    for sign in (-1,1):
        x=sign*.212
        # Round besagews sit over the moving opening between chest and arm.
        theta=np.linspace(0,math.tau,48,endpoint=False)
        rim=[(x+.051*math.cos(a),.118-.011*sign*math.cos(a),1.348+.060*math.sin(a)) for a in theta]
        s.plaque('Chest',steel,rim,(x,.163,1.348),(edge,.004))
        for k in range(8):
            a=k*math.tau/8
            s.wire('Chest',brass,[(x+.044*math.cos(a),.128-.009*sign*math.cos(a),1.348+.051*math.sin(a)),
                   (x+.014*math.cos(a+.25),.156,1.348+.016*math.sin(a+.25))],.0021)
        shell('Chest',brass,(x,.165,1.348),(.011,.008,.011),detail=.45)
    for i in range(4):
        shell('Hips' if i>1 else 'Spine',steel,(0,0,1.094-i*.042),(.201+i*.010,.143+i*.004,.040),flutes=18,point=.032,shape=bell)
    shell('Hips',hide,(0,0,1.025),(.222,.16,.026),shape=bell)
    shell('Hips',brass,(.02,.16,1.024),(.032,.015,.029),flutes=6)
    # Back mantle, front split heraldic skirt and articulated plate tassets.
    shell('Chest',wool,(0,-.041,1.36),(.29,.169,.145),arc=3.45,offset=math.pi,shape=[1,1,.98,.90,.8,.68,.44],flutes=18)
    # Split, pleated watch cloak. A fixed air gap behind the calves clears the march.
    for sign in (-1,1):
        u,v=np.meshgrid(np.linspace(0,1,101 if near else 29),np.linspace(0,1,58 if near else 17))
        angle=.06+u*(1.71+.25*v)
        flute=.014*np.cos(angle*21+v*1.6)+.006*np.cos(angle*37-v*2.7)
        width=.34-.12*v+.075*np.sin(np.pi*v)
        px=sign*(width+flute)*np.sin(angle)
        py=-(.266-.13*v+flute)*np.cos(angle)-.115*(1-v)
        pz=.47+v*1.005+.065*(1-v)**3*np.cos(angle*8)-.115*(1-v)*u
        cloth=np.stack((px,py,pz),axis=-1)
        s.grid('Spine',quilt,cloth if sign>0 else cloth[:,::-1],u,v)
        lining=cloth.copy()
        lining[:,:,1]+=.001
        s.grid('Spine',quilt,lining[:,::-1] if sign>0 else lining,u,v)
        s.wire('Spine',hide,cloth[0],.004,8)
    # Layered iron-grey pelt pinned at the left shoulder. Each lock tapers and
    # sweeps over the next row; the undercollar closes the base at grazing angles.
    shell('LeftUpperArm',quilt,(-.257,0,1.475),(.141,.174,.144),axis=-1,flutes=18)
    rng=np.random.default_rng(921)
    for row in range(5):
        for i in range(22 if near else 13):
            angle=(i+.45*(row%2))*math.tau/(22 if near else 13)
            tangent=np.array((0,-math.sin(angle),math.cos(angle)))
            radial=np.array((0,math.cos(angle),math.sin(angle)))
            base=np.array((-.184-.035*row,0,1.453))+radial*(.143+.032*np.sin((row+1)*.52))
            u,v=np.meshgrid(np.linspace(0,1,11 if near else 6),np.linspace(0,1,13 if near else 6))
            width=(.018+.006*rng.random())*(.8+.32*np.sin(np.pi*v))*(1-v**2)+.0001
            p=base+tangent*((u-.5)*2*width+.012*v**2)[:,:,None]
            p+=radial*(.010*np.sin(np.pi*u)*(1-v)+.014*np.sin(np.pi*v)-.02*v**2)[:,:,None]
            p[:,:,0]-=v*(.068+rng.random()*.022)
            p[:,:,2]-=v**2*.025
            s.grid('LeftUpperArm',quilt,p[:,::-1],u,v)
    shell('Hips',quilt,(0,0,.853),(.23,.144,.144),flutes=28,shape=bell)
    for sign in (-1,1):
        side='Right' if sign==1 else 'Left'
        leg=side+'UpperLeg'; shin=side+'LowerLeg'; foot=side+'Foot'
        shell(leg,wool,(sign*.081,.035,.765),(.098,.143,.179),arc=2.3,point=.049,flutes=9,shape=[.80,.87,.94,.98,1,.98,.9])
        shell(leg,quilt,(sign*.118,0,.715),(.103,.111,.202),flutes=14)
        shell(leg,steel,(sign*.125,.004,.698),(.10,.110,.148),flutes=9,point=.035)
        for i in range(4):
            shell(leg,steel,(sign*(.15+i*.005),.015,.924-.039*i),(.115,.145,.042),
                  offset=-sign*.48,arc=3.8,shape=bell,flutes=12,point=.034)
        shell(shin,quilt,(sign*.11,0,.324),(.078,.08,.205))
        shell(shin,hide,(sign*.11,0,.28),(.064,.071,.232),shape=[.74,.81,.94,1,.97,.9,.81])
        shell(shin,steel,(sign*.11,0,.311),(.080,.093,.194),flutes=8,point=.026)
        shell(shin,steel,(sign*.118,.045,.528),(.103,.093,.075),flutes=8,point=.047)
        shell(shin,brass,(sign*.205,.03,.537),(.013,.026,.026))
        s.plaque(shin,steel,[(sign*x,y,z) for x,y,z in
             [(.113,.136,.611),(.188,.082,.55),(.171,.086,.502),(.113,.105,.445),(.054,.095,.512),(.048,.1,.547)]],
             (sign*.12,.153,.535),(edge,.003))
        s.plaque(shin,steel,[(sign*x,y,z) for x,y,z in
             [(.111,.083,.466),(.161,.069,.426),(.144,.063,.20),(.112,.064,.125),(.083,.064,.214),(.064,.073,.429)]],
             (sign*.11,.11,.343),(brass,.0017))
        shell(foot,hide,(sign*.11,.068,.071),(.084,.159,.062),shape=bell)
        for i in range(5):
            shell(foot,steel,(sign*.11,.019+.041*i,.105-i*.009),(.086-.003*i,.074,.047),flutes=6,shape=bell)
        upper=side+'UpperArm'; lower=side+'LowerArm'; hand=side+'Hand'
        shell(upper,quilt,(sign*.37,0,1.42),(.093,.089,.147),axis=sign,flutes=14)
        shell(upper,steel,(sign*.402,0,1.42),(.094,.099,.100),axis=sign,flutes=10)
        # Oversized domed shoulder with scalloped, overlapping spaulders.
        shell(upper,steel,(sign*.246,0,1.451),(.158,.176,.134),axis=sign,flutes=12,shape=[.17,.77,.94,1,1,.94,.83,.62,.24])
        shell(upper,quilt,(sign*.214,0,1.431),(.135,.15,.127),axis=sign,flutes=20)
        for i in range(3):
            shell(upper,edge if i==0 else steel,(sign*(.299+.040*i),0,1.44),(.151-.013*i,.162-.013*i,.042),
                  axis=sign,flutes=12,shape=bell)
        for i in range(3):
            x=.185+.041*i
            s.plaque(upper,steel,[(sign*x,.063,1.55),(sign*(x+.035),.037,1.598-i*.015),
                (sign*(x+.094),.084,1.534-i*.014),(sign*(x+.078),.141,1.467-i*.014),
                (sign*(x+.028),.158,1.432-i*.008)],(sign*(x+.046),.148,1.516-i*.014),(brass,.0021))
        for i in range(5):
            a=.33+i*.55
            shell(upper,brass,(sign*.285,.16*math.cos(a),1.45+.145*math.sin(a)),(.008,.010,.009),detail=.3)
        shell(lower,hide,(sign*.514,0,1.42),(.08,.08,.071),axis=sign)
        shell(lower,quilt,(sign*.648,0,1.42),(.061,.060,.145),axis=sign,flutes=16)
        shell(lower,steel,(sign*.52,-.043,1.42),(.102,.072,.077),axis=sign,flutes=8)
        shell(lower,steel,(sign*.646,0,1.42),(.084,.079,.13),axis=sign,flutes=9,shape=bell)
        shell(lower,brass,(sign*.746,0,1.42),(.055,.058,.013),axis=sign,shape=bell)
        shell(hand,hide,(sign*.818,.004,1.418),(.047,.043,.063),axis=sign)
        shell(hand,steel,(sign*.811,-.026,1.418),(.048,.025,.052),axis=sign,flutes=5)
        for i in range(4):
            z=1.447-i*.017
            s.wire(hand,edge,[(sign*.837,-.013,z),(sign*.857,-.009,z),(sign*.875,.008,z),
                               (sign*.869,.029,z-.003),(sign*.851,.036,z-.004)],.011,12 if near else 6)
        s.wire(hand,steel,[(sign*.79,.016,1.447),(sign*.806,.044,1.459),(sign*.835,.042,1.453)],.015)
    # Great helm: dark inner coif, overhanging brow and pointed bevor enclosing a real ocular gap.
    shell('Neck',mail,(0,0,1.493),(.128,.119,.084),flutes=20)
    shell('Chest',steel,(0,0,1.484),(.179,.149,.061),shape=bell,point=.038)
    shell('Head',dark,(0,.006,1.685),(.130,.131,.161))
    shell('Head',steel,(0,-.004,1.797),(.146,.159,.080),flutes=10,
          shape=[.95,1,.99,.94,.87,.73,.58,.36,.015])
    shell('Head',steel,(0,.012,1.626),(.14,.155,.077),flutes=10,point=.055,
          shape=[.54,.72,.83,.92,.97,.99,1,.995,.982])
    # Pitched visor cheeks and swept brow frame a recessed, uninterrupted ocular.
    for sign in (-1,1):
        t=np.linspace(0,1,50 if near else 18)
        def mask(points):
            return [(sign*x,y,z) for x,y,z in points]
        s.plaque('Head',steel,mask([(0,.195,1.676),(.049,.170,1.700),(.117,.111,1.706),
                (.143,.033,1.700),(.130,.061,1.620),(.075,.115,1.590),(0,.141,1.563)]),
                (sign*.044,.187,1.652),(edge,.0029))
        s.plaque('Head',steel,mask([(0,.158,1.849),(.065,.139,1.817),(.134,.075,1.759),
                (.145,.035,1.722),(.106,.111,1.724),(.054,.158,1.724),(0,.194,1.699)]),
                (sign*.032,.180,1.753),(edge,.003))
        for i in range(5):
            x=.016+i*.012; y=.192-abs(x-.032)*.39
            s.wire('Head',dark,mask([(x,y,1.664+.003*i),(x+.004,y-.004,1.648+.002*i),
                                     (x+.006,y-.012,1.627+.002*i)]),.0026,8)
        shell('Head',brass,(sign*.137,.017,1.709),(.012,.019,.019),detail=.5)
    s.plaque('Head',edge,[(-.013,.133,1.832),(0,.008,1.906),(.013,.133,1.832),
              (.012,.166,1.761),(0,.196,1.684),(-.012,.166,1.761)],(0,.175,1.799),(brass,.002))
    # Interlocking round-section mail in the exposed aventail and below the faulds.
    for bone,z,rx,ry,rows in [('Neck',1.538,.129,.124,5),('Hips',.913,.221,.151,8)]:
        for j in range(rows):
            count=68 if bone=='Hips' else 46
            if not near and j%2:
                continue
            for i in range(count):
                a=(i+.5*(j%2))*math.tau/count
                angle=np.linspace(0,math.tau,24 if near else 8)
                rad=np.array((math.cos(a),math.sin(a),0))
                tan=np.array((-math.sin(a),math.cos(a),0))
                span=tan*.86+rad*(.5 if (j+i)%2 else -.5)
                center=np.array(((rx+j*.0017)*rad[0],(ry+j*.0017)*rad[1],z-j*.009))
                path=center+np.cos(angle)[:,None]*span*.012+np.sin(angle)[:,None]*np.array((0,0,.008))
                s.wire(bone,mail,path,.0021 if near else .0033,10 if near else 4)
    return s.finish('CastleGuard_Armor' if near else 'CastleGuard_FieldArmor')

assert build(True)>=500000
build(False)
bpy.context.preferences.filepaths.save_version=0
source=ROOT/'ArtSource/Characters/SK_CastleGuard/SK_CastleGuard.blend'
for image in bpy.data.images:
    if image.filepath:
        image.filepath=bpy.path.relpath(bpy.path.abspath(image.filepath),start=str(source.parent))
bpy.ops.wm.save_as_mainfile(filepath=str(source),compress=True,relative_remap=False)
export_collection(ROOT/'Assets/Art/Characters/Models/SK_CastleGuard.fbx',bake_animation=False)
