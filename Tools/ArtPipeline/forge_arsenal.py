"""Blender 4.5: blender -b --factory-startup -P Tools/ArtPipeline/forge_arsenal.py
Mesh dimensions in metres. Z up, -Y front, origin at grip or armour mount.
Run again with -- --lod to generate distance meshes for Unity.
Rank0 through Rank5 are cumulative in both projection and gameplay.
The vertex colour alpha channel encodes metal channels 0..7 and animated flame 8.
"""
import bpy
import bmesh
import sys
from math import sin, cos, pi, tau, sqrt
from mathutils import Vector, Matrix
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODELS = ROOT/'Assets/Art/Arsenal/Resources/Arsenal'
ICONS = ROOT/'Assets/Art/UI/Resources/Dragonland'
ORDERS = ['Vigil', 'Rime', 'Briar']
KINDS = 'Sword Shield Spear Greatsword Greataxe Bow Staff Helm Mantle Cuirass Gauntlet Greave Boot Ring Quiver'.split()
TIERS = 'Common Uncommon Rare Mythic Legendary Arcane'.split()
STEEL, EDGE, GOLD, DARK, HIDE, SOUL, RUNE, WIRE = range(8)
SIDES = (-1, 1)
X,Y,Z = [Vector(v) for v in [(1,0,0),(0,1,0),(0,0,1)]]
# Separate rigid layers can be culled both in Unity and the icon renders.
layers = []


def level(rank):
    global verts, faces, mats, smooth
    verts, faces, mats, smooth = layers[rank]


def skin(rows, mat, soft=True, close=True):
    start, n = len(verts), len(rows[0])
    for j,row in enumerate(rows):
        verts.extend(row)
        if j == 0:
            continue
        for i in range(n):
            a=start+(j-1)*n+i
            b=start+(j-1)*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
            mats.append(mat(i,j) if callable(mat) else mat)
            smooth.append(soft)
    if close:
        faces.extend([tuple(reversed(range(start,start+n))),tuple(range(len(verts)-n,len(verts)))])
        mats.extend([mat(0,1) if callable(mat) else mat]*2)
        smooth.extend([False,False])


def sweep(points, radii, mat, n=16, depth=1, ref=Y, soft=True):
    pts=list(map(Vector,points))
    rows=[]
    for i,p in enumerate(pts):
        tangent=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        u=ref.cross(tangent).normalized()
        v=tangent.cross(u)
        r=radii[i] if isinstance(radii,list) else radii
        rows.append([p+r*(cos(a*tau/n)*u+sin(a*tau/n)*depth*v) for a in range(n)])
    skin(rows,mat,soft)


def rod(x,z,end,r,mat,y=0):
    sweep([(x,y,z),(x,y,end)],r,mat,40)


def orb(p,r,mat,depth=1,height=1,cut=False):
    n,m=(10,5) if cut else (24,14)
    rows=[]
    for i in range(m+1):
        a=pi*(.001+.998*i/m)
        rows.append([(p[0]+r*cos(j*tau/n)*sin(a),p[1]+r*depth*sin(j*tau/n)*sin(a),
                      p[2]-r*height*cos(a)) for j in range(n)])
    skin(rows,mat,not cut)


def seal(x,y,z,r,stretch=1,mat=SOUL):
    orb((x,y,z),r*1.35,DARK,.5,stretch)
    for k in (1,1.22):
        sweep([(x+r*k*cos(i*tau/48),y-r*.32,z+r*k*stretch*sin(i*tau/48)) for i in range(49)],
              r*(.135 if k==1 else .065),GOLD,10)
    orb((x,y-r*.38,z),r,mat,.68,stretch,True)
    for i in range(8):
        a=tau*i/8
        orb((x+r*1.18*cos(a),y-r*.42,z+r*1.18*stretch*sin(a)),r*.135,EDGE,cut=True)


def plate(profile,mat=STEEL,n=64,ribs=0):
    # Closed oval loft, optionally fluted across its cross-section.
    rows=[]
    for entry in profile:
        z,w,d,*off=entry
        row=[]
        for i in range(n):
            a=tau*i/n
            k=1+.026*cos(a*ribs) if ribs else 1
            row.append((w*sin(a)*k,(off[0] if off else 0)-d*cos(a)*k,z))
        rows.append(row)
    skin(rows,mat)


def rim(z,w,d,r,mat=GOLD,dip=0,y=0):
    sweep([(w*sin(tau*i/80),y-d*cos(tau*i/80),z-dip*max(0,cos(tau*i/80))**6)
           for i in range(81)], r,mat,12,ref=Z)


def horn(points,width,mat=GOLD,depth=.68):
    # Cubic spines with a contrasting raised spine.
    a,b,c,d=map(Vector,points)
    pts=[]
    for i in range(33):
        t=i/32
        pts.append(a*(1-t)**3+3*b*t*(1-t)**2+3*c*t*t*(1-t)+d*t**3)
    radii=[width*((1-i/32)**.81+.009) for i in range(33)]
    sweep(pts,radii,mat,20,depth)
    sweep([p-Y*r*depth for p,r in zip(pts,radii)],[r*.105 for r in radii],WIRE,8)


def staff_grip(lo,hi,r):
    rod(0,lo,hi,r,HIDE)
    turns=round((hi-lo)/(r*.85))
    sweep([(r*cos(i*tau/20),r*sin(i*tau/20),lo+(hi-lo)*i/(20*turns))
           for i in range(20*turns+1)],r*.115,DARK,8,ref=Z)
    for end in (lo,hi):
        for j in (-1,0,1):
            rim(end+r*.52*j,r*1.12,r*1.12,r*(.3 if j==0 else .13),GOLD if j==0 else EDGE)


def blade(base,length,w,style):
    # Hollow-ground, ridged or flamberge blade, bevels and recessed inscription.
    def centre(t):
        return [0,w*.85*t**3,w*.38*sin(4*pi*t)*t][style]
    def width(t):
        return w*max(.003,1-t**(8 if style==0 else 4))**.67*(1+.11*cos(12*pi*t)*(style==2))
    rows=[]
    for i in range(97):
        t=i/96
        rows.append([(centre(t)+x*width(t),y*width(t),base+t*length)
                     for x,y in [(-1,0),(-.72,-.16),(-.19,-.25),(0,-.18),(.19,-.25),(.72,-.16),
                                 (1,0),(.72,.16),(.19,.25),(0,.18),(-.19,.25),(-.72,.16)]])
    skin(rows,lambda i,j: [EDGE,STEEL,DARK,DARK,STEEL,EDGE][i%6],False)
    level(2)
    for side in SIDES:
        sweep([(centre(t),side*.216*width(t),base+length*t) for t in (i/100 for i in range(3,83))],
              [w*.061*(1-i/80) for i in range(80)],RUNE,10,ref=X)
        for i in range(6):
            z=base+length*(.08+i*.043)
            sweep([(side*w*.5,-w*.22,z),(0,-w*.25,z+w*.4),(-side*w*.19,-w*.25,z+w*.7)],
                  w*.031,GOLD,8)


def weapon(k,s):
    if k==5:
        staff_grip(-.095,.095,.023)
        for h in SIDES:
            level(0)
            pts=[]
            for i in range(81):
                t=i/80
                x=-[.24,.32,.27][s]*t**1.5 + [.045,.055,.048][s]*sin(t*pi*(2+s))*(1-t*t)
                pts.append((x,0,h*(.09+.715*t)))
            sweep(pts,[.004+.028*(1-i/80)**.6 for i in range(81)],STEEL,28,.58)
            level(1)
            for side in SIDES:
                sweep([(x,side*.016*(1-i/85)**.6,z) for i,(x,y,z) in enumerate(pts)],.0035,GOLD,10)
            for i in range(1,4+s):
                level(min(5,i+1))
                x,y,z=pts[7*i]
                horn([(x,0,z),(x+.07,0,z+h*.02),(x+.09,0,z+h*.09),(x+.06,0,z+h*(.12+i*.01))],.027,GOLD if i==1 else DARK)
                seal(x,-.018,z,.012)
            level(0)
            tip=pts[-1]
            sweep([tip,(tip[0],0,0)],.002,RUNE,10)
        return
    if k in (0,3):
        heavy=k==3
        base=.115 if not heavy else .21
        staff_grip(-base,base,.021 if not heavy else .026)
        orb((0,0,-base-.038),.039,GOLD,.9,1.28)
        level(1)
        seal(0,-.032,-base-.038,.02)
        w=.038 if not heavy else .081
        level(0)
        plate([(base-.018,.155,.022),(base,.17,.028),(base+.023,.139,.017)],STEEL)
        level(3)
        if heavy:
            for h in SIDES:
                horn([(0,0,.32),(h*.235,0,.42),(h*.14,0,.5),(h*.186,0,.641)],.048,STEEL)
                horn([(0,-.034,.23),(h*.062,-.037,.42),(h*.058,-.029,.54),(0,-.032,.805)],.023,GOLD)
                seal(h*.077,-.033,.399,.018,1.9)
        level(0)
        blade(base,.9 if not heavy else 1.28,w,s)
        for h in SIDES:
            for j in range(2+int(heavy)):
                level(2+j)
                d=[1,-1,1][s]*(-1)**j
                size=(.225-.045*j)*(1+.25*heavy)
                horn([(0,0,base),(h*size*.6,0,base-d*.1),(h*size,0,base+d*.03),
                      (h*size*(.83 if s else 1.1),0,base+d*(.13 if s else .07)-j*.03)],.041-j*.008,GOLD if j==0 else STEEL)
            level(1)
            horn([(0,-.022,base),(h*w,-.03,base+.04),(h*w*.65,-.022,base+.14),(0,-.018,base+.21)],w*.34,DARK)
        level(2)
        seal(0,-.055,base,.034+.011*heavy,1.38)
        return
    rod(0,-.67,1,.022,DARK)
    staff_grip(-.225,.21,.023)
    for z in (-.64,-.42,.39,.61,.8,.93):
        level(1 if z in (-.64,.93) else 2)
        plate([(z-.049,.021,.021),(z,.032,.032),(z+.049,.021,.021)],STEEL,48,8)
        for i in (-1,0,1):
            rim(z+i*.012,.029,.029,.004,GOLD)
    level(2)
    for h in SIDES:
        sweep([(.022*sin(i*.16),h*.022*cos(i*.16),.23+i*.006) for i in range(113)],.0028,RUNE,8,ref=Z)
    level(0)
    horn([(0,0,-.65),(0,0,-.68),(0,0,-.76),(0,0,-.84)],.031,EDGE)
    if k==2:
        blade(.97,.49,.075,s)
        for h in SIDES:
            level(3)
            horn([(0,0,.92),(h*.17,0,.99),(h*.09,0,1.12),(h*[.13,.19,.055][s],0,[1.22,.84,1.32][s])],.036,GOLD)
        level(2)
        seal(0,-.044,.994,.031,1.65)
    if k==4:
        plate([(.738,.024,.023),(.799,.092,.044),(.877,.103,.057),
               (.956,.089,.045),(1.026,.028,.027)],STEEL,48,8)
        blade(1,.17,.047,0)
        for h in SIDES:
            level(0)
            if s==1 and h==-1:
                horn([(0,0,.92),(-.14,0,.96),(-.24,0,.92),(-.29,0,.775)],.083)
                continue
            rows=[]
            for j in range(73):
                t=j/72
                a=(t-.5)*[2.15,2.7,1.74][s]
                outer=.37+.018*sin(7*pi*t)*(s==2)
                inner=.037+.158*abs(t*2-1)**.65
                rows.append([(h*(inner+(outer-inner)*u)*cos(a),v*.047,
                              .898+(inner+(outer-inner)*u)*sin(a)-.11*(1-t)**2)
                             for u,v in [(0,-.52),(.18,-.93),(.8,-.4),(1,0),(.8,.4),(.18,.93),(0,.52)]])
            skin(rows,lambda i,j:[GOLD,STEEL,EDGE,EDGE,STEEL,GOLD,DARK][i],False)
            for j,x in enumerate((.12,.18,.24)):
                level(2+j)
                horn([(0,-.04,.91),(h*x,-.05,1.02),(h*x,-.047,.79),(h*(x+.04),-.025,.77)],.019,GOLD)
        level(2)
        seal(0,-.069,.91,.057,1.33)
    if k==6:
        rod(0,.92,1.151,.027,STEEL)
        orb((0,0,1.18),.057,STEEL,1,1.44,True)
        for i in range(4+s):
            level(1+i%3)
            a=tau*i/(4+s)
            horn([(0,0,.91),(.25*cos(a),.22*sin(a),1.04),(.09*cos(a),.08*sin(a),1.23),
                  ([.12,.23,.05][s]*cos(a),.12*sin(a),1.38+.086*sin(a*3+1))],.04,STEEL if i%2 else GOLD)
        level(2)
        seal(0,0,1.185,.084,1.1+.32*s)
        for j in range(s+1):
            level(3+j)
            sweep([(.18*cos(t),.046*sin(t)*j,1.18+.18*sin(t)) for t in (i*tau/96 for i in range(97))],.0065,GOLD,12)


def shield(s):
    def point(a,t):
        k=1 if s==0 else (1+.075*cos(8*a) if s==1 else 1+.17*cos(5*a))
        return Vector((.355*sin(a)*k*t*(1 if s==0 else .86+.24*cos(a)),
                       -.115+.093*t*t,(.36 if s==0 else .473)*cos(a)*k*t))
    skin([[point(i*tau/144,j/32) for i in range(144)] for j in range(1,33)],STEEL)
    for t,r,m in [(.98,.021,GOLD),(.88,.009,EDGE),(.79,.005,WIRE),(.45,.01,GOLD)]:
        level(0 if t>.9 else 1 if t>.8 else 2)
        sweep([point(i*tau/144,t) for i in range(145)],r,m,12,ref=Y)
    level(1)
    for i in range(32):
        orb(point(i*tau/32,.923),.013,EDGE,cut=True)
    for i in range(8+s*2):
        level(2+i%2)
        a=i*tau/(8+s*2)
        horn([point(a,.18),point(a-.18,.35)-Y*.04,point(a+.06,.57)-Y*.042,point(a,.835)],.037,GOLD if i%2==0 else DARK)
    level(2)
    seal(0,-.139,0,.083,1+.22*s)
    level(0)
    rod(0,-.17,.17,.022,HIDE,.04)
    for h in SIDES:
        sweep([(0,.04,h*.17),(0,-.07,h*.17)],.022,DARK,ref=X)


def armour(k,s):
    if k==13:
        for i in (-1,0,1):
            level(abs(i))
            sweep([(.012*cos(a),.012*sin(a),.0025*i) for a in (j*tau/112 for j in range(113))],
                  .002 if i==0 else .0012,GOLD if i else STEEL,24,ref=Z)
        level(3)
        for i in range(2,15):
            a=i*tau/16
            orb((.013*sin(a),-.013*cos(a),0),.0014,SOUL if i%2 else EDGE,cut=True)
        for h in SIDES:
            for d in SIDES:
                horn([(h*.011,-.007,0),(h*.008,-.014,d*.003),(h*.005,-.014,d*.009),
                      (h*.002,-.015,d*(.006+s*.003))],.0021)
        level(2)
        seal(0,-.015,0,.005,1+.29*s)
        return
    if k==7:
        plate([(-.145,.112,.127),(-.116,.122,.138),(-.02,.134,.159),(.049,.135,.154),
               (.093,.122,.14),(.131,.087,.11),(.155,.041,.046),(.16,.003,.003)],STEEL,96,12)
        for h in SIDES:
            # Curved separate eye sockets and visor ridges.
            eye=[(h*.115*t,-.17+.077*t*t,.018+t*t*.023) for t in (i/32 for i in range(33))]
            for dz,r,m in [(0,.021,DARK),(0,.004,SOUL),(.022,.008,GOLD),(-.021,.006,EDGE)]:
                level(0 if m==DARK else 1)
                sweep([Vector(p)+Z*dz-Y*(.02 if m==SOUL else 0) for p in eye],r,m,16)
            level(0)
            for i in range(5):
                x=.022+i*.016
                sweep([(h*x,-.155+x*x*4,-.115+x*.27),(h*x,-.164+x*x*4,-.034)],.0046,DARK)
            for i in range(1+s):
                level(2+i)
                horn([(h*.099,0,.028),(h*.22,-.076,.05),(h*(.175+i*.043),.02,.16),
                      (h*[.148,.276,.104][s],.07+i*.04,.29-.057*i)],.045-.008*i,GOLD if not i else DARK)
            level(3)
            horn([(0,-.148,.05),(h*.043,-.156,.098),(h*.049,-.088,.18),(h*.032,0,.21+s*.03)],.019,GOLD)
        level(0)
        horn([(0,-.15,.087),(0,-.21,.016),(0,-.171,-.062),(0,-.144,-.149)],.02,GOLD)
        rim(-.125,.121,.137,.007,GOLD,.02)
        level(2)
        seal(0,-.151,.089,.021,1.66)
        return
    # Pauldron, cuirass, vambrace/glove, greave, sabaton.
    w,d,height=[(.136,.17,.115),(.236,.171,.245),(.069,.065,.092),(.082,.091,.18),(.087,.096,.095)][k-8]
    if k==12:
        for h in SIDES:
            for i in range(s+1):
                level(2+i)
                horn([(h*.058,-.046,-.06),(h*.099,-.072,-.021),(h*.085,-.107,-.01),(h*.063,-.198+i*.036,.055+.024*i)],.018,GOLD)
        level(0)
        for i in range(6):
            pos=-.036*i
            r=.083-.006*i
            plate([(-.096,r,.07,pos),(-.082,r+.004,.07,pos),(-.04-i*.006,r,.065,pos),
                   (.035-i*.019,r*.82,.046,pos)],STEEL if i%2==0 else DARK)
            rim(-.069-i*.003,r,.073,.004,GOLD,0,pos)
        horn([(0,-.187,-.055),(0,-.24,-.05),(0,-.284,-.085),(0,-.32,-.062)],.04)
    if k==10:
        for i in range(4):
            x=(i-1.5)*.031
            for j in range(3):
                z=-.04-j*.033+abs(i-1.5)*.013
                orb((x,-.024-j*.008,z),.017,STEEL if j!=1 else GOLD,1.32,1.6)
            orb((x,-.05,-.036+abs(i-1.5)*.013),.008,EDGE,cut=True)
        for i in range(3):
            orb((-.062-i*.009,-.026-i*.013,-.012-i*.026),.025,STEEL if i!=1 else GOLD,1,1.23)
    if k==9:
        # Standing gorget and an inset collar catch the rim light.
        plate([(.189,.164,.142),(.23,.129,.125),(.281,.131,.13)],DARK)
        for z in (.248,.276):
            rim(z,.132,.131,.009)
        for h in SIDES:
            for j in range(3+s):
                level(1+j%4)
                horn([(0,-.187,.105),(h*.14,-.207,.08),(h*.207,-.093,.204-j*.017),
                      (h*(.18-j*.016),-.07,.295-j*.027)],.023,EDGE if j==0 else GOLD)
            for i in range(5):
                orb((h*(.137-i*.005),-.125,-.04*i),.009,GOLD,cut=True)
    if k==11:
        orb((0,-.075,.114),.088,DARK,.62,1.17)
        level(2)
        for h in SIDES:
            horn([(0,-.124,.054),(h*.058,-.143,.127),(h*.066,-.099,.19),(h*.03,-.104,.233+s*.017)],.021,GOLD)
    level(3)
    if s==1:
        for h in SIDES:
            for i in range(3):
                horn([(h*w*.58,-d*.85,height*.26),(h*w*.98,-d*.68,height*.35),
                      (h*w*1.13,-d*.26,height*(.76-.35*i)),(h*w*1.23,0,height*(1.15-.4*i))],
                     w*.133,EDGE)
    if s==2:
        for i in range(7):
            a=(i-3)*.33
            horn([(w*sin(a),-d*cos(a),height*.62),(w*1.12*sin(a),-d*1.14*cos(a),height*.89),
                  (w*1.19*sin(a),-d*1.13*cos(a),height*1.13),(w*1.03*sin(a),-d*.94*cos(a),height*(1.22+.2*(i%2)))],
                 w*.128,DARK if i%2 else GOLD)
    for j in range(3):
        level(0)
        t=-1+j*.41
        r=.77+j*.084
        plate([(height*(t+z),w*(r+f),d*(r+f)) for z,f in [(0,.07),(.06,.069),(.27,.014),(.51,-.045)]],STEEL,72,8+s*2)
        level(1)
        rim(height*t,w*(r+.069),d*(r+.069),w*.033,GOLD)
        rim(height*(t+.09),w*(r+.07),d*(r+.07),w*.014,EDGE)
    level(0)
    plate([(-height*.02,w*.94,d*.95),(.39*height,w*1.04,d*1.09),(.67*height,w,d),
           (.88*height,w*.88,d*.83),(height,w*(.38 if k==8 else .68),d*.69)],STEEL,96,12+s*2)
    level(1)
    rim(height,w*(.38 if k==8 else .68),d*.69,w*.047,GOLD)
    for h in SIDES:
        for j in range(4):
            level(1+j)
            horn([(0,-d*1.035,height*(.43-j*.22)),(h*w*.34,-d*1.09,height*(.25-j*.19)),
                 (h*w*.84,-d*.76,height*(.82-j*.28)),(h*w*.95,-d*.36,height*(.84-j*.26))],
                 w*.105,GOLD if j in (0,3) else DARK)
        if k in (8,11,9):
            for j in range(1+s):
                level(2+j)
                horn([(h*w*.7,j*d*.21,height*.63),(h*w,-d*.15,height*.89),
                      (h*w*1.04,j*d*.27,height*1.13),(h*w*(1.17-.08*j),d*.39,height*(1.64-.19*j if k==8 else 1.07))],
                     w*(.195 if k==8 else .093),GOLD if j==0 else DARK)
        level(2)
        for j in range(7):
            a=.21+j*.2
            orb((h*w*.93*sin(a),-d*.94*cos(a),-height*.512),w*.04,EDGE,cut=True)
    level(2)
    seal(0,-d*1.19,height*.32,w*.155,1.17+s*.29)
    horn([(0,-d*1.1,height*.23),(0,-d*1.11,0),(0,-d*.94,-height*.42),(0,-d*.86,-height)],w*.076,GOLD)



def quiver(s):
    # Fitted leather, folded throat, lower shoe and split feather vanes.
    w=[.109,.091,.122][s]
    if s==0:
        for i in range(3):
            z=-.21+i*.12
            plate([(z,.081+i*.008,.072+i*.007),(z+.026,.077+i*.008,.067+i*.007)],STEEL)
    elif s==1:
        for h in SIDES:
            horn([(h*.058,0,-.265),(h*.149,-.04,-.092),(h*.043,-.063,.123),
                  (h*.125,-.04,.371)],.022,EDGE)
    else:
        for i in range(3):
            for h in SIDES:
                z=-.252+i*.151
                horn([(h*.051,0,z),(h*.163,-.019,z+.031),(h*.15,-.037,z+.067),
                      (h*(.151+.021*i),0,z+.135)],.029,DARK)
    plate([(-.32,.058,.049),(-.28,.071,.061),(.14,w*.92,.082),
           (.25,w,.088),(.29,w+.005,.095)],HIDE,80,6+2*s)
    for z,r in [(-.31,.064),(-.245,.074),(.162,w*.94),(.266,w+.005)]:
        plate([(z-.022,r,.86*r),(z,r+.006,.9*r),(z+.022,r,.86*r)],STEEL,72)
        level(1)
        rim(z+.018,r+.002,.88*r,.005)
        rim(z-.018,r+.002,.88*r,.003,EDGE)
        level(0)
    for j in range(8):
        level([0,0,0,0,1,2,3,4][j])
        a=tau*j/8
        tip=Vector(((-.19+j*.069) if s==1 else (.137+.024*s)*cos(a),
                    .133*sin(a),.568+.06*sin(3*a+s)))
        bottom=Vector((.043*cos(a),.036*sin(a),-.15))
        sweep([bottom,tip],.0068,HIDE if j<4 else STEEL,16)
        for t in (0,.12):
            sweep([tip-Z*(t+.012),tip-Z*t],.008,GOLD,14)
        for h in SIDES:
            d=Vector((.024*h,.006*h,0))
            sweep([tip-Z*.145,tip-Z*.105+d*.5,tip-Z*.051+d*.63,tip-Z*.016+d*(.9+.43*s)],
                  [.002,.011,.014,.002],EDGE if j<4 else SOUL,10,.34)
    for h in SIDES:
        level(1)
        sweep([(h*.038,-.049,-.27),(h*w*.53,-.075,.23)],.006,GOLD)
        for i in range(3):
            level(i+2)
            z=-.21+i*.108
            horn([(0,-.076,z),(h*.04,-.092,z+.02),(h*.131,-.065,z+.065),
                  (h*(.11+.027*s),0,z+.21)],.024,GOLD if i!=1 else STEEL)
    level(2)
    seal(0,-.104,.104,.033,1.66)
    level(3)
    horn([(0,-.095,.06),(0,-.097,-.026),(0,-.074,-.07),(0,-.069,-.212)],.019,SOUL)


def regalia(k,s):
    # Openwork wings, secondary cutting edges, suspended crystals and crowns.
    if k in (0,3):
        base,span,w=(.115,.9,.038) if k==0 else (.21,1.28,.081)
        if s==0:
            level(4)
            for i in range(17):
                h=(-1)**i
                z=base+span*(.19+i*.038)
                x=h*.91*w
                flame=.066+.081*(1+sin(i*4.8))*.5
                sweep([(x*.8,0,z),(x+h*.038,0,z+flame*.36),(x+h*.028,0,z+flame*.77),
                       (x+h*(.029+.027*sin(i)),0,z+flame)],
                      [.021,.016,.009,.0001],8,12,.76)
        for h in SIDES:
            for rank in (3,4,5):
                level(rank)
                t=(rank-2)/3
                r=w*(.98+1.5*t)
                z=base+span*(.17+.16*t)
                offset=(s-1)*.025
                horn([(0,.007,base),(h*r*1.35,.007,z),(h*r*.87,0,z+.17),
                      (h*r+offset,0,base+span*(.48+.134*(rank-3)))],
                     w*(.45-.05*t),STEEL if rank==3 else GOLD if rank==4 else RUNE)
                horn([(h*.035,-.028,base),(h*.128,-.053,base+.008),
                      (h*(.2+.034*t),-.023,base+.142),
                      (h*(.137+.082*t),0,base+.148+.245*t)],.029,STEEL if rank==3 else GOLD)
                seal(h*(.08+.053*t),-.052,base+.042+.081*t,.012+.006*t,1.63)
            level(5)
            for i in range(4):
                z=base+span*(.39+i*.104)
                orb((h*(w*2.35+.053-.012*i),0,z),.014,SOUL,.85,2.52,True)
        return
    if k in (2,4,6):
        for h in SIDES:
            for i in range(3):
                level(i+3)
                z=[.95,.76,.98][(k-2)//2]-i*.074
                r=[.132,.292,.178][(k-2)//2]+i*.047
                horn([(0,-.023,z),(h*.19,-.078,z+.13),(h*r,-.033,z+.067),
                      (h*r*.94,0,z+.29+.119*i)],.028+.007*i,GOLD if i!=2 else RUNE)
                seal(h*r*.74,-.061,z+.111,.017,1.64)
        return
    if k==1:
        for i in range(12):
            a=tau*i/12
            level(3+i%3)
            ray=Vector((sin(a),0,cos(a)))
            r=.34 if not s else .365+.03*cos(2*a)
            cross=Vector((cos(a),0,-sin(a)))
            horn([ray*.234-Y*.066,ray*.34-Y*.129+cross*.041,ray*r-Y*.093,
                  ray*(r+.09+.049*(i%2))-Y*.068],.037,GOLD if i%2 else STEEL)
            orb(ray*r-Y*.096,.017,SOUL,.82,1.47,True)
        return
    if k==5:
        for h in SIDES:
            for i in range(3):
                level(3+i)
                z=.26+i*.092
                horn([(-.048,0,h*z),(.132,-.016,h*(z+.028)),(.145,0,h*(z+.22)),
                      (.04+i*.028,0,h*(z+.31))],.036,GOLD if i!=2 else SOUL)
                horn([(-.05,0,h*z),(-.17,.005,h*(z+.05)),(-.2,.005,h*(z+.07)),
                      (-.21,0,h*(z+.16))],.023,EDGE)
        return
    # Crowns follow the different dimensions of the armour or the quiver mouth.
    w,d,z=[(.133,.151,.093),(.14,.16,.078),(.23,.16,.155),(.068,.065,.057),
           (.084,.11,.131),(.085,.091,.052),(.011,.013,0),(.106,.09,.221)][k-7]
    for i in range(9):
        rank=3 if i in (0,8) else 4 if i%2 else 5
        level(rank)
        a=(i-4)*.36
        r=Vector((w*sin(a),-d*cos(a),0))
        v=r*.98+Z*z
        tip=w*(1.07 if k in (7,8,14) else .68)*(1.08 if rank==5 else .73)
        horn([v*.84,v+r*.33,v+r*.41+Z*tip*.62,v+r*.13+Z*tip],
             w*.144,STEEL if rank==3 else GOLD if rank==4 else RUNE)
        orb(v+r*.317+Z*tip*.33,w*.082,SOUL,.85,1.9,True)
    level(5)
    for h in SIDES:
        horn([(h*w*.54,-d*.84,z),(h*w*1.5,-d,z+w*.33),
              (h*w*1.46,-d*.51,z+w*.79),(h*w*1.27,-d*.31,z+w*1.17)],
             w*.167,GOLD)

def make(k,s):
    layers.clear()
    layers.extend(([],[],[],[]) for _ in TIERS)
    level(0)
    if k==1:
        shield(s)
    elif k<7:
        weapon(k,s)
    elif k==14:
        quiver(s)
    else:
        armour(k,s)
    regalia(k,s)
    name=ORDERS[s]+KINDS[k]
    bpy.ops.object.select_all(action='DESELECT')
    parts=[]
    for rank in range(6):
        level(rank)
        assert verts,(name,rank)
        part=make_part('Rank'+str(rank)+'_'+name)
        parts.append(part)
        if '--lod' in sys.argv:
            lod=part.modifiers.new(name='Distance', type='DECIMATE')
            lod.ratio=.14
            lod.use_collapse_triangulate=True
    if '--icons' not in sys.argv:
        distant='--lod' in sys.argv
        folder=MODELS/'Distance' if distant else MODELS
        folder.mkdir(exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=str(folder/(name+('LOD' if distant else '')+'.fbx')),
            use_selection=True, axis_forward='-Z',axis_up='Y',bake_space_transform=True,bake_anim=False,
            use_mesh_modifiers=distant,colors_type='SRGB',add_leaf_bones=False)
    print(name,[len(part.data.loop_triangles) for part in parts],flush=True)
    return parts


def make_part(name):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    mesh.polygons.foreach_set('use_smooth',smooth)
    mesh.polygons.foreach_set('material_index',mats)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    colors=mesh.color_attributes.new(name='Metal',type='BYTE_COLOR',domain='CORNER')
    from array import array
    data=array('f')
    for p in mesh.polygons:
        data.extend([1,1,1,p.material_index/8]*len(p.vertices))
    colors.data.foreach_set('color_srgb',data)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    sc.collection.objects.link(obj)
    obj.select_set(True)
    return obj


def material(label,color,metal,rough,power=0):
    m=bpy.data.materials.new(label)
    m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Metallic'].default_value=metal
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Emission Color'].default_value=(*color,1)
    bs.inputs['Emission Strength'].default_value=power
    return m


def palette(t,s):
    color=[(.11,.033,.014),(.06,.71,.21),(.03,.32,1),(.67,.08,1),(1,.33,.02),(.13,.96,1)][t]
    steel=[(.115,.108,.103),(.058,.096,.16),(.086,.042,.054)][s]
    gold=[(.52,.265,.079),(.44,.49,.59),(.48,.16,.058)][s]
    if t<2:
        gold=[(.17,.14,.12),(.32,.23,.14)][t]
    if t==0:
        steel=(.153,.143,.134)
    out=[material('plate',steel,.82,.29),material('honed',(.64,.64,.65),.9,.21),
         material('relief',gold,.82,.26),material('black',(.018,.014,.025),.72,.38),
         material('hide',(.061,.017,.012),0,.68)]
    for i in (1,2,4):
        out.append(material('light',color if t>=i else gold,.28 if t>=i else .8,.21,
                            (.57,1.3,2.4,4.7,6.6)[t-1] if t>=i else 0))
    out.append(material('Wick',(.08,.74,1) if t==5 else (1,.122,.009),0,.41,6))
    return out


def stage():
    sc.render.engine='CYCLES'
    sc.cycles.samples=4
    sc.render.threads_mode='FIXED'
    sc.render.threads=8
    sc.cycles.max_bounces=2
    sc.cycles.use_denoising=True
    sc.render.resolution_percentage=100
    sc.render.resolution_x=7*384
    sc.render.resolution_y=3*384
    sc.render.film_transparent=False
    sc.render.image_settings.file_format='PNG'
    sc.render.image_settings.color_mode='RGB'
    sc.world.color=(.108,.112,.148)
    sc.view_settings.look='AgX - Medium High Contrast'
    sc.view_settings.exposure=-.72
    bpy.ops.object.camera_add(location=(0,-30,0),rotation=(pi/2,0,0))
    sc.camera=bpy.context.object
    sc.camera.data.type='ORTHO'
    sc.camera.data.ortho_scale=7
    for pos,power,tint,size in [((-4,-5,5),1450,(1,.79,.57),4),((5,-3,1),1100,(.58,.77,1),3),
                                ((0,2,4),2200,(.91,.89,1),5),((0,-5,-4),670,(1,.49,.22),3)]:
        bpy.ops.object.light_add(type='AREA',location=pos)
        l=bpy.context.object
        l.rotation_euler=(-l.location).to_track_quat('-Z','Y').to_euler()
        l.data.energy=power
        l.data.color=tint
        l.data.shape='DISK'
        l.data.size=size



def pose(parts,k,s,rank,x):
    mat=Matrix.Rotation(.74 if k in (0,2,3,4,5,6) else .43 if k==14 else -.12,4,'Y') @ Matrix.Rotation(
        -.18 if k<7 else (.89 if k==12 else -.49),4,'Z') @ Matrix.Rotation(.61 if k==13 else .19,4,'X')
    points=[mat@v.co for obj in parts[:rank+1] for v in obj.data.vertices]
    lo=Vector([min(p[i] for p in points) for i in range(3)])
    hi=Vector([max(p[i] for p in points) for i in range(3)])
    scale=(.766+rank*.026)/max((hi-lo).x,(hi-lo).z)
    transform=Matrix.Translation(Vector((x,0,1-s))-(lo+hi)*.5*scale) @ Matrix.Scale(scale,4) @ mat
    for i,obj in enumerate(parts):
        obj.hide_render=i>rank
        obj.matrix_world=transform


def backdrop(t):
    # A camera-only enamel ground with a dark core, coloured foot and fine rim.
    m=bpy.data.materials.new('Ground'+TIERS[t])
    m.use_nodes=True
    tree=m.node_tree
    node=tree.nodes.new
    link=tree.links.new
    emit=node('ShaderNodeEmission')
    attr=node('ShaderNodeVertexColor')
    attr.layer_name='Enamel'
    link(attr.outputs[0],emit.inputs[0])
    link(emit.outputs[0],tree.nodes.get('Material Output').inputs[0])
    tint=[(.31,.32,.35),(.028,.38,.136),(.023,.16,.61),(.292,.034,.528),(.57,.154,.014),(.014,.465,.556)][t]
    n=64
    points=[]
    cols=[]
    faces=[]
    for j in range(n+1):
        for i in range(n+1):
            x,y=i/n-.5,j/n-.5
            points.append((x,0,y))
            r=sqrt(x*x+y*y)
            frame=max(abs(x),abs(y))
            f=(.087+.68*(.54-y)**2+.13*r)*(1-.91*(frame*2)**10)
            f+=.65 if i in (1,n-1) or j in (1,n-1) else 0
            f+=.42 if abs(r-.377)<.007 and t>2 and abs(x*y)>.04 else 0
            f*=.91+.079*sin(i*84+j*51)*sin(i*41-j*11)
            cols.extend([.005+c*f for c in tint]+[1])
            if i*j:
                a=len(points)-1
                faces.append((a-n-2,a-n-1,a,a-1))
    mesh=bpy.data.meshes.new('Enamel')
    mesh.from_pydata(points,[],faces)
    mesh.color_attributes.new(name='Enamel',type='FLOAT_COLOR',domain='POINT').data.foreach_set('color',cols)
    mesh.materials.append(m)
    return mesh


def icon_render(group,batch,tiers):
    cols=len(tiers)
    sc.render.resolution_x=cols*384
    sc.camera.data.ortho_scale=cols
    sc.camera.location.x=(cols-1)/2
    grounds=[]
    for x,t in enumerate(tiers):
        for s in range(3):
            bg=bpy.data.objects.new('Ground',grounds_by_tier[t])
            sc.collection.objects.link(bg)
            bg.location=(x,3,1-s)
            bg.visible_shadow=bg.visible_diffuse=bg.visible_glossy=False
            grounds.append(bg)
    for parts,k,s,x in batch:
        t=tiers[x]
        pose(parts,k,s,t,x)
        for obj in parts:
            slots=obj.data.materials
            for i,m in enumerate(palettes[t][s]):
                if len(slots)<=i:
                    slots.append(m)
                else:
                    slots[i]=m
    sc.render.filepath=str(ICONS/('Arsenal'+group+'.png'))
    bpy.ops.render.render(write_still=True)
    for bg in grounds:
        bpy.data.objects.remove(bg,do_unlink=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.world=bpy.data.worlds.new('Vault')
MODELS.mkdir(parents=True,exist_ok=True)
stage()
sc.use_nodes=True
tree=sc.node_tree
glare=tree.nodes.new('CompositorNodeGlare')
glare.glare_type='FOG_GLOW'
glare.quality='HIGH'
glare.inputs['Threshold'].default_value=1.6
glare.inputs['Size'].default_value=.21
tree.links.new(tree.nodes.get('Render Layers').outputs['Image'],glare.inputs['Image'])
tree.links.new(glare.outputs['Image'],tree.nodes.get('Composite').inputs['Image'])
grounds_by_tier=[backdrop(t) for t in range(6)]
palettes=[[palette(t,s) for s in range(3)] for t in range(6)]
render='--export' not in sys.argv and '--lod' not in sys.argv
if render and '--mail' not in sys.argv:
    # Plain grounds for authored sprites and legacy inventory items.
    sc.render.resolution_x=sc.render.resolution_y=192
    sc.camera.data.ortho_scale=1
    for t,mesh in enumerate(grounds_by_tier):
        ground=bpy.data.objects.new('Ground',mesh)
        sc.collection.objects.link(ground)
        sc.render.filepath=str(ICONS/('ArsenalGround'+TIERS[t]+'.png'))
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(ground,do_unlink=True)
    sc.render.resolution_y=3*384
for start,group in [(14,'Quivers'),(0,'Arms'),(7,'Mail')]:
    if '--arms' in sys.argv and start==7 or '--mail' in sys.argv and start!=7:
        continue
    batch=[]
    for order in range(3):
        for kind in range(start,start+(1 if start==14 else 7)):
            parts=make(kind,order)
            batch.append((parts,kind,order,kind%7))
            if render and kind==14:
                for t in range(1,6):
                    copies=[]
                    for obj in parts:
                        clone=obj.copy()
                        clone.data=obj.data.copy()
                        sc.collection.objects.link(clone)
                        copies.append(clone)
                    batch.append((copies,kind,order,t))
    if render:
        if start==14:
            icon_render(group,batch,list(range(6)))
        else:
            for tier in [5,0,4,3,2,1]:
                icon_render(group+TIERS[tier],batch,[tier]*7)
    for parts,*_ in batch:
        for obj in parts:
            bpy.data.objects.remove(obj,do_unlink=True)
