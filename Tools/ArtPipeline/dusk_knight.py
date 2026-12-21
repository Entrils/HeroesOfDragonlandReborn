"""Blackened steel, funerary wings and a torn oxblood mantle."""
from math import cos,sin,pi,tau
from random import Random
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from dusk_forge import Forge,finish,X,Y,Z
from dusk_beast_coat import data,store,ease


def dress(skin):
    rng=Random(87)
    f=Forge(skin)
    iron=finish('Raven iron',(.009,.013,.022),(.096,.107,.116),.81,.422,24,.00135)
    steel=finish('Tempered ridges',(.032,.045,.066),(.295,.328,.333),.86,.365,34,.00041)
    gold=finish('Old electrum',(.065,.022,.008),(.61,.334,.109),.84,.352,26,.00069)
    black=finish('Soot',(.004,.003,.004),(.014,.012,.014),.18,.68,42)
    wool=finish('Wine dark wool',(.011,.002,.006),(.129,.012,.017),0,.86,13,.0014)
    welt=finish('Tarnished braid',(.061,.026,.008),(.258,.126,.039),.42,.59,38,.0008)
    leather=finish('Leather',(.012,.006,.003),(.095,.034,.014),.08,.56,19,.0009)
    ember=finish('Banked coals',(.39,.024,.002),(1,.165,.014),.35,.25,0,glow=3.6)
    for i,mat in {1:iron,2:iron,3:steel,4:steel,5:leather,6:gold,7:wool,10:leather,11:iron}.items():
        skin.data.materials[i]=mat
    skin.data.calc_loop_triangles()
    tree=BVHTree.FromPolygons([v.co[:] for v in skin.data.vertices],
                              [t.vertices[:] for t in skin.data.loop_triangles],all_triangles=True)

    def fitted(x,z,lift=.002):
        p,_,_,_=tree.ray_cast((x,.31,z),(0,-1,0))
        assert p is not None,(x,z)
        p.y+=lift
        return p

    def trace(b,mat,coords,r,lift=.003):
        path=[]
        for a,end in zip(coords,coords[1:]):
            path.extend(fitted(*Vector(a).lerp(Vector(end),j/7),lift) for j in range(7))
        path.append(fitted(*coords[-1],lift))
        f.tube(b,mat,path,r)

    # Hinged visor with a split beak, glowing slits and a swept ceremonial crest.
    b='Head'
    for s in (-1,1):
        trace(b,gold,[(0,1.668),(.041*s,1.679),(.082*s,1.692)],.0036)
        trace(b,steel,[(0,1.648),(.038*s,1.655),(.079*s,1.669)],.0031)
        for i in range(6):
            x=s*(.02+i*.0094)
            trace(b,black,[(x,1.632+i*.002),(x*.95,1.594+i*.003)],.0024)
        eye=[fitted(s*(.012+t*.058),1.655+.013*t,.004) for t in np.linspace(0,1,16)]
        f.tube(b,ember,eye,[.0007+.0026*sin(pi*i/15) for i in range(16)])
        f.bead(b,ember,eye[7],(.005,.003,.004))
        for i in range(4):
            h=1.844+.032*i
            fin=[(s*x,y,z) for x,y,z in [
                (.086,.027,1.661+i*.009),(.112,.053,1.681+i*.012),
                (.145+.005*i,.003,1.723+i*.019),(.209-.018*i,-.102,h),
                (.151-.014*i,-.068,h-.042),(.102,-.043,1.708+i*.017)]]
            f.plate(b,iron,fin,(s*.009,.005,0),.09,1.18)
            f.tube(b,gold if i==3 else steel,[Vector(p)+Vector((s*.009,.006,0)) for p in fin[1:4]],.0033,9,.15)
        f.bead(b,gold,(s*.113,.039,1.69),(.013,.029,.03),18)
        f.bead(b,iron,(s*.124,.044,1.69),(.008,.019,.02),18)
        trace(b,gold,[(s*.078,1.694),(s*.058,1.743),(s*.017,1.809)],.0025)
    f.plate(b,iron,[(0,.075,1.806),(.018,.135,1.689),(.01,.161,1.627),
                    (0,.149,1.554),(-.01,.161,1.627),(-.018,.135,1.689)],(0,.01,0),.12,.87)
    f.tube(b,gold,[(0,.084,1.814),(0,.155,1.689),(0,.18,1.614),(0,.15,1.554)],.0036,10,.4)
    # Layered faulds, with bronze inlay following the curvature of each plate.
    for s in (-1,1):
        for i in range(4):
            trace('Chest',gold if i==0 else steel,
                  [(s*.012,1.27-i*.042),(s*.074,1.295-i*.037),
                   (s*.126,1.344-i*.036),(s*.151,1.366-i*.035)],.0046 if not i else .0035)
        for i in range(4):
            trace('Chest',gold,[(s*.044,1.296+i*.012),(s*(.071+.011*i),1.319+.014*i),
                                 (s*(.097+.009*i),1.36+.008*i)],.00155)
        trace('Chest',gold,[(.006*s,1.398),(.066*s,1.409),(.126*s,1.427)],.004)
        for i in range(12):
            t=i/11
            p=fitted(s*(.028+.136*t),1.341+.08*t*t,.009)
            f.link('Chest',gold,p,(s*.0085,0,.006),(0,.005*sin(i*pi/2),.0053*cos(i*pi/2)),.00194)
    f.bead('Chest',iron,(0,.169,1.339),(.047,.016,.054),24)
    f.link('Chest',gold,(0,.181,1.339),X*.039,Z*.046,.0048,48)
    f.plate('Chest',gold,[(0,.184,1.389),(.023,.184,1.34),(0,.184,1.265),(-.023,.184,1.34)],
            (0,.008,0),.13,.77)
    f.bead('Chest',ember,(0,.199,1.341),(.007,.005,.014))
    for side,s in [('Left',-1),('Right',1)]:
        arm=side+'UpperArm'
        # Overlapping dished pauldrons with raised fluting and a rolled rim.
        for i in range(4):
            radius=.157-i*.017
            start=.137+.054*i
            def bell(a,t):
                k=radius*(.79+.22*sin(t*pi*.77))*(1+.05*cos(10*a))
                return (s*(start+t*.102+.023*sin(a)),k*cos(a),1.42+k*sin(a)+.028)
            ang=np.linspace(-.48,pi+.42,64)
            f.grid(arm,iron,[[bell(a,t) for a in ang] for t in np.linspace(0,1,13)])
            for t,mat,r in [(1,gold,.0048),(.93,steel,.0031)]:
                f.tube(arm,mat,[bell(a,t) for a in ang],r)
            for a in np.linspace(-.38,3.54,10):
                f.tube(arm,steel,[bell(a,t) for t in np.linspace(.075,.96,11)],.0028)
                f.bead(arm,gold,bell(a,.83),.0042,8)
        for i in range(3):
            y=(i-1)*.067
            blade=[(s*x,y,z) for x,z in [(.146,1.519),(.211,1.594),(.129+i*.019,1.67-i*.021),
                                         (.163,1.59),(.109,1.551)]]
            f.plate(arm,iron,blade,(0,.024,0),.11,.65)
            f.tube(arm,gold,[Vector(p)+Y*.025 for p in blade[:3]],.004,10,.25)
        for j in range(4):
            z=.97-j*.064
            limb=side+'UpperLeg'
            path=[]
            for a in np.linspace(-.11,1.78,38):
                x=s*(.121+(.11-.009*j)*sin(a))
                path.append((x,(.146-.009*j)*cos(a)+.019,z-.066-.027*cos(a)))
            f.grid(limb,iron,[[(x,y-.009*(1-t),h+.086*(1-t)) for x,y,h in path] for t in np.linspace(0,1,8)])
            f.tube(limb,gold if j in (0,3) else steel,path,.0035)
            for i in [3,18,33]:
                f.bead(limb,gold,Vector(path[i])+Z*.01,.0047)
        for i in range(3):
            z=.534-i*.035
            p=[(s*.11+.086*sin(a),.092*cos(a),z+.025*cos(2*a)) for a in np.linspace(-1.42,1.42,42)]
            f.tube(side+'LowerLeg',gold if not i else steel,p,.005)
        for i in range(4):
            x=s*(.577+i*.046)
            r=.073-.008*i
            f.link(side+'LowerArm',gold if i in (0,3) else steel,(x,0,1.42),Y*r,Z*r,.0037,42)

    # Reinforce the wooden shield, mounting the same split diamond as the cuirass.
    b='LeftLowerArm'
    def shield(u,v,d=0):
        return Vector((-.616+v,.174+d-.28*u*u-.40*v*v,1.42+u))
    border=[(-.157,.227),(.137,.213),(.158,.158),(.150,.026),(.106,-.121),
            (.033,-.224),(-.019,-.264),(-.079,-.211),(-.143,-.103),(-.168,.037)]
    border.append(border[0])
    for scale,mat,r in [(.96,steel,.008),(.89,gold,.004),(.82,iron,.003)]:
        path=[]
        for p,q in zip(border,border[1:]):
            for i in range(10):
                u,v=Vector(p).lerp(Vector(q),i/10)*scale
                path.append(shield(u,v))
        f.tube(b,mat,path+[path[0]],r)
    for p,q in zip(border,border[1:]):
        for t in (0,.5):
            u,v=Vector(p).lerp(Vector(q),t)*.92
            f.bead(b,gold,shield(u,v,.004),.008)
    f.bead(b,iron,shield(0,0),(.084,.032,.082),28)
    for r in (.048,.075):
        f.link(b,gold,shield(0,0,.022),Z*r,X*r,.004,56)
    f.plate(b,gold,[shield(u,v,.027) for u,v in [(0,.179),(.032,.025),(0,-.196),(-.032,.025)]],
            (0,.012,0),.1,1.3)
    for s in (-1,1):
        for i in range(5):
            v=.07-i*.029
            pts=[shield(s*u,v+z,.026) for u,z in [(.021,0),(.076,.03),(.117-i*.008,.077),
                                                     (.096-i*.007,.021),(.045,-.012)]]
            f.plate(b,gold if i%2==0 else steel,pts,(0,.009,0),.15,.85)
    f.bead(b,iron,shield(0,0,.051),(.028,.014,.028),16)
    f.bead(b,ember,shield(0,0,.063),(.008,.003,.008))
    for s in (-1,1):
        f.tube('RightHand',gold,[(.85+s*x,y,1.432) for x,y in [(0,.052),(.092,.066),(.135,.099),(.13,.124)]],
               [.016,.011,.008,.001])
        f.bead('RightHand',gold,(.85,-.129,1.417),(.029,.031,.029))
        f.tube('RightHand',gold,[(.85,y,1.417+s*.009) for y in (.075,.16,.265,.44)],.0024,7,.2)
    # Bell-shaped, split mantle. The lower edge is staggered, with narrow tears.
    for s in (-1,1):
        def cloth(u,t):
            a=u*1.52
            hem=.041*sin(25*u)+.011*cos(73*u)+.069*max(0,sin(49*u))**12
            w=(.14+.27*t**.75)*(.94+.063*cos(23*u+3*t)+.019*sin(51*u-2*t))
            return (s*(w*sin(a)+.045*t*t),-.083-.10*t-.077*t*t-w*.46*cos(a)+.021*sin(27*u+5*t),
                    1.486-t*(1.215-.25*u*u+hem)-.079*u)
        us=np.linspace(0,1,108)
        f.grid('Chest',wool,[[cloth(u,t) for u in us] for t in np.linspace(0,1,49)])
        for u in (.91,.965,.995):
            f.tube('Chest',welt,[cloth(u,t) for t in np.linspace(.035,.99,42)],.003)
        f.tube('Chest',welt,[cloth(u,.983) for u in us],.0025)
        for i in range(42):
            u=rng.random()
            p=Vector(cloth(u,.998))
            f.tube('Chest',wool,[p,p-Z*.022,p-Z*rng.uniform(.028,.095)+X*.009],.0028,5,.08)
    # Interleaved mail below the gorget.
    for j in range(7):
        for i in range(42):
            a=(i-20.5+.45*(j%2))*.071
            r=.102+.011*j
            pos=(r*sin(a),(.095+.009*j)*cos(a)+.005,1.496-.012*j-.014*cos(a))
            f.link('Chest',steel if (i+j)%3 else iron,pos,(.008*cos(a),-.008*sin(a),0),
                   (.003*sin(a),.003*cos(a),.008),.00158,12,5)
    # Scored steel and small pits concentrated on the exposed upper plates.
    rust=finish('Oxide',(.027,.009,.002),(.194,.063,.015),.31,.74,105,.00064)
    for bone,limits in [('Chest',(.155,1.18,1.398)),('Head',(.07,1.566,1.725))]:
        w,lo,hi=limits
        for i in range(84):
            x=rng.uniform(-w,w)
            z=rng.uniform(lo,hi)
            if abs(x)<.022 or (bone=='Head' and 1.64<z<1.688):
                continue
            c=fitted(x,z,.0011)
            if i%4==0:
                t=rng.uniform(.003,.013)
                f.tube(bone,steel if i%3 else rust,[c,fitted(x+t*.6,z-.005,.0013),
                       fitted(x+t,z-.011,.0012)],.00093,5,.11)
            else:
                f.bead(bone,rust,c,rng.uniform(.00052,.00193),6)
    f.build('Dusk_Regalia',1)
    # Add width without changing the bind points at elbows and wrists.
    for obj in skin.parent.children:
        if obj.type!='MESH':
            continue
        coords=data(obj.data.vertices,'co',3)
        x,y,z=coords.T.copy()
        a=np.abs(x)
        if obj==skin:
            cloth_ids=np.unique([i for p in obj.data.polygons if p.material_index in (7,8) for i in p.vertices])
            panel=cloth_ids[(z[cloth_ids]<1.02)&(y[cloth_ids]>.08)]
            coords[panel,0]*=.466
            coords[panel,1]+=.032*ease(1.015,.91,z[panel])
        torso=ease(.87,1.23,z)*ease(1.46,1.54,z)*ease(.41,.19,a)
        legs=ease(1.03,.86,z)*ease(.04,.31,z)
        coords[:,0]+=x*.145*torso+np.sign(x)*(a-.11)*.127*legs
        coords[:,1]+=y*(.142*torso+.128*legs)
        shield_mask=(x<-.354)&(y>.085)
        coords[shield_mask,0]+=(x[shield_mask]+.616)*.224
        coords[shield_mask,2]+=(z[shield_mask]-1.42)*.23
        blade=(x>.79)&(y>.065)
        coords[blade,1]+=(y[blade]-.065)*.212
        coords[blade,0]+=(x[blade]-.85)*.20
        store(obj.data.vertices,'co',coords)
        obj.data.update()
    smooth=skin.modifiers.new('Forged surface','SUBSURF')
    smooth.subdivision_type='SIMPLE'
    smooth.levels=smooth.render_levels=1
    skin.modifiers.move(len(skin.modifiers)-1,0)
