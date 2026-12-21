"""Ash seer. Carved funerary mask, embroidered split vestments and an orrery staff."""
from math import sin,cos,tau,pi
from random import Random
import numpy as np
from mathutils import Vector
from dusk_forge import Forge,finish,X,Y,Z
from dusk_raiment import materials,hood,chain,diamond,finish_body
from create_neutral_mage import STAFF_GRIP
from creature_mesh import ramp


def staff(f,m):
    b='RightHand'
    x,y,z=STAFF_GRIP
    center=STAFF_GRIP+Vector((.072,.024,.914))
    gold,metal,cord,wood,gem=[m[n] for n in ('gold','metal','cord','wood','gem')]
    h=(-.978,-.904,-.702,-.483,-.251,-.084,.030,.248,.511,.705,.811,.894)
    def twist(t,a):
        r=np.interp(t,h,(.018,.023,.027,.024,.021,.023,.025,.024,.029,.037,.04,.025))
        dx=np.interp(t,h,(-.027,-.024,-.034,-.027,-.016,-.008,.006,.034,.054,.052,.071,.094))
        dy=np.interp(t,h,(.01,.003,.025,.009,-.016,-.003,.001,.011,.019,.016,.025,.016))
        return Vector((x+dx+r*sin(a),y+dy+r*cos(a),z+t))
    for j in range(7):
        a=tau*j/7
        for start,end in ((-.944,-.094),(.086,.814)):
            f.tube(b,gold if j%3==0 else wood,[twist(t,a+t*8+sin(t*16+j)*.35)
                    for t in np.linspace(start,end,54)],.0046 if j%3==0 else .008,8,.64)
    for t in (-.845,-.586,-.26,.196,.48,.633,.685,.784):
        for i in range(3):
            f.tube(b,gold if i==1 else metal,[twist(t+i*.011,a) for a in np.linspace(0,tau,32)],.0066)
    # A caged amethyst, with two inclined rings crossing behind the prongs.
    f.link(b,gold,center,X*.138,Z*.173,.0065,80)
    f.link(b,metal,center,X*.155,Z*.185,.0059,80)
    f.link(b,gold,center,X*.134+Z*.057,Y*.068-Z*.036,.005,62)
    for i in range(28):
        a=tau*i/28
        c=center+Vector((.143*cos(a),0,.176*sin(a)))
        f.bead(b,gem if i%7==0 else gold,c,.0087 if i%7==0 else .0045,10)
    for s in (-1,1):
        for j in range(3):
            p=[center+Vector((s*u,-.019+j*.021,v)) for u,v in
               [(0,-.238),(.079,-.139),(.138,-.084),(.163,.029),(.134,.127),(.083,.184),(.039,.214)]]
            p[3].x+=s*j*.011
            p[-1].z-=j*.024
            f.tube(b,wood if j==0 else gold,p,[.026,.018,.014,.017,.013,.008,.0009],12)
        for i in range(5):
            a=.21*i
            root=center+Vector((s*.139*cos(a),0,.169*sin(a)))
            f.tube(b,metal,[root,root+Vector((s*.025,0,.03)),
                      root+Vector((s*.032,0,.095-.012*i))],.012,8,.025)
        chain(f,b,gold,center+X*(s*.146),center+Vector((s*.028,.02,-.217)),.055,19,.0036)
        tip=center+Vector((s*.146,.005,-.197))
        chain(f,b,gold,center+X*(s*.146),tip,0,17,.0037)
        diamond(f,b,tip,.015,.037,gold,gem)
    diamond(f,b,center+Y*.006+Z*.176,.031,.072,gold,gem)


def vestments(skin,m):
    f=Forge(skin)
    rng=Random(235)
    black,gold,cord,cloth,mulberry=[m[k] for k in ('black','gold','cord','cloth','mulberry')]
    # Scalloped overgown with individual hems. Match the weight transition of the original robe.
    for s,leg in [(-1,'LeftUpperLeg'),(1,'RightUpperLeg')]:
        for j in range(5):
            def panel(u,t):
                a=.304+.55*j+.612*u
                fold=.024*sin(10*a+2.2*t)+.010*cos(19*a+.3*t)+.008*sin(12*u-t)
                w=.186+.167*t**1.25+fold
                d=.151+.149*t**1.49+fold*.86
                hem=.054*cos(5.6*u)+.018*cos(38*u+j)+.042*max(0,sin(43*u))**9
                return Vector((s*w*sin(a),d*cos(a),1.017-t*(.764+.024*j+hem-.066*abs(sin(a)))))
            us=np.linspace(0,1,29)
            f.grid(leg,mulberry if j in (0,3) else cloth,[[panel(u,t) for u in us] for t in np.linspace(0,1,39)])
            for u in (.016,.086,.937):
                f.tube(leg,cord if u!=.086 else gold,[panel(u,t) for t in np.linspace(.037,.99,43)],.00315,7)
            for t in (.928,.966):
                f.tube(leg,cord,[panel(u,t) for u in us],.0026,6)
            for u in us[::2]:
                p=panel(u,.99)
                f.tube(leg,mulberry if j%2 else cord,[p,p-Z*.018,p-Z*rng.uniform(.028,.053)+X*.008],.0021,5,.05)
    # Narrow embroidered stole and repeated split-diamond motif.
    def front(u,t):
        return Vector((u*(.108-.025*t),.17+.115*t+.009*cos(12*u+2*t),1.021-.802*t+.074*t**3*abs(u)))
    f.grid('Hips',mulberry,[[front(u,t) for u in np.linspace(-1,1,44)] for t in np.linspace(0,1,42)])
    for s in (-1,1):
        for u in (.94,.816,.70):
            f.tube('Hips',gold if u==.816 else cord,[front(u*s,t) for t in np.linspace(.02,.993,61)],.00254,6)
        for j in range(8):
            f.tube('Hips',cord,[front(s*(.29+.27*sin(pi*t)),.055+.104*(t+j))+Y*.001
                    for t in np.linspace(0,1,14)],.0021,6)
        for j in range(4):
            path=[front(s*u,.124+.211*j+t)+Y*.003 for u,t in [(0,0),(.38,.069),(0,.14)]]
            f.tube('Hips',gold,path,.00264,7)
    for j in range(4):
        diamond(f,'Hips',front(0,.193+.211*j)+Y*.003,.012,.026,gold,black)
    f.tube('Hips',gold,[front(u,.99) for u in np.linspace(-1,1,43)],.0036)
    # Blend each strip with the pelvis before building the evaluation mesh.
    obj=f.build('Dusk_EmbroideredGown',1)
    groups=obj.vertex_groups
    for v in obj.data.vertices:
        x,_,z=v.co
        group=groups[v.groups[0].group].name
        if group=='Hips':
            step=(1-ramp(z,.36,1.03))*.67
            left=1-ramp(x,-.062,.062)
            groups['LeftUpperLeg'].add([v.index],step*left,'REPLACE')
            groups['RightUpperLeg'].add([v.index],step*(1-left),'REPLACE')
        else:
            step=(1-ramp(z,.23,1.01))*.83
            groups[group].add([v.index],step,'REPLACE')
        groups['Hips'].add([v.index],1-step,'REPLACE')


def dress(skin):
    m=materials()
    m['cloth']=finish('Night mantle',(.003,.004,.009),(.034,.036,.059),0,.87,18,.0023)
    m['mulberry']=finish('Mulberry silk',(.012,.002,.011),(.112,.014,.052),.08,.61,20,.0012)
    m['wood']=finish('Elder root',(.009,.004,.005),(.113,.049,.022),.06,.665,28,.0024)
    m['gem']=finish('Heart of dusk',(.123,.007,.245),(.428,.093,1),.29,.223,0,glow=1.69)
    flare=finish('Bright amethyst',(.24,.041,.37),(.723,.321,1),.24,.19,0,glow=3.91)
    black,gold,metal,cord,ivory,hide,cloth,mulberry,wood,gem=[m[k] for k in
        ('black','gold','metal','cord','ivory','hide2','cloth','mulberry','wood','gem')]
    for i,mat in enumerate([cloth,mulberry,cord,metal,gold,black,hide,black,black,metal,
                            metal,cord,gem,wood,flare]):
        skin.data.materials[i]=mat
    f=Forge(skin)
    hood(f,cloth,black,mulberry,gold,True)
    # Ossuary mask. Recessed orbital cavities separate the cheekbone from the brow.
    b='Head'
    for s in (-1,1):
        crown=[(s*x,y,z) for x,y,z in [(0,.154,1.671),(.034,.147,1.657),
            (.083,.119,1.682),(.113,.069,1.721),(.092,.098,1.766),(.034,.138,1.793),(0,.14,1.77)]]
        cheek=[(s*x,y,z) for x,y,z in [(.016,.143,1.62),(.058,.125,1.635),
            (.096,.083,1.661),(.091,.081,1.603),(.054,.117,1.59),(.042,.132,1.562),(.014,.142,1.577)]]
        f.plate(b,ivory,crown,(0,.015,0),.142,1.43)
        f.plate(b,ivory,cheek,(0,.015,0),.173,.95)
        f.tube(b,gold,[Vector(p)+Y*.018 for p in crown[:5]],.0033,9,.55)
        f.tube(b,metal,[Vector(p)+Y*.015 for p in cheek[:3]],.0029,8,.35)
        f.bead(b,black,(s*.05,.134,1.653),(.036,.017,.024),20)
        eye=[(s*x,y,z) for x,y,z in [(.027,.154,1.65),(.045,.157,1.649),(.068,.148,1.661)]]
        f.tube(b,gem,eye,[.001,.0057,.0013],12)
        f.bead(b,flare,(s*.047,.161,1.651),(.0038,.0032,.0079),14)
        for j in range(4):
            x=s*(.006+j*.012)
            y=.148-j*.0036
            f.tube(b,ivory,[(x,y,1.594),(x,y+.004,1.572),(x,y-.006,1.55-.004*sin(j))],
                     [.0086,.0063,.0045],10)
        for j in range(3):
            off=.012*j
            f.tube(b,gold,[(s*(.011+off),.175,1.686),(s*(.045+off),.171-.007*j,1.722),
                    (s*(.078+off),.135-.017*j,1.788+.018*j)],.0031,8,.21)
        chain(f,b,gold,(s*.105,.089,1.688),(s*.118,.113,1.527),.012,16,.0036)
        diamond(f,b,(s*.118,.113,1.521),.012,.035,gold,gem)
    f.plate(b,ivory,[(0,.16,1.73),(.024,.158,1.658),(.013,.158,1.599),
                      (0,.156,1.613),(-.013,.158,1.599),(-.024,.158,1.658)],(0,.016,0),.16,.62)
    diamond(f,b,(0,.177,1.733),.021,.052,gold,gem)
    # A broken sun-disc fixed to the collar, clear of the head rotation.
    center=Vector((0,-.179,1.684))
    for r,mat,width in [(.259,metal,.011),(.251,gold,.004),(.232,gold,.0035)]:
        f.link('Chest',mat,center,X*r,Z*r,width,98,10)
    for i in range(-12,13):
        a=i*pi/16
        radial=Vector((sin(a),0,cos(a)))
        side=Vector((cos(a),0,-sin(a)))
        origin=center+radial*.255
        h=.118 if i%4==0 else .069 if i%2==0 else .031
        f.plate('Chest',gold if i%2==0 else metal,[origin-side*.013,origin+radial*h,
                     origin+side*.013,origin-radial*.03],(0,.012,0),.12,.8)
        f.bead('Chest',gem if i%4==0 else gold,origin+Y*.018,.0063,10)
    for s,side in [(-1,'Left'),(1,'Right')]:
        for i in range(4):
            chain(f,'Chest',gold if i%2==0 else metal,(s*.012,.16,1.378-i*.012),
                  (s*.19,.103,1.433-i*.016),.056+i*.011,19+i,.00283)
        for i in range(3):
            chain(f,'Hips',gold if i==1 else cord,(s*.037,.194,1.014),
                  (s*.189,.074,1.001),.091+i*.051,21+4*i,.00359)
        diamond(f,'Hips',(s*.115,.151,.805),.019,.063,gold,ivory)
        # Overlapping crow feathers spill over the upper arm from a gilded socket.
        for j in range(3):
            for i in range(13):
                a=(i-6)*.279-.062*j
                root=Vector((s*(.135+.029*j),.097*sin(a),1.488+.072*cos(a)-.014*j))
                tip=root+Vector((s*(.141+.031*j),.079*sin(a),.067*cos(a)-.071-.027*j))
                vein=Vector((0,cos(a),-sin(a)))
                rows=[]
                path=[]
                for t in np.linspace(0,1,16):
                    p=root.lerp(tip,t)+Vector((0,.026*sin(a),.027*cos(a)))*sin(t*pi)
                    path.append(p)
                    w=.0245*(.022+sin(t*pi)**.65)*(1+.12*sin(68*t+i))
                    rows.append([p-vein*w,p+Vector((0,.006*sin(a),.006*cos(a))),p+vein*w])
                f.grid(side+'UpperArm',metal if j%2==0 else cloth,rows)
                f.tube(side+'UpperArm',gold if i%3==0 else metal,path,.00234,5,.12)
        for j in range(6):
            x=s*(.512+.043*j)
            r=.079-.003*j
            lower=side+'LowerArm'
            f.link(lower,metal if j%2 else mulberry,(x,0,1.42),Y*r,Z*r,.009,30)
            f.link(lower,gold,(x+s*.008,0,1.42),Y*r,Z*r,.0028,28)
            f.bead(lower,gem if j%2 else gold,(x,r+.007,1.42),.0068)
        # A long dark train with a segmented gold border.
        def train(u,t):
            a=u*1.52
            w=.171+.244*t
            return Vector((s*w*sin(a),-.113-.199*t+.044*sin(24*u+4*t)-.082*cos(a),
                           1.472-t*(1.293-.227*u+.052*sin(27*u)+.019*cos(75*u))-.026*u))
        us=np.linspace(0,1,61)
        f.grid('Chest',cloth,[[train(u,t) for u in us] for t in np.linspace(0,1,38)])
        for u in (.045,.896,.953,.991):
            f.tube('Chest',gold if u==.953 else mulberry,[train(u,t) for t in np.linspace(0,1,43)],.00366)
        for t in (.928,.961):
            f.tube('Chest',cord,[train(u,t) for u in us],.00261)
        for t in np.linspace(.215,.843,8):
            ring=[train(.415+.059*cos(a),t+.029*sin(a))-Y*.003 for a in np.linspace(0,tau,33)]
            f.tube('Chest',cord,ring,.00248,6)
            seam=[train(.415+.027*u,t+.02*v)-Y*.004 for u,v in
                  [(0,-1),(1,0),(0,1),(-1,0),(0,-1)]]
            f.tube('Chest',gold,seam,.00283,6)
    diamond(f,'Chest',(0,.174,1.362),.04,.074,gold,gem)
    diamond(f,'Hips',(0,.19,1.012),.043,.05,gold,gem)
    for i in range(5):
        h=1.066+.038*i
        f.link('Chest',cord,(0,0,h),X*(.15+.003*i),Y*(.113+.002*i),.004,40)
    for i in range(3):
        path=[(.149*sin(a),.128*cos(a),1.461-.019*i-.056*cos(a)) for a in np.linspace(-1.43,1.43,49)]
        f.tube('Chest',metal if i<2 else gold,path,.012 if i<2 else .0045)
    staff(f,m)
    f.build('Dusk_Ornaments',1)
    vestments(skin,m)
    finish_body(skin)
