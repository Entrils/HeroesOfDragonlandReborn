"""Generate Borderwood battlefield geometry. Run with Python, then use the Unity field kit importer.
The interchange stores triangle corners in Unity local coordinates and semantic material slots.
"""
from pathlib import Path
import math
import random
import struct
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
TAU = math.tau


class Shape:
    def __init__(self, lod):
        self.lod = lod
        self.faces = []
        self.rng = random.Random(351)

    def face(self, points, slot):
        points = np.array(points, dtype=float)
        axis = np.argmax(abs(np.cross(points[1]-points[0], points[2]-points[0])))
        uv = points[:, [(axis+1)%3, (axis+2)%3]]
        for k in range(1,len(points)-1):
            self.faces.append((slot, [(points[i],uv[i]) for i in (0,k,k+1)]))

    def solid(self, rows, slot):
        # Rows spiral counterclockwise in the x/z plane, viewed from below.
        self.face(rows[0],slot)
        for lower,upper in zip(rows,rows[1:]):
            for i in range(len(lower)):
                j=(i+1)%len(lower)
                self.face([lower[i],upper[i],upper[j],lower[j]],slot)
        self.face(rows[-1][::-1],slot)

    def block(self,x,y,z,w,h,d,slot,cut=.075):
        corner=min(w,d)*cut
        ring=[(-w/2+corner,-d/2),(w/2-corner,-d/2),(w/2,-d/2+corner),
              (w/2,d/2-corner),(w/2-corner,d/2),(-w/2+corner,d/2),(-w/2,d/2-corner),(-w/2,-d/2+corner)]
        bevel=min(h*.18,corner*.55)
        self.solid([[(x+a*s,level,z+b*s) for a,b in ring] for level,s in
                    [(y, .94),(y+bevel,1),(y+h-bevel,1),(y+h,.94)]],slot)

    def rings(self,center,levels,n,slot,rough=0):
        x,z=center
        jitter=[1+self.rng.uniform(-rough,rough) for _ in range(n)]
        rows=[]
        for y,rx,rz,dx,dz,twist in levels:
            rows.append([(x+dx+rx*jitter[i]*math.cos(i*TAU/n+twist),y,
                          z+dz+rz*jitter[i]*math.sin(i*TAU/n+twist)) for i in range(n)])
        self.solid(rows,slot)

    def drum(self,x,y,z,rx,rz,h,slot,n=10):
        self.rings((x,z),[(y,rx,rz,0,0,0),(y+h,rx,rz,0,0,0)],n,slot)

    def beam(self,a,b,r,slot,n=6,tip=None):
        a,b=np.array(a),np.array(b)
        direction=b-a; direction=direction/np.linalg.norm(direction)
        helper=np.array([0,1,0]) if abs(direction[1])<.9 else np.array([1,0,0])
        u=np.cross(helper,direction); u=u/np.linalg.norm(u)
        v=np.cross(u,direction)
        self.solid([[p+rad*(u*math.cos(i*TAU/n)+v*math.sin(i*TAU/n)) for i in range(n)]
                    for p,rad in [(a,r),(b,tip if tip is not None else r)]],slot)

    def arch(self):
        for x in (-.43,.43):
            self.block(x,0,0,.14,.53,.90,"stone")
            self.block(x,.49,0,.17,.055,1,"dress")
        n=13 if self.lod==0 else 9
        for i in range(n):
            a=math.pi*i/n+.004;b=math.pi*(i+1)/n-.004
            poly=[(rx*math.cos(t),.51+ry*math.sin(t)) for rx,ry,t in
                  [(.36,.34,a),(.50,.49,a),(.50,.49,b),(.36,.34,b)]]
            z=.50 if i==n//2 else .46
            back=[(x,y,-z) for x,y in poly];front=[(x,y,z) for x,y in poly]
            self.face(front,"dress");self.face(back[::-1],"dress")
            for k in range(4):
                j=(k+1)%4;self.face([back[k],back[j],front[j],front[k]],"stone")

    def build(self,kind):
        L=self.lod
        if kind in ("Rampart","Breach"):
            rows,cols=(4,4) if not L else (3,3)
            for row in range(rows):
                cuts=[-.5]+[(k+(.43 if row%2 else 0))/cols-.5 for k in range(1,cols)]+[.5]
                for i,(a,b) in enumerate(zip(cuts,cuts[1:])):
                    if kind=="Breach" and row/rows>(1-1.05*(i/(cols-1))) and row:continue
                    self.block((a+b)/2,row/rows,0,b-a-.003,1/rows-.002,.92+self.rng.random()*.08,"stone")
            if kind=="Rampart":
                self.block(0,.015,0,.997,.96,.80,"stone",.012)
                self.block(0,.91,0,1,.09,1.04,"dress")
        elif kind=="Parapet":
            self.block(0,0,0,1,.31,.89,"stone")
            for x in (-.37,0,.37):
                self.block(x,.29,0,.21,.6,.82,"stone");self.block(x,.86,0,.25,.14,1,"dress")
        elif kind=="Bastion":
            self.rings((0,0),[(0,.46,.46,0,0,0),(.09,.49,.49,0,0,0),(.14,.43,.43,0,0,0),
                              (.65,.40,.40,0,0,0),(.77,.49,.49,0,0,0),(.82,.49,.49,0,0,0)],12,"stone")
            for y in (.16,.62,.79):self.drum(0,y,0,.47,.47,.024,"dress",12)
            for i in range(8):
                x=.405*math.cos(i*TAU/8);z=.405*math.sin(i*TAU/8)
                self.block(x,.82,z,.16,.18,.16,"dress")
        elif kind=="Pier":
            self.block(0,0,0,1,.13,1,"dress")
            self.rings((0,0),[(.11,.43,.4,0,0,.39),(.19,.39,.37,0,0,.39),(.78,.32,.32,0,0,.39),(.88,.45,.43,0,0,.39)],8,"stone")
            self.block(0,.86,0,.97,.14,.97,"dress")
        elif kind in ("Portal","GreatArch"): self.arch()
        elif kind=="Tor":
            # A fractured bedrock face and two buttresses sharing an inclined bedding plane.
            for x,z,w,d,h,angle in [(-.08,.04,.42,.45,1,.21),(.25,-.16,.27,.25,.57,.67),(-.32,-.19,.23,.26,.43,.48)]:
                n=9 if not L else 7
                rows=[]
                contour=[(w*math.cos(angle+i*TAU/n)*self.rng.uniform(.85,1.12),
                          d*math.sin(angle+i*TAU/n)*self.rng.uniform(.87,1.10)) for i in range(n)]
                for level,radius in [(0,1),(.26,1.03),(.58,.88),(.85,.76),(1,.57)]:
                    row=[]
                    for a,b in contour:
                        height=h*level*(1+.27*a/w+.12*b/d)
                        row.append((x+a*radius+.09*level,height,z+b*radius-.06*level))
                    rows.append(row)
                self.solid(rows,"rock")
        elif kind in ("Scree","Waymark"):
            count={"Scree":3,"Waymark":5}[kind]
            n=(10 if not L else 7)
            for i in range(count):
                taper=1-.46*i/count; y=i/count
                shift=.10*math.sin(i*1.7)
                self.rings((shift,-shift*.4),[(y,.43*taper,.40*taper,0,0,.12*i),
                    (y+.34/count,.50*taper,.48*taper,0,0,.12*i),
                    (y+.86/count,.42*taper,.44*taper,.018,0,.12*i+.05),
                    (y+1/count,.30*taper,.30*taper,.04,0,.12*i+.06)],n,"rock",.14)
        elif kind=="Thorn":
            for j,(x,z,h) in enumerate([(0,0,1),(-.21,.04,.57),(.20,.03,.43),(.08,-.2,.36)]):
                self.rings((x,z),[(0,.19,.18,0,0,.2),(.35*h,.22,.21,.02,0,.2),
                    (.70*h,.14,.15,.06,.02,.4),(h,.008,.008,.14,.02,.52)],6,"ore" if j else "rock")
        elif kind=="Snag":
            for i in range(6 if not L else 4):
                a=i*TAU/6;x=math.cos(a);z=math.sin(a)
                start=(x*.48,.02,z*.48); bend=(x*.24,.12,z*.26);joint=(.04*x,.37,.03*z)
                self.beam(start,bend,.025,"bark",6,.095);self.beam(bend,joint,.095,"bark",6,.115)
                self.beam(joint,(x*.21,.66+.12*(i%2),z*.12),.10,"bark",6,.045)
                self.beam((x*.21,.66+.12*(i%2),z*.12),(x*.32,.94-.08*(i%3),z*.21),.045,"bark",5,.008)
        elif kind=="Cask":
            self.rings((0,0),[(0,.37,.37,0,0,0),(.09,.43,.43,0,0,0),(.48,.49,.49,0,0,0),
                              (.91,.43,.43,0,0,0),(1,.37,.37,0,0,0)],12,"wood")
            for y,r in [(.14,.451),(.47,.50),(.83,.45)]:self.drum(0,y,0,r,r,.055,"iron",12)
            self.drum(.15,.994,.045,.055,.055,.016,"wood",8)
        elif kind=="Splinters":
            for sign in (-1,1):
                self.block(sign*.46,0,.03,.08,1,.65,"iron")
                for i in range(2):
                    self.beam((sign*.46,.18+i*.46,.05),(sign*(.19+i*.05),.09+i*.28,-.38),.052,"wood",5,.014)
        elif kind in ("Crate","Coffer","Reliquary","ChestLid","RelicLid","Door"):
            chest=kind in ("Coffer","Reliquary","ChestLid","RelicLid")
            n=5 if not L else 3
            for i in range(n):
                self.block((i+.5)/n-.5,0,0,.98/n,1,.90,"wood")
            for x in (-.37,.37):
                self.block(x,0,0,.073,1,.98,"iron")
            for y in ((.08,.82) if not chest else (.04,.76)):
                self.block(0,y,0,1,.09,1,"iron" if chest or kind=="Door" else "wood")
            if chest or kind=="Door":
                self.block(0,.40,-.48,.13,.23,.09,"brass");self.block(0,.40,.48,.13,.23,.09,"brass")
            if kind in ("Reliquary","RelicLid"):
                for x in (-.43,.43):
                    self.drum(x,.96,0,.085,.20,.12,"brass",8)
                self.rings((0,0),[(.95,.19,.25,0,0,0),(1.04,.16,.18,0,0,0),(1.16,.025,.025,0,0,0)],6,"ore")
        elif kind=="Stand":
            for x in (-.40,.40):
                self.block(x,0,0,.17,.10,1,"iron");self.block(x,.05,0,.13,.9,.16,"wood")
            for y in (.21,.68):self.block(0,y,0,1,.09,.19,"wood")
            for x in (-.26,-.04,.2):
                self.beam((x,.13,-.14),(x+.11,.93,.12),.025,"wood")
                self.beam((x+.11,.93,.12),(x+.13,1,.14),.055,"iron",4,.005)
        elif kind=="Brazier":
            self.block(0,.07,.29,.40,.84,.30,"iron");self.beam((0,.20,.23),(0,.57,-.19),.08,"iron")
            self.rings((0,-.17),[(.49,.12,.12,0,0,0),(.68,.4,.32,0,0,0),(.75,.44,.34,0,0,0)],8,"iron")
            for i in range(3):self.beam((0,.55,-.17),(.18*math.cos(i*2),1-.06*i,-.17+.12*math.sin(i*2)),.06,"wood")
        elif kind=="Effigy":
            self.block(0,0,0,.78,.08,.75,"wood");self.beam((0,0,0),(0,.93,0),.09,"wood")
            self.beam((-.49,.63,0),(.49,.65,0),.07,"wood")
            self.rings((0,0),[(.34,.16,.19,0,0,0),(.48,.32,.39,0,0,0),(.71,.34,.45,0,0,0),(.78,.19,.25,0,0,0)],10,"cloth")
            self.drum(0,.82,0,.16,.24,.18,"cloth");self.drum(0,.55,0,.34,.43,.045,"wood")
        elif kind in ("Timber","Brace","Slab","Planks","Shingles","Tablet","Pennon","Thread","PennantMark"):
            n={"Planks":4,"Shingles":5}.get(kind,1)
            for i in range(n):
                self.block(0,0,(i+.5)/n-.5,1,1,.985/n,"original",.13 if n==1 else .06)
            if kind=="Pennon" or kind=="PennantMark":
                self.faces.clear()
                contour=[(-.5,1),(.5,1),(.47,.33),(.26,.26),(0,0),(-.36,.18),(-.48,.39)]
                for z,order in [(-.04,1),(.04,-1)]:self.face([(x,y,z+.04*math.sin(x*5)) for x,y in contour[::order]],"original")
        elif kind in ("Token","Plate"):
            self.rings((0,0),[(0,.41,.41,0,0,0),(.16,.5,.5,0,0,0),(.78,.5,.5,0,0,0),(1,.36,.36,0,0,0)],10,"original")
        elif kind=="Sword":
            self.beam((0,0,0),(0,.24,0),.065,"wood",8)
            self.block(0,.23,0,.47,.05,.22,"brass")
            self.rings((0,0),[(.27,.14,.075,0,0,0),(.33,.16,.08,0,0,0),(.84,.12,.055,0,0,0),(1,.006,.003,0,0,0)],4,"iron")
        else: raise ValueError(kind)


KINDS="Rampart Breach Parapet Bastion Pier Portal GreatArch Tor Scree Waymark Thorn Snag Cask Crate Coffer Reliquary ChestLid RelicLid Door Splinters Stand Brazier Effigy Timber Brace Slab Planks Shingles Tablet Pennon Thread PennantMark Token Plate Sword".split()
def emit():
    dest=ROOT/"Builds/BorderwoodAudit/field-kit.bin"
    dest.parent.mkdir(parents=True,exist_ok=True)
    with dest.open("wb") as stream:
        def word(s): 
            encoded=s.encode();stream.write(struct.pack("<B",len(encoded)));stream.write(encoded)
        stream.write(struct.pack("<i",len(KINDS)*3))
        for kind in KINDS:
            for lod in range(3):
                shape=Shape(lod);shape.build(kind)
                word(kind);stream.write(struct.pack("<ii",lod,len(shape.faces)))
                for slot,face in shape.faces:
                    word(slot)
                    for xyz,uv in face:stream.write(struct.pack("<5f",*xyz,*uv))
    print(dest)

if __name__=="__main__":emit()
