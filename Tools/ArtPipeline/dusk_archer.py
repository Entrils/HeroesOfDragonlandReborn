"""Frost-pelt archer. The inlays share the original bow morph target."""
from math import sin,cos,tau,pi,copysign
from random import Random
import bpy
import numpy as np
from mathutils import Vector,Matrix
from create_neutral_archer import BOW_GRIP
from dusk_forge import Forge,finish,X,Y,Z
from dusk_raiment import materials,hood,chain,diamond,finish_body


def bow_trim(skin,m):
    kit=Forge(skin)
    bone='LeftHand'
    x,y,z=BOW_GRIP
    # Match the existing limb profile on each side of the wrapped grip.
    for s in (-1,1):
        H=(.086,.182,.335,.467,.567,.630,.668) if s<0 else (.084,.178,.335,.472,.563,.628,.667)
        D=(.020,.054,.051,-.016,-.085,-.127,-.170) if s<0 else (.023,.052,.053,-.016,-.088,-.142,-.165)
        def limb(t,a,extra=.0):
            w=np.interp(t,H,(.026,.028,.024,.021,.016,.012,.006))
            d=np.interp(t,H,(.021,.022,.021,.018,.015,.011,.007))
            return Vector((x+(w+extra)*sin(a),y+np.interp(t,H,D)+(d+extra)*cos(a),z+s*t))
        for a in [-1.4,-.52,.52,1.4]:
            kit.tube(bone,m['gold'] if abs(a)<1 else m['ivory'],
                     [limb(h,a,.0009) for h in np.linspace(.103,.641,46)],.00172,6,.48)
        for t in (.111,.141,.306,.469,.615):
            for j in range(3):
                path=[limb(t+.0054*j,a,.002) for a in np.linspace(0,tau,19)]
                kit.tube(bone,m['gold'] if j==1 else m['hide2'],path,.0032,6)
        for i in range(6):
            t=.152+.022*i
            for sign in (-1,1):
                kit.tube(bone,m['gold'],[limb(t+.021*u,sign*(.09+1.07*u),.0014)
                        for u in np.linspace(0,1,7)],.00155,5,.31)
        for sign in (-1,1):
            kit.tube(bone,m['ivory'],[limb(t,sign*1.43)+Y*d for t,d in
                [(.415,.0),(.49,.026),(.559,.045),(.598,.06),(.635,.05)]],
                [.003,.0056,.0065,.004,.00025],8)
    trim=kit.build('Horn inlay')
    trim.shape_key_add(name='Basis')
    key=trim.shape_key_add(name='BowDraw')
    for p in key.data:
        dz=p.co.z-z
        flex=min(1,abs(dz)/.668)**2.35
        p.co+=Vector((0,-.057*flex,-copysign(.031*flex,dz)))
    # Joining with the skin as active object preserves the original keyed action
    # and gives Unity a single BowDraw slider for wood, inlays and string.
    bpy.ops.object.select_all(action='DESELECT')
    trim.select_set(True)
    skin.select_set(True)
    bpy.context.view_layer.objects.active=skin
    bpy.ops.object.join()
    assert skin.data.shape_keys.animation_data.action


def pelt(skin,m):
    f=Forge(skin)
    rng=Random(708)
    colors=[finish('Pelt '+str(i),tuple(v*.35 for v in c),c,.035,.76,51,.0003) for i,c in enumerate(
        [(.061,.039,.028),(.105,.083,.061),(.185,.163,.123),(.288,.27,.227),(.047,.04,.034)])]
    def base(a,t):
        r=.093+.182*t
        return Vector((r*sin(a),(.106+.044*t)*cos(a),
                       1.516-.091*t+.034*abs(sin(a))-.042*max(0,cos(a))+.012*sin(9*a+3*t)))
    angles=np.linspace(.275,tau-.275,106)
    f.grid('Chest',colors[0],[[base(a,t) for a in angles] for t in np.linspace(0,1,13)])
    for i in range(18600):
        a=rng.uniform(.28,tau-.28)
        t=rng.random()
        p=base(a,t)
        side=Vector((cos(a),-sin(a),0))
        out=Vector((sin(a),cos(a),0))
        length=rng.uniform(.04,.099)*(1+.38*t)
        radius=rng.uniform(.00046,.00176) if i<16700 else rng.uniform(.002,.0042)
        twist=rng.uniform(-.27,.27)+.206*sin(17*a+5*t)
        d=out*(.64+.23*rng.random())-Z*(.71+t*.43)+side*twist
        axis=side+Z*rng.uniform(-.56,.56)
        rows=[]
        for u,w in [(0,.75),(.38,1),(.72,.49),(1,.025)]:
            c=p+length*(d*u+Z*(.179*sin(pi*u)+.088*(1-t))+out*(.12*sin(pi*u)-.062)+
                        side*.095*sin(21*a+u*4)*u)
            rows.append([c-radius*w*axis,c+radius*w*axis])
        shade=rng.choices([0,1,2,3,4],weights=[3,3,2,1.4*(1-t),1])[0]
        f.grid('Chest',colors[shade],rows)
    f.build('Dusk_FrostPelt')


def dress(skin):
    m=materials()
    green=finish('Pine velvet',(.003,.012,.011),(.017,.059,.042),0,.87,28,.0027)
    olive=finish('Moss wool',(.006,.011,.007),(.073,.092,.047),0,.86,23,.0012)
    yew=finish('Yew',(.017,.006,.003),(.216,.084,.023),.11,.412,29,.0008)
    glow=finish('Amber glint',(.22,.042,.002),(1,.306,.054),.41,.253,0,glow=2.84)
    hide,hide2,metal,gold,cord,ivory,black=[m[k] for k in ('hide','hide2','metal','gold','cord','ivory','black')]
    for i,mat in enumerate([olive,green,hide2,hide2,metal,green,cord,gold,hide,black,metal,
                            metal,yew,ivory,yew,cord]):
        skin.data.materials[i]=mat
    bow_trim(skin,m)
    f=Forge(skin)
    hood(f,green,black,hide2,cord,False)
    hood_end=len(f.v)
    for s in (-1,1):
        # Eyelid and a glimpse of firelight inside a blackened leather half-mask.
        path=[(s*x,y,z) for x,y,z in [(.008,.162,1.658),(.038,.148,1.664),(.064,.132,1.674),(.091,.097,1.686)]]
        f.tube('Head',black,path,[.009,.013,.011,.005],12)
        f.tube('Head',glow,[Vector(p)+Y*.011 for p in path[:3]],[.0007,.0038,.0006],10)
        f.tube('Head',gold,[Vector(p)+Y*.006+Z*.012 for p in path],.0025,8,.35)
        for j in range(4):
            path=[(0,.162-.006*j,1.601-.018*j),(s*.047,.136-.007*j,1.617-.017*j),
                  (s*.087,.087,1.641-.017*j),(s*.092,.041,1.65-.014*j)]
            f.tube('Head',metal,path,.0048,8,.68)
        for j in range(3):
            f.bead('Head',gold,(s*.075,.106,1.631-j*.014),.0035)
    diamond(f,'Head',(0,.154,1.702),.013,.028,gold,hide2)
    rng=Random(1126)
    for s,side in [(-1,'Left'),(1,'Right')]:
        for i in range(4):
            upper=side+'UpperArm'
            lower=side+'LowerArm'
            h=.558+i*.049
            r=.07-.0062*i
            f.link(lower,hide2,(s*h,0,1.42),Y*r,Z*r,.0068,30)
            f.link(lower,gold,(s*(h+.006),0,1.42),Y*r,Z*r,.00259,30)
            f.bead(lower,gold,(s*h,r+.006,1.42),.0064)
            h=.263+i*.046
            r=.107-.009*i
            f.link(upper,hide,(s*h,0,1.42),Y*r,Z*r,.0064,32)
            f.link(upper,cord,(s*(h+.005),0,1.42),Y*r,Z*r,.0021,32)
        # Scaled leather flank panels, beaten copper studs and greave bindings.
        for j in range(4):
            for i in range(4):
                z=1.285-.047*j+.009*i
                a=.032*i+.004
                def scale(u,v):
                    x=a+u
                    return (s*x,.161-.012*j-2.37*x*x+.011*v,z-.062*v)
                patch=[scale(*p) for p in [(0,0),(.037,0),(.036,.76),(.017,1),(0,.75)]]
                f.plate('Chest',hide if (i+j)%3 else hide2,patch,(0,.004,0),.09,1.1)
                f.tube('Chest',cord,[Vector(p)+Y*.005 for p in patch[2:]],.00155,5)
                f.bead('Chest',gold,Vector(scale(.018,.39))+Y*.011,.0038,8)
        for i in range(6):
            z=.144+i*.051
            r=.056+.005*sin(i*.69)
            path=[(s*.11+r*sin(t),(.071+.003*i)*cos(t),z+.025*sin(t+i*1.7)) for t in np.linspace(0,tau,32)]
            f.tube(side+'LowerLeg',hide if i%2 else hide2,path,.0071,8)
            f.tube(side+'LowerLeg',cord,[Vector(p)+Z*.008 for p in path],.00176,6)
        for i in range(2):
            f.link(side+'UpperLeg',hide2,(s*.11,0,.758-i*.073),X*.092,Y*.119,.009,36)
        chain(f,'Hips',gold,(s*.036,.145,1.019),(s*.155,.089,.959),.066,15,.0028)
        f.bead('Chest',metal,(s*.125,.129,1.351),(.027,.011,.034),16)
        f.link('Chest',gold,(s*.125,.142,1.351),X*.022,Z*.028,.0032,32)
    diamond(f,'Chest',(0,.199,1.339),.029,.058,gold,green)
    diamond(f,'Hips',(0,.145,1.017),.029,.03,gold,hide2)
    # Oiled diagonal sling follows the curvature of the torso.
    path=[Vector((-.131+.267*t,.199-.042*(2*t-1)**2,1.431-.327*t)) for t in np.linspace(0,1,53)]
    f.grid('Chest',hide,[[p+Vector((w,.002*cos(w*95),w*.74)) for w in np.linspace(-.018,.018,6)] for p in path])
    for s in [-1,1]:
        f.tube('Chest',hide2,[p+Vector((.018*s,.002,.013*s)) for p in path],.0032)
        for i in range(0,51,2):
            f.tube('Chest',cord,[p+Vector((s*.014,.004,s*.01)) for p in path[i:i+2]],.0011,5)

    # The mantle falls away from the quiver, leaving clearance on the right.
    def cloak(u,t):
        x=(-.18+.322*u)*(1+t*.67)-.136*t**1.5
        y=-.119-.174*t+.051*(2*u-1)**2+.024*sin(29*u+t*4)+.011*sin(59*u-3*t)
        hem=.076*sin(25*u)+.054*max(0,sin(49*u))**8+.022*sin(103*u)
        z=1.44-t*(.841+.352*u+hem)
        return Vector((x,y,z))
    for j in range(3):
        us=np.linspace(j/3,(j+1)/3-.006,27)
        f.grid('Chest',green if j!=1 else olive,[[cloak(u,t) for u in us] for t in np.linspace(0,1,29)])
        for u in [us[0],us[-1]]:
            f.tube('Chest',cord,[cloak(u,t) for t in np.linspace(.035,.975,29)],.0021)
        for u in us[::2]:
            c=cloak(u,.99)
            f.tube('Chest',green,[c,c-Z*.021,c-Z*rng.uniform(.034,.083)+X*.012],.0024,6,.16)
    pivot=Vector((.17,-.161,.975))
    tilt=Matrix.Rotation(23*pi/180,3,'Y')
    def quiver(t,z,w=.096):
        return pivot+tilt@Vector((w*sin(t),w*.762*cos(t),z-.975))
    for z in [.933,1.099,1.414,1.454,1.49]:
        for d,mat,r in [(0,hide2,.011),(.009,gold,.0035)]:
            f.tube('Chest',mat,[quiver(t,z+d,.104 if z>1.4 else .091) for t in np.linspace(0,tau,49)],r)
    for i in range(14):
        a=i*tau/14
        f.tube('Chest',cord,[quiver(a,z,.088+.011*t) for t,z in enumerate([.963,1.472])],.0024)
        f.bead('Chest',gold,quiver(a,1.45,.112),.0051,8)
    for i,(dx,dy) in enumerate(((.04,.035),(-.044,.025),(-.025,-.022),(.021,-.030),(.053,-.024),(.004,.006),(-.057,0))):
        for j in range(3):
            a=j*tau/3+i*.37
            axis=tilt@Vector((cos(a),sin(a),0))
            base=pivot+tilt@Vector((dx*1.18,dy*1.18,.673+.024*(i%4)))
            for t in np.linspace(0,1,13):
                c=base+(tilt@Z)*(.063*t)
                f.tube('Chest',ivory if i%2 else olive,[c,c+axis*.011+(tilt@Z)*.009,
                       c+axis*.019+(tilt@Z)*.017],.00134,5,.075)
    mantle=f.build('Dusk_Leatherwork',1)
    # Roll back only the bow-side fold at full draw. Keep the corrective
    # on the garment, so the original string and bow shape remain independent.
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=mantle
    mantle.select_set(True)
    tri=mantle.modifiers['Triangulate cap faces']
    mantle.modifiers.move(mantle.modifiers.find(tri.name),0)
    bpy.ops.object.modifier_apply(modifier=tri.name)
    mantle.shape_key_add(name='Basis')
    key=mantle.shape_key_add(name='DrawClearance')
    for vertex in key.data[:hood_end]:
        x,y,z=vertex.co
        w=max(0,min(1,(x-.012)/.102))
        w=w*w*(3-2*w)
        minimum=1.699-.31*y
        if z<1.85:
            vertex.co.z+=max(0,minimum+.245*(z-1.48)-z)*w
            fold=w*max(0,min(1,(1.839-z)/.138))
            vertex.co.x-=.046*fold
            vertex.co.y+=.072*fold*max(0,min(1,(-y-.079)/.192))
    for frame,val in ((1,0),(21,1)):
        key.value=val
        key.keyframe_insert(data_path='value',frame=frame)
    key.value=0
    mantle.data.shape_keys.animation_data.action.name='Dusk hood - draw clearance'
    pelt(skin,m)
    finish_body(skin)
