"""The drowned king. Broken basalt clerestory, hanging roots and a pulsing mineral seal."""
from math import cos,sin,pi,tau
from random import Random
import numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
from dusk_forge import Forge,finish,X,Y,Z
from dusk_beast_coat import data,store,ease


def dress(skin):
    rng=Random(1572)
    rock=Forge(skin)
    f=Forge(skin)
    rig=skin.parent
    basalt=finish('Obsidian basalt',(.006,.009,.012),(.033,.041,.045),.23,.61,6,.012)
    gray=finish('Chipped dolerite',(.016,.022,.029),(.077,.091,.092),.18,.635,8,.015)
    pale=finish('Chalk scars',(.041,.032,.024),(.151,.142,.118),.145,.68,9,.01)
    bronze=finish('Buried bronze',(.046,.032,.013),(.264,.134,.043),.78,.44,13,.0021)
    verdigris=finish('Salt verdigris',(.009,.028,.024),(.163,.132,.066),.68,.56,19,.0031)
    bark=finish('Entangled roots',(.009,.004,.002),(.126,.074,.022),.05,.72,13,.0034)
    moss=finish('Peat moss',(.009,.015,.006),(.048,.068,.017),0,.87,18,.0032)
    lichen=finish('Dry lichen',(.036,.038,.006),(.122,.104,.032),.02,.91,25,.0022)
    cloth=finish('Burial shroud',(.007,.009,.009),(.079,.103,.096),0,.83,9,.0038)
    shade=finish('Deep fault',(.001,.002,.003),(.005,.01,.009),0,.945,7)
    glow=finish('Luminous veins',(.002,.117,.088),(.004,.862,.695),.16,.35,0,glow=2.18)
    eyes=finish('Flame beneath stone',(.021,.16,.133),(.041,.99,.73),.16,.24,0,glow=5.8)
    # A single artist control for the enraged state. No dependency on scene time.
    rig['Fissure strength']=2.18
    rig.id_properties_ui('Fissure strength').update(min=0.,max=8.,description='Idle 2.18, second phase 5.6')
    driver=glow.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].driver_add('default_value').driver
    driver.type='AVERAGE'
    var=driver.variables.new()
    var.type='SINGLE_PROP'
    var.targets[0].id=rig
    var.targets[0].data_path='["Fissure strength"]'
    for i,mat in {0:basalt,1:shade,2:gray,3:pale,4:bronze,5:glow,6:moss,7:verdigris}.items():
        skin.data.materials[i]=mat
    mesh=skin.data
    coords=data(mesh.vertices,'co',3)
    x,y,z=coords.T.copy()
    # Wider core, heavier knuckles and feet. Do not spread the facial features.
    trunk=ease(1.19,2.38,z)*ease(3.018,2.82,z)*ease(.76,.44,np.abs(x))
    leg=ease(1.835,1.43,z)
    fist=ease(.91,1.28,np.abs(x))
    coords[:,0]+=x*.12*trunk+np.sign(x)*(np.abs(x)-.31)*.155*leg
    coords[:,1]+=y*(.141*trunk+.126*leg+.242*fist)
    coords[:,2]+=(z-2.74)*.23*fist
    store(mesh.vertices,'co',coords)
    mesh.update()
    mesh.calc_loop_triangles()
    tree=BVHTree.FromPolygons(coords.tolist(),[t.vertices[:] for t in mesh.loop_triangles],all_triangles=True)

    def pillar(bone,mat,a,b,w,d,lean=.49,n=9):
        # Split hexagonal stone shafts, chipped on the exposed upper face.
        a,b=Vector(a),Vector(b)
        axis=(b-a).normalized()
        u=Y.cross(axis).normalized()
        v=axis.cross(u)
        delta=rng.uniform(-.26,.26)
        phase=rng.random()*tau
        corners=[(tau*i/n+delta,rng.uniform(.85,1.14),rng.uniform(-.14,.135)) for i in range(n)]
        rows=[]
        for t,r in [(0,.72),(.035,.954),(.128,1),(.215,.987),(.335,.979),(.45,.97),
                    (.58,.914),(.674,.88),(.788,.824),(.853,.81),(.944,.78),(.987,.71),(1,.09)]:
            row=[]
            for theta,q,j in corners:
                radius=r*q*(1-(1-lean)*t*t)*(1+.036*sin(24*t+theta*2+phase))
                p=a.lerp(b,t+t**4*j)
                row.append(p+radius*(u*w*cos(theta)+v*d*sin(theta)))
            rows.append(row)
        # Add samples to each chipped edge before erosion.
        dense=[]
        for lower,upper in zip(rows,rows[1:]):
            dense.append(lower)
            dense.append([p.lerp(q,.5) for p,q in zip(lower,upper)])
        dense.append(rows[-1])
        rock.grid(bone,mat,dense,True,False,True)

    def crack(bone,path,r):
        samples=[]
        for a,b in zip(path,path[1:]):
            for j in range(6):
                x,z=Vector(a).lerp(Vector(b),j/6)
                p,_,_,_=tree.ray_cast((x,1.05,z),(0,-1,0))
                if p is not None:
                    if samples and (p-samples[-1]).length>.092:
                        if len(samples)>2:
                            seam(bone,samples,r)
                        samples=[]
                    samples.append(p+Y*.006)
        if len(samples)>2:
            seam(bone,samples,r)

    def seam(bone,points,r):
        f.tube(bone,shade,points,r*1.78,7,.28)
        f.tube(bone,glow,[Vector(p)+Y*r*1.36 for p in points],
               [r*rng.uniform(.44,1.12)*(1-.81*i/len(points)) for i in range(len(points))],7)

    def vine(bone,origin,length,sway,green):
        phase=rng.random()*tau
        start=Vector(origin)
        path=[]
        for i in range(14):
            t=i/13
            path.append(start+Vector((sway*t+.016*sin(7*t+phase),.027*sin(t*8+phase),-length*t)))
        f.tube(bone,moss if green else bark,path,rng.uniform(.006,.015),6,.065)
        if green:
            for j in range(3,13):
                c=path[j]
                u=Vector((rng.uniform(-.026,.026),.009,-.045))
                f.grid(bone,rng.choice([moss,moss,lichen]),[[c-X*.003,c+X*.003],
                        [c+u*.48-X*.011,c+u*.53+X*.01],[c+u,c+u+X*.001]],False)
        else:
            c=path[7]
            f.tube(bone,bark,[c,c+Vector((.031,.02,-.054)),c+Vector((.037,.04,-.124))],.006,6,.11)

    def chain(bone,p,q,slack,count,r):
        p,q=Vector(p),Vector(q)
        delta=(q-p)/count
        for i in range(count+1):
            t=i/count
            c=p.lerp(q,t)-Z*(slack*4*t*(1-t))
            u=delta-Z*(slack*4*(1-2*t)/count)
            side=u.normalized().cross(Y).normalized()
            f.link(bone,bronze if i%4 else verdigris,c,u*.79,(side if i%2 else .85*Y+.32*side)*r*1.96,
                   r,18,8)

    # Central crown and twin broken arches, standing slightly forward of the old skull.
    b='Head'
    for j in range(13):
        a=tau*j/13
        length=.296+.214*cos(3*a)**4+rng.uniform(-.08,.109)
        if j==0:
            length=.507
        if j in (2,11):
            length=.168
        p=Vector((.213*sin(a),.18*cos(a),3.431))
        q=Vector((.361*sin(a),.258*cos(a)-.133,3.43+length))
        pillar(b,basalt if j%3 else gray,p,q,.083,.073,.27)
        if j in (0,1,3,10,12):
            path=[p.lerp(q,t)+Y*(.072*(1-t)+.025)+X*rng.uniform(-.012,.012)
                  for t in np.linspace(.035,.82,8)]
            seam(b,path,.0058)
        if cos(a)>.28:
            f.tube(b,bronze,[p+Y*.07,p.lerp(q,.35)+Y*.065,q+Y*.006],.011,9,.1)
    for s in (-1,1):
        for j in range(3):
            pillar(b,basalt,(s*.186,-.025,3.26+j*.046),(s*(.33+j*.043),-.12,3.44+j*.123),.084,.07,.29)
        brow=[(s*x,y,z) for x,y,z in [(.012,.316,3.34),(.069,.331,3.277),
              (.208,.277,3.329),(.274,.197,3.465),(.116,.277,3.416)]]
        rock.plate(b,gray,brow,(0,.032,0),.09,1.02)
        f.tube(b,bronze,[Vector(p)+Y*.037 for p in brow[1:4]],.011,10,.53)
        f.plate(b,eyes,[(s*x,y,z) for x,y,z in [(.058,.323,3.249),(.165,.311,3.287),
                 (.183,.285,3.287),(.121,.329,3.244),(.077,.331,3.234)]],(0,.01,0))
        for i in range(3):
            pillar(b,pale if i==1 else basalt,(s*(.092+.048*i),.256-.021*i,3.194),
                   (s*(.043+.042*i),.281-.005*i,2.98+.024*i),.038,.036,.34)
        crack(b,[(s*.13,3.223),(s*.149,3.19),(s*.128,3.145),(s*.163,3.11)],.006)
    f.plate(b,bronze,[(0,.314,3.67),(.049,.321,3.41),(0,.372,3.128),(-.049,.321,3.41)],
            (0,.021,0),.13,1.14)
    f.plate(b,glow,[(0,.363,3.531),(.018,.373,3.438),(0,.387,3.349),(-.018,.373,3.438)],
            (0,.007,0))

    # Reconstruct the shoulder in its resting orientation, then bind it back to the T-pose.
    for side,s in [('Left',-1),('Right',1)]:
        arm=side+'UpperArm'
        anchor=rig.data.bones[arm].head_local.copy()
        rotation=Matrix.Rotation((71 if s<0 else -69)*pi/180,3,'Y')
        def to_bind(p):
            return anchor+rotation@(Vector(p)-anchor)
        def local(x,y,z):
            return to_bind((s*x,y,z))

        for i in range(10):
            a=i*tau/10
            x=.67+.274*cos(a)
            y=.247*sin(a)
            height=(.44 if s<0 else .233)*(.7+.6*cos(2*a+.42))+.09
            start=Vector((s*(.621+.16*cos(a)),y*.74-.163,2.556))
            top=Vector((s*(x+.081),y*1.21-.142,2.945+height+rng.uniform(-.094,.075)))
            pillar('Chest',gray if i%3 else basalt,start,top,.143,.141,.71,8)
            if i in (0,1,2,3,4):
                f.tube('Chest',verdigris,[start+Y*.114,start.lerp(top,.56)+Y*.143,top+Y*.073],.013,8,.176)
        for i in range(4):
            pillar('Chest',basalt,(s*.53,-.21,2.634),
                   (s*(.757+i*.142),-.246,3.54-.121*i+(.112 if s<0 else -.247)),.177,.135,.33)
        for j in range(3):
            # Layered shards across the front of the shoulder.
            pts=[local(x,.32-y,z-.112*j) for x,y,z in
                 [(.435,.065,2.903),(.71,-.054,3.017),(1.035,.112,2.908),
                  (.97,.024,2.722),(.822,-.015,2.583),(.559,-.04,2.663)]]
            rock.plate(arm,gray if j==0 else basalt,pts,(0,.043,0),.084,1.33)
            f.tube(arm,bronze if j==1 else verdigris,[p+Y*.053 for p in pts[2:]],.014,9,.57)
        # Barbed roots hang down at idle and follow the pauldron during a swing.
        first=len(f.v)
        for i in range(54 if s<0 else 28):
            x=rng.uniform(.602,.975)
            y=.405-.81*(x-.708)**2+rng.uniform(-.037,.018)
            z=2.89+.065*cos((x-.71)*11)+rng.uniform(-.066,.061)
            c=Vector((s*x,y,z))
            r=rng.uniform(.016,.038)
            f.bead(arm,rng.choice([moss,moss,moss,lichen]),c,(r,r*.57,r*.74),8)
            # Fine three-sided shoots break the outline of each lichen cushion.
            for j in range(24):
                a=rng.random()*tau
                start=c+Vector((cos(a)*r,r*.28,sin(a)*r*.83))
                end=start+Vector((cos(a)*.024,rng.uniform(.017,.039),rng.uniform(-.028,.051)))
                w=Vector((.008*sin(a),.002,.008*cos(a)))
                f.grid(arm,lichen if j%6==0 else moss,[[start-w,start+w],
                       [start.lerp(end,.53)-w*.68+Y*.006,start.lerp(end,.53)+w*.68+Y*.006],
                       [end-w*.03,end+w*.03]])
            vine(arm,c,rng.uniform(.134,.585 if s<0 else .44),s*rng.uniform(-.056,.087),i%4!=0)
        for i in range(12):
            a=rng.uniform(-.9,1.1)
            p=Vector((s*.631,.28,2.846))
            path=[p+Vector((s*(.113*t+.061*sin(t*5+a)),.112*sin(pi*t)+.028*sin(8*t+a),.47*t))
                  for t in np.linspace(0,1,18)]
            f.tube(arm,bark,path,rng.uniform(.011,.026),7,.07)
        for i in range(first,len(f.v)):
            f.v[i]=tuple(to_bind(f.v[i]))
        pts=[local(x,y,z) for x,y,z in [(.511,.337,2.892),(.636,.48,2.816),
             (.732,.479,2.84),(.796,.45,2.75),(.889,.391,2.703),(.906,.332,2.574)]]
        seam(arm,pts,.014)
        fore=side+'LowerArm'
        for i in range(6):
            a=(i-.2)*tau/6
            def limb(t,r):
                return (s*t,r*cos(a)+.008,2.742+r*sin(a))
            pillar(fore,gray if i%3 else basalt,limb(1.376,.134),limb(.931,.298),.135,.116,.438)
        for i in range(3):
            f.link(fore,bronze if i==0 else verdigris,(s*(1.334+i*.048),.023,2.734),
                   Y*(.30-i*.014),Z*(.304-i*.014),.018,36)
        for i in range(6):
            a=i*.97
            f.bead(fore,bronze,(s*1.387,.023+.286*cos(a),2.734+.29*sin(a)),.03)
        seam(fore,[(s*x,y,z) for x,y,z in [(1.025,.323,2.74),(1.082,.354,2.711),
             (1.209,.335,2.731),(1.23,.331,2.681),(1.326,.286,2.649)]],.013)
        for i in range(4):
            pillar(side+'Hand',gray,(s*1.494,.136,2.578+i*.098),
                   (s*(1.793+.046*sin(i)),.174,2.578+i*.098),.069,.074,.773)
        # Stone greaves, vines trailing down the outside and a fractured knee crest.
        shin=side+'LowerLeg'
        for j in range(5):
            a=(j-2)*.586
            pillar(shin,gray if j%2 else basalt,(s*(.309+.155*sin(a)),.176*cos(a),.196),
                   (s*(.309+.24*sin(a)),.238*cos(a),.941+.11*cos(a)),.101,.086,.76)
        rock.plate(shin,pale,[(s*x,y,z) for x,y,z in [(.11,.207,1.114),(.324,.28,1.202),
             (.51,.207,1.092),(.364,.304,.934),(.307,.306,.838),(.213,.284,.952)]],(0,.067,0),.11,.88)
        for i in range(2):
            f.link(shin,verdigris,(s*.309,0,.303+.464*i),X*(.214+.016*i),Y*(.232+.016*i),.019,46)
        for j in range(4):
            vine(shin,(s*(.471+j*.018),.191,.929),.41+rng.random()*.15,s*.08,j%2==0)
        for j in range(2):
            a=.036*j
            chain('Chest',(s*(.153+a),.498,2.753),(s*.508,.329,2.767+a),.135+.084*j,10+j*3,.014)
        crack('Chest',[(s*.219,2.659),(s*.325,2.717),(s*.362,2.802),(s*.449,2.86)],.011)
        crack('Chest',[(s*.175,2.447),(s*.278,2.399),(s*.288,2.347),(s*.386,2.329)],.008)
        for i in range(5):
            pillar('Chest',gray,(s*.344,-.122,2.423),
                   (s*(.395+.101*i),-.345,3.434-.095*i),.138,.108,.41)
        # Frayed shroud attached to the upper leg to allow the stomp.
        for j in range(3):
            rows=[]
            for t in np.linspace(0,1,28):
                row=[]
                for u in np.linspace(0,1,19):
                    hem=.086*sin(18*u+j)+.17*max(0,sin(21*u))**9
                    row.append((s*(.014+.146*(j+u)+.062*t*t),.33+.032*sin(7*u+t*4+j)-.066*t*t,
                                1.94-t*(1.122-.16*j+hem+.056*s)))
                rows.append(row)
            f.grid(side+'UpperLeg',cloth,rows)
            for i in (2,16):
                f.tube(side+'UpperLeg',verdigris,[row[i] for row in rows],.005,6,.5)
        chain('Hips',(s*.015,.353,1.981),(s*.429,.298,1.931),.155,12,.014)
    # Bronze and mineral rings follow the original dragon seal without covering the relief.
    for i in range(24):
        a=tau*i/24
        c=Vector((.264*sin(a),.49,2.583+.268*cos(a)))
        u=Vector((cos(a),0,-sin(a)))
        v=Vector((sin(a),0,cos(a)))
        f.plate('Chest',bronze if i%3 else verdigris,[c+u*x+v*z for x,z in
                [(-.022,-.018),(.021,-.021),(.025,.013),(0,.045 if i%3==0 else .024),(-.024,.012)]],
                (0,.021,0),.13,.53)
        if i%3==0:
            f.tube('Chest',glow,[c+Y*.036-v*.011,c+Y*.036+v*.025],.0068,7,.46)
    f.link('Chest',bronze,(0,.492,2.583),X*.248,Z*.248,.014,72)
    f.link('Chest',glow,(0,.499,2.583),X*.23,Z*.23,.0054,72)
    for i in (0,2,4):
        crack('Spine',[(.225-.099*i,2.25),(.177-.078*i,2.164),(.225-.076*i,2.09),
                       (.161-.091*i,1.991)],.0078)
    # Front ankle keystones, recessed bronze sigils and windings of creeping roots.
    for side,s in [('Left',-1),('Right',1)]:
        shin=side+'LowerLeg'
        x=.31*s
        for i in range(-1,2):
            ox=x+.14*i
            pillar(side+'Foot',gray,(ox,.293,.156),(ox,.421,.12),.076,.069,.86)
            pillar(shin,basalt,(ox,.181,.227),(ox,.277,.396+.073*(i==0)),.066,.07,.53)
        f.plate(shin,bronze,[(x,.354,1.14),(x+.062,.413,1.061),(x,.418,.916),
                             (x-.062,.413,1.061)],(0,.018,0),.15,.84)
        f.plate(shin,basalt,[(x,.393,1.109),(x+.039,.446,1.055),(x,.451,.969),
                             (x-.039,.446,1.055)],(0,.017,0),.11,.34)
        for j in range(9):
            def fiber(t):
                a=-1.24+.15*j+1.77*t+.08*sin(11*t+j)
                r=.303+.011*sin(21*t+j)
                return Vector((x+s*r*sin(a),r*cos(a),.791-.536*t+.052*sin(6*t+.5*j)))
            path=[fiber(t) for t in np.linspace(0,1,26)]
            f.tube(shin,bark,path,rng.uniform(.005,.014),7,.3)
            for k in range(5):
                c=path[rng.randint(1,23)]
                f.tube(shin,moss,[c,c+Vector((.008,.013,-.024)),
                       c+Vector((s*.03,.029,-.039)),c+Vector((s*.036,.018,-.093))],.0065,6,.086)
        chain(shin,(x-.184,.211,.877),(x+.184,.211,.876),.123,13,.012)
        for i in range(7):
            a=pi*(i-3)/10
            c=(x+.238*sin(a),.251*cos(a),.756)
            f.bead(shin,bronze,c,.018,10)
    rock.build('Dusk_BrokenBastion',2,True)
    f.build('Dusk_Reliquary',1)
