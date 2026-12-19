"""Forge the two fortress sovereigns on the production humanoid skeleton.
Run paint_fortress_kings.py first. Blender options: --team TeamA|TeamB, --no-preview.
"""
import argparse
import math
from pathlib import Path
import sys
import bpy
import numpy as np
from mathutils import Quaternion, Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(Path(__file__).resolve().parent))
from fortress_armour import Skin, atlas_material, steel, edge, brass, mail, hide, wool, quilt
from character_art import studio_camera
from export_fbx import export_collection

TAU = math.tau
GEM = 14
BELL = [.83,.99,1,.97,.94,.87,.79,.69,.45]


def oval_path(radius_x,radius_y,z,center_y=0,samples=81):
    a=np.linspace(0,TAU,samples)
    return np.stack((radius_x*np.cos(a),center_y+radius_y*np.sin(a),z+0*a),axis=-1)


def gem(s,bone,center,radius):
    x,y,z=center
    s.shell(bone,brass,(x,y-.003,z),(radius*1.27,radius*.53,radius*1.46),detail=.50)
    # Eight cut facets around a slightly offset table.
    a=np.linspace(0,TAU,9)
    u,v=np.meshgrid(np.linspace(0,1,9),[0,.36,1])
    r=np.array([1,.86,.27])[:,None]
    p=np.stack((x+radius*np.cos(a)*r,y+radius*(.07+.8*v),z+radius*1.16*np.sin(a)*r),axis=-1)
    s.grid(bone,GEM,p[:,::-1],u,v)
    s.plaque(bone,GEM,list(p[-1,:-1]),(x,y+.91*radius,z))


def cloth(s,blue):
    # A cathedral train, split down the spine, with a visibly lined inner face.
    for sign in (-1,1):
        u,v=np.meshgrid(np.linspace(0,1,124 if s.near else 24),np.linspace(0,1,86 if s.near else 18))
        a=.025+u*(1.79+.30*v)
        fold=np.sin(a*(28 if blue else 22)+2.1*v+.55*np.sin(v*4))*(.012+.012*(1-v))
        spread=.377-.16*v+.09*np.sin(math.pi*v)
        x=sign*(spread+fold)*np.sin(a)
        y=-(.33-.198*v+fold)*np.cos(a)-.17*(1-v)**1.5
        z=.15+1.36*v+.071*(1-v)**3*np.cos(a*8)-.055*u
        p=np.stack((x,y,z),axis=-1)
        s.grid('Spine',wool,p if sign>0 else p[:,::-1],u,v)
        inner=p.copy();inner[:,:,1]+=.0025
        s.grid('Spine',quilt,inner[:,::-1] if sign>0 else inner,u,v)
        for row in (0,2 if s.near else 1):
            s.wire('Spine',brass,p[row],.0026,8)
        s.wire('Spine',brass,p[:,-1],.003,8)
        # Hanging heraldic orphreys occupy the space between the tassets.
        u,v=np.meshgrid(np.linspace(0,1,62 if s.near else 15),np.linspace(0,1,73 if s.near else 18))
        x=sign*(.008+u*(.110+.02*v)+(1-v)*.019)
        y=.139+.025*(1-v)+.027*np.sin(np.pi*v)+.013*np.cos(u*11+v)
        z=.43+.53*v+.055*np.abs(u-.48)*(1-v)
        p=np.stack((x,y,z),axis=-1)
        bone=('Right' if sign==1 else 'Left')+'UpperLeg'
        s.grid(bone,wool,p[:,::-1] if sign==1 else p,u,v)
        for col in (0,-1):
            s.wire(bone,brass,p[:,col],.0026,8)


def royal_mail(s):
    # Individual alternate-lean links in the gorget, skirt and elbow gussets.
    for bone,center,rx,ry,rows,count in [
        ('Chest',(0,0,1.551),.13,.124,7,56),
        ('Hips',(0,0,.958),.236,.151,12,86),
        ('RightLowerArm',(.516,0,1.453),.067,.073,7,34),
        ('LeftLowerArm',(-.516,0,1.453),.067,.073,7,34)]:
        for j in range(0,rows,1 if s.near else 2):
            for i in range(count):
                a=(i+.5*(j%2))*TAU/count
                c=np.array(center)+np.array(((rx+.0011*j)*math.cos(a),(ry+.0011*j)*math.sin(a),-.009*j))
                angle=np.linspace(0,TAU,30 if s.near else 8)
                tangent=np.array((-math.sin(a),math.cos(a),0))*.89
                lean=np.array((math.cos(a),math.sin(a),0))*(.46 if (i+j)%2 else -.46)
                path=c+.011*np.cos(angle)[:,None]*(tangent+lean)+np.outer(np.sin(angle),(0,0,.0078))
                s.wire(bone,mail,path,.0021 if s.near else .003,12 if s.near else 4)


def mantle(s,blue):
    """Groom tapered locks along a shaped collar, over a continuous lining."""
    rng=np.random.default_rng(625 if blue else 872)
    def point(a,t):
        x=(.122+.196*t)*np.cos(a)
        y=(.115+.092*t)*np.sin(a)-.009
        z=1.542+.022*np.sin(np.pi*t)-t*(.048+.073*np.sin(a)**2)
        if not blue:
            z+=.051*np.maximum(-np.sin(a),0)*(1-t)
        return np.stack((x,y,z),axis=-1)
    u,v=np.meshgrid(np.linspace(0,1,145 if s.near else 41),np.linspace(0,1,24 if s.near else 9))
    bed=point(TAU*u,v)
    s.grid('Chest',quilt,bed[:,::-1],u,v,tile=6)
    rows,count=(6,73) if s.near else (4,43)
    u,v=np.meshgrid(np.linspace(0,1,10 if s.near else 5),np.linspace(0,1,13 if s.near else 6))
    for row in range(rows):
        for i in range(count):
            angle=TAU*(i+.48*(row%2)+rng.uniform(-.12,.12))/count
            start=row/rows
            sweep=rng.uniform(-.038,.038)
            width=(.77*TAU/count)*(1-v**1.8)
            a=angle+(u-.5)*width+sweep*v
            t=start+v*(1.9+rng.uniform(-.1,.4))/rows
            p=point(a,t)
            p[:,:,2]+=.008+.008*np.sin(np.pi*u)*(1-v)-.017*v*v
            s.grid('Chest',quilt,p[:,::-1],u,v,tile=6)
    for sign in (-1,1):
        gem(s,'Chest',(sign*.189,.157,1.464),.014)


def regalia(s,blue):
    shell=s.shell
    shell('Hips',quilt,(0,0,.91),(.225,.151,.139),flutes=26)
    shell('Spine',steel,(0,0,1.137),(.246,.161,.155),flutes=14,shape=BELL)
    shell('Chest',steel,(0,-.003,1.323),(.30 if blue else .322,.190,.174),
          flutes=10 if blue else 16,shape=[.57,.79,.94,.99,1,.96,.85,.67,.40],point=.069)
    shell('Chest',quilt,(0,-.021,1.426),(.288,.16,.098),flutes=19)
    for i in range(5):
        shell('Spine' if i<2 else 'Hips',steel,(0,0,1.13-.041*i),
              (.219+.0065*i,.158+.003*i,.040),shape=BELL,flutes=16,point=.047)
    shell('Hips',hide,(0,0,.979),(.247,.178,.025),shape=BELL)
    gem(s,'Hips',(0,.181,.98),.029)
    # Convex sagittal ridge down the breastplate.
    s.plaque('Chest',edge,[(0,.158,1.478),(.043,.192,1.386),(.024,.199,1.294),
        (0,.156,1.176),(-.024,.199,1.294),(-.043,.192,1.386)],(0,.222,1.348),(brass,.003))
    for sign in (-1,1):
        for i in range(5):
            z=1.255+.034*i
            def front(x,z):
                return (sign*x,.012+.195*math.sqrt(max(.06,1-(x/.308)**2)),z)
            if blue:
                outline=[front(.024,z),front(.105,z+.041),front(.231,z+.083),
                         front(.184,z+.029),front(.078,z-.018)]
            else:
                outline=[front(.031,z+.025),front(.21,z+.073),front(.244,z+.032),
                         front(.167,z+.031),front(.072,z-.033)]
            peak=list(front(.103,z+.022));peak[1]+=.016
            s.plaque('Chest',steel,outline,peak,(brass,.002))
        # The collar of office follows a catenary from the clavicle to the sternum.
        t=np.linspace(0,1,60 if s.near else 19)
        path=np.stack((sign*(.015+.212*t),.211-.078*t**1.8,1.345+.120*t**1.55),axis=-1)
        s.wire('Chest',brass,path,.0035,10)
        for k in range(10):
            t=(k+.5)/10
            c=np.array((sign*(.015+.212*t),.211-.078*t**1.8,1.345+.120*t**1.55))
            angle=np.linspace(0,TAU,22 if s.near else 9)
            p=c+np.outer(np.cos(angle),(sign*.011,-.003,.005))+np.outer(np.sin(angle),(0,.003,.008))
            s.wire('Chest',brass,p,.002,8)
        for i in range(3):
            s.shell('Chest',edge,(sign*(.19+.016*i),.106-.013*i,1.459),
                    (.020,.022,.018),flutes=6,detail=.45)
    gem(s,'Chest',(0,.222,1.342),.029 if blue else .034)
    shell('Chest',steel,(0,0,1.48),(.188,.166,.064),shape=BELL,point=.043,flutes=9)
    s.wire('Chest',brass,oval_path(.159,.144,1.522),.004,10)
    cloth(s,blue)


def limbs(s,blue):
    for side,sign in [('Left',-1),('Right',1)]:
        up=side+'UpperArm'; lo=side+'LowerArm'; hand=side+'Hand'
        thigh=side+'UpperLeg'; shin=side+'LowerLeg'; foot=side+'Foot'
        s.shell(up,quilt,(sign*.36,0,1.419),(.089,.092,.158),axis=sign,flutes=17)
        s.shell(up,steel,(sign*.397,0,1.425),(.103,.111,.098),axis=sign,flutes=9)
        s.shell(up,steel,(sign*.264,-.002,1.458),(.171,.184,.146),axis=sign,
                flutes=13 if blue else 7,shape=[.18,.74,.92,1,1,.95,.83,.68,.22])
        for i in range(4):
            s.shell(up,steel,(sign*(.304+.032*i),0,1.451),(.158-i*.011,.171-i*.012,.039),
                    axis=sign,shape=BELL,flutes=12,point=.02)
        # Silver leaf-shaped wings vs a jagged, upswept bronze bevor on the shoulder.
        for i in range(5):
            x=.177+.032*i
            high=1.585+.032*math.sin(i*.72) if blue else 1.605+.014*i
            p=[(sign*x,.089,1.521),(sign*(x+.021),.04,high),
               (sign*(x+.073),.083,high-.029),(sign*(x+.077),.147,1.481),
               (sign*(x+.047),.164,1.431)]
            s.plaque(up,edge if i==0 else steel,p,(sign*(x+.042),.153,1.534),(brass,.0028))
        s.shell(lo,hide,(sign*.639,0,1.42),(.067,.07,.155),axis=sign,shape=BELL)
        s.shell(lo,steel,(sign*.526,-.025,1.429),(.103,.093,.083),axis=sign,flutes=8)
        s.shell(lo,steel,(sign*.65,0,1.42),(.088,.082,.128),axis=sign,flutes=11,shape=BELL)
        for x,r in [(.587,.083),(.738,.061)]:
            s.shell(lo,brass,(sign*x,0,1.42),(r,r,.01),axis=sign,shape=BELL,detail=.65)
        s.shell(hand,hide,(sign*.82,.001,1.416),(.047,.046,.066),axis=sign)
        s.shell(hand,steel,(sign*.819,-.028,1.424),(.045,.03,.055),axis=sign,flutes=5)
        for i in range(4):
            z=1.446-i*.017
            s.wire(hand,edge,[(sign*.836,-.018,z),(sign*.860,-.010,z),(sign*.875,.009,z),
                              (sign*.869,.031,z-.004),(sign*.852,.039,z-.008)],.0105)
        s.wire(hand,steel,[(sign*.792,.018,1.447),(sign*.815,.047,1.457),(sign*.842,.038,1.448)],.014)
        s.shell(thigh,quilt,(sign*.113,0,.731),(.104,.12,.205),flutes=20)
        s.shell(thigh,steel,(sign*.119,.007,.713),(.112,.118,.165),flutes=10,point=.04)
        for i in range(5):
            s.shell(thigh,steel,(sign*(.15+.003*i),.005,.94-i*.038),
                    (.124,.152,.04),arc=3.9,offset=-sign*.51,flutes=12,shape=BELL,point=.035)
        s.shell(shin,hide,(sign*.11,0,.30),(.071,.077,.22),shape=BELL)
        s.shell(shin,steel,(sign*.11,0,.314),(.085,.096,.192),flutes=9)
        s.shell(shin,steel,(sign*.11,.026,.528),(.097,.10,.079),flutes=8,point=.038)
        for z,h in [(.536,.079),(.321,.164)]:
            x=sign*.11
            s.plaque(shin,steel,[(x,.105,z+h),(x+.063,.067,z+.025),(x+.034,.078,z-h*.63),
                     (x,.102,z-h),(x-.043,.076,z-h*.51),(x-.063,.065,z+.026)],
                     (x,.143 if h<.1 else .114,z),(brass,.0023))
        s.shell(foot,hide,(sign*.11,.072,.077),(.087,.166,.069),shape=BELL)
        for i in range(5):
            s.shell(foot,steel,(sign*.11,.015+i*.042,.105-i*.009),
                    (.088-i*.003,.077,.05),flutes=8,point=.008,shape=BELL)


def death_mask(s,blue):
    # A sculpted metal effigy. The paired socket depressions, malar ridges,
    # nasolabial planes and philtrum are displaced directly into the face mesh.
    s.shell('Head',quilt,(0,-.004,1.699),(.119,.112,.155))
    s.shell('Head',steel,(0,-.029,1.723),(.131,.122,.151),flutes=11,shape=[.51,.73,.92,1,.98,.89,.76,.53,.04])
    cols,rows=(199,171) if s.near else (49,45)
    u,v=np.meshgrid(np.linspace(0,1,cols),np.linspace(0,1,rows))
    a=(u-.5)*3.40
    z=1.551+.283*v
    width=np.interp(v,[0,.06,.24,.45,.65,.82,1],[.28,.53,.79,.96,1,.96,.7])
    x=.129*width*np.sin(a)
    y=.120*width*np.cos(a)+.016
    def bulge(cx,cz,wx,wz,amount):
        return amount*np.exp(-((x-cx)/wx)**2-((z-cz)/wz)**2)
    face=bulge(0,1.675,.019,.057,.044)+bulge(0,1.65,.024,.016,.034)
    face+=bulge(0,1.589,.044,.023,.020)+bulge(0,1.625,.039,.008,.014)
    face-=bulge(0,1.618,.034,.003,.009)
    for sign in (-1,1):
        face+=bulge(sign*.061,1.666,.039,.02,.026)+bulge(sign*.045,1.711,.039,.013,.028)
        face+=bulge(sign*.016,1.65,.013,.010,.013)-bulge(sign*.048,1.689,.03,.012,.022)
    y+=face*np.maximum(0,np.cos(a))**2
    p=np.stack((x,y,z),axis=-1)
    s.grid('Head',edge if blue else brass,p[:,::-1],u,v)
    for sign in (-1,1):
        def at(x,z):
            row=np.argmin(abs(p[:,0,2]-z))
            col=np.argmin(abs(p[row,:,0]-sign*x))
            return p[row,col].copy()
        t=np.linspace(0,1,34 if s.near else 12)
        points=np.array([at(.023+t0*.053,1.690+.008*np.sin(t0*math.pi)+.003*t0) for t0 in t])
        points[:,1]+=.003
        # A long dark ocular slit below the heavy brow keeps the face legible at range.
        s.wire('Head',hide,points,.0048,8)
        points[:,2]+=.005
        s.wire('Head',edge,points,.0023,8)
        ridge=[at(.026,1.656),at(.058,1.654),at(.096,1.688),at(.081,1.641),at(.042,1.606)]
        s.plaque('Head',steel,ridge,(sign*.054,.147,1.644),(brass,.0018))
    # A pointed bevor below the chin ties the mask into the separate gorget.
    s.plaque('Head',steel,[(0,.123,1.572),(.077,.101,1.625),(.104,.061,1.633),
        (.082,.070,1.589),(0,.104,1.535),(-.082,.070,1.589),(-.104,.061,1.633),(-.077,.101,1.625)],
        (0,.15,1.574),(brass,.0022))


def crown(s,blue):
    head='Head'
    s.shell(head,brass,(0,-.006,1.792),(.147,.140,.038),shape=[.91,.99,1,.985,.99,1,.92],
            flutes=20,detail=1.35)
    for z in [1.764,1.816]:
        s.wire(head,edge,oval_path(.143,.136,z,-.006),.005)
    count=9 if blue else 7
    for i in range(count):
        a=math.pi/2+i*TAU/count
        rd=np.array((math.cos(a),math.sin(a),0)); tangent=np.array((-math.sin(a),math.cos(a),0))
        c=rd*.138+np.array((0,-.006,1.794))
        if blue:
            # Open lancets with a pierced central window and crossed tracery.
            h=.149+.070*max(0,math.sin(a))**3
            q=np.linspace(0,1,35 if s.near else 12)
            for sign in (-1,1):
                p=c+np.outer(.024*(1-q)+.012*np.sin(math.pi*q),sign*tangent)
                p+=np.outer(.032*np.sin(q*math.pi)-.006*q,rd)+np.outer(q,(0,0,h))
                s.wire(head,brass,p,.0046,10)
            middle=c+rd*.019+np.array((0,0,h*.53))
            s.wire(head,edge,[c,middle,c+np.array((0,0,h))],.0038,8)
        else:
            # Seven forged thorns grow outwards before curling toward the apex.
            q=np.linspace(0,1,41 if s.near else 13)
            h=.12+.098*(.5+.5*math.cos(2*a))+.05*max(0,math.sin(a))
            u,v=np.meshgrid(np.linspace(0,1,25 if s.near else 9),q)
            mid=c+np.outer(.077*np.sin(q*1.95),rd)+np.outer(.036*q*q,tangent)+np.outer(q,(0,0,h))
            radius=(.029*(1-q)**.75+.00035)[:,None]
            p=mid[:,None,:]+radius[:,:,None]*(rd*np.cos(u*TAU)[:,:,None]+tangent*np.sin(u*TAU)[:,:,None])
            s.grid(head,steel,p,u,v)
            s.wire(head,brass,p[:,0],.0022,8)
        s.shell(head,GEM,tuple(c+rd*.009),(.010,.010,.014),detail=.32)
    if blue:
        for i in range(4):
            a=TAU*i/4+math.pi/4
            q=np.linspace(0,math.pi/2,44 if s.near else 14)
            s.wire(head,edge,np.stack((.137*np.cos(a)*np.cos(q),-.006+.132*np.sin(a)*np.cos(q),
                                       1.806+.143*np.sin(q)),axis=-1),.0055)
        s.shell(head,brass,(0,-.006,1.964),(.014,.014,.026),flutes=6)
    gem(s,head,(0,.139,1.791),.019)


def build(team,near,rig,collection,material):
    blue=team=='TeamA'
    s=Skin(near,rig,collection,material,density=1.52)
    regalia(s,blue)
    limbs(s,blue)
    royal_mail(s)
    mantle(s,blue)
    death_mask(s,blue)
    crown(s,blue)
    stem='SK_FortressKing_'+team
    triangles=s.finish(stem+('_Surface' if near else '_Field'))
    if near and triangles<2_000_000:
        raise ValueError(f'{team}: master has only {triangles//2} quads')


def render_reviews(team,rig,folder):
    bpy.data.objects[rig.name+'_Field'].hide_render=True
    for side,sign in [('Left',-1),('Right',1)]:
        for suffix,axis,angle in [('UpperArm',(0,1,0),sign*68),('LowerArm',(0,0,1),sign*22)]:
            p=rig.pose.bones[side+suffix]
            rest=p.bone.matrix_local.to_quaternion()
            p.rotation_mode='QUATERNION'
            p.rotation_quaternion=rest.inverted() @ Quaternion(axis,math.radians(angle)) @ rest
    scene=bpy.context.scene
    camera=studio_camera(scene)
    scene.cycles.samples=14
    scene.render.resolution_percentage=80
    for suffix,eye,target,size in [
        ('',(1.83,5.7,1.57),(0,0,1.02),2.31),
        ('Portrait',(-1.6,5.4,1.89),(0,.02,1.72),.69),
        ('Back',(-2.2,-5.7,1.74),(0,-.03,1.02),2.31),
        ('Profile',(4.2,1.61,1.95),(0,-.01,1.72),.69)]:
        camera.location=eye
        camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
        camera.data.ortho_scale=size
        scene.render.filepath=str(folder/f'FortressKing_{team}{suffix}.png')
        bpy.ops.render.render(write_still=True)


def assemble(team,preview):
    stem='SK_FortressKing_'+team
    folder=ROOT/'ArtSource/Characters/FortressKings'/team
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSource/Characters/SK_PrototypeHumanoid/SK_PrototypeHumanoid.blend'))
    collection=bpy.data.collections['EXPORT']
    rig=next(o for o in collection.objects if o.type=='ARMATURE')
    rig.name=stem; rig.data.name=stem+'Skeleton'
    rig.animation_data_clear()
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    for o in list(collection.objects):
        if o.type=='MESH':
            bpy.data.objects.remove(o,do_unlink=True)
    material=atlas_material('Royal chased plate '+team,ROOT/'Assets/Art/Textures/Characters/FortressKings'/team,'T_FortressKing_'+team)
    build(team,True,rig,collection,material)
    build(team,False,rig,collection,material)
    bpy.context.preferences.filepaths.save_version=0
    for image in bpy.data.images:
        if image.filepath:
            image.filepath=bpy.path.relpath(bpy.path.abspath(image.filepath),start=str(folder))
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/(stem+'.blend')),compress=True,relative_remap=False)
    export_collection(ROOT/'Assets/Art/Characters/Models'/(stem+'.fbx'),bake_animation=False)
    if preview:
        render_reviews(team,rig,folder)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--team',choices=['TeamA','TeamB'])
    parser.add_argument('--no-preview',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    for team in ([args.team] if args.team else ['TeamA','TeamB']):
        assemble(team,not args.no_preview)
