"""Shared cloth and metalwork for the Dusk ranged combatants."""
from math import sin,cos,pi,tau
import numpy as np
from mathutils import Vector
from dusk_forge import X,Y,Z,finish


def materials():
    return dict(
        black=finish('Pitch',(.002,.003,.004),(.012,.009,.009),.08,.83,26,.0004),
        metal=finish('Blued steel',(.008,.013,.022),(.116,.139,.151),.89,.365,42,.00072),
        gold=finish('Fire gilt',(.054,.021,.006),(.535,.304,.101),.84,.337,31,.00075),
        cord=finish('Worn braid',(.034,.013,.005),(.299,.153,.045),.37,.622,44,.001),
        hide=finish('Russet hide',(.012,.005,.003),(.142,.046,.017),.13,.561,26,.0014),
        hide2=finish('Smoke cured leather',(.005,.004,.004),(.054,.024,.013),.18,.546,29,.0011),
        ivory=finish('Carved bone',(.091,.059,.03),(.544,.428,.278),.078,.466,32,.00073))


def hood(f,cloth,lining,edge,cord,mage):
    # The opening forms an arch in front of the mask. Rolls widen at the shoulders.
    bone='Head'
    def point(a,t):
        u=abs(a)
        fold=.009*sin(18*a+5*t)+.004*cos(31*a-6*t)
        r=.146+.027*u**4+fold
        x=r*sin(a*pi*.68)*(1+.39*u*u)+.007*t
        z=1.682+.143*cos(a*pi*.68)-.143*u**3
        z+=.032*max(0,1-7*u)**2+(.044 if mage else .003)
        z+=.083*sin(pi*t)*(1-u*.8)-.117*t**5+.57*fold
        y=.178-.139*u**1.65+.016*sin(11*a+.85)-.384*t+.049*u*t
        x*=1-.414*t**4
        if mage:
            x*=1.067
            z-=.051*u
        else:
            z-=.064*(1-t)**3*(1-u)**1.4
        return Vector((x,y,z))
    arc=np.linspace(-1,1,111)
    f.grid(bone,cloth,[[point(a,t) for a in arc] for t in np.linspace(0,1,35)])
    f.grid(bone,lining,[[point(a,t)*.964+Z*.057 for a in arc] for t in np.linspace(0,.35,9)])
    f.grid(bone,lining,[[point(a,0),point(a,0)*.964+Z*.057] for a in arc])
    f.grid(bone,cloth,[[point(a,1).lerp(Vector((0,-.165,1.56)),t) for a in arc]
                       for t in np.linspace(0,.998,9)])
    for offset,mat,r in [(0,edge,.0052),(.031,cord,.0023),(.056,edge,.0027)]:
        f.tube(bone,mat,[point(a,offset) for a in arc],r)
    for a in np.linspace(-.97,.97,83):
        f.tube(bone,cord,[point(a,.012)+Y*.002,point(a+.009,.032)+Y*.001],.00128,5)
    for a in [-1,1]:
        f.tube(bone,edge,[point(a,t) for t in np.linspace(0,1,40)],.0046)


def chain(f,bone,mat,start,end,dip,count,r):
    a,b=Vector(start),Vector(end)
    for i in range(count+1):
        t=i/count
        c=a.lerp(b,t)-Z*(dip*4*t*(1-t))
        u=(b-a-Z*(dip*4*(1-2*t)))/count
        v=u.normalized().cross(Y).normalized()
        f.link(bone,mat,c,u*.815,(v if i%2 else .83*Y+.4*v)*r*1.94,r,12,5)


def diamond(f,bone,c,w,h,frame,stone):
    c=Vector(c)
    for r,mat in [(1,frame),(.69,stone)]:
        offset=Y*w*(1-r)*.86
        f.plate(bone,mat,[c+offset+X*(x*w*r)+Z*(z*h*r) for x,z in [(0,1),(1,0),(0,-1),(-1,0)]],
                Y*(.159*w),.16,1.28)


def finish_body(skin):
    modifier=skin.modifiers.new('Embossed surface','SUBSURF')
    modifier.subdivision_type='SIMPLE'
    modifier.levels=modifier.render_levels=1
    modifier.uv_smooth='NONE'
    skin.modifiers.move(len(skin.modifiers)-1,0)
