"""Plantigrade and digitigrade locomotion, threat display and grounded attacks."""
from math import sin,cos,tau
from mathutils import Vector as V, Quaternion as Q
from border_scout_motion import X,Y,Z,curve,ease
from kinematics import Pose

def clips(wolf):
    if wolf:
        return dict(Idle=198,Walk=58,Trot=39,Gallop=28,Threat=85,Bite=48,Hit=24,Death=80)
    return dict(Idle=246,Walk=70,Charge=50,Warning=106,Maul=78,Hit=32,Death=110)

# Forward load, sink, back pitch, neck, jaw, lateral glance
DISPLAY=[
    (0,0,0,0,0,0,0),(.21,-.055,.084,-6,-12,6,9),
    (.46,.018,.024,4,17,28,-6),(.6,.05,.028,5,21,32,1),
    (.74,.032,.039,2,11,22,4),(1,0,0,0,0,0,0)]
BITE=[
    (0,0,0,0,0,0,0),(.31,-.087,.093,-5,-11,11,-8),
    (.49,-.122,.13,-7,-4,25,-5),(.63,.097,.022,2,-7,34,4),
    (.70,.17,.051,-1,-15,2,5),(.79,.135,.07,-3,-9,3,-4),(1,0,0,0,0,0,0)]
MAUL=[
    (0,0,0,0,0,0,0),(.24,-.052,.09,-3,-9,5,4),
    (.48,-.115,.115,16,6,26,-12),(.59,-.068,.068,18,3,32,-14),
    (.70,.115,.098,-3,-15,15,12),(.77,.137,.129,-6,-19,8,15),(1,0,0,0,0,0,0)]

def pose(rig,wolf,clip,t):
    p=Pose(rig,'Pelvis')
    scale=p.b['Pelvis'].head_local.z/(.76 if wolf else .98)
    w=t*tau
    # m/s, stance fraction, phase of left/right fore and hind footfalls
    cycles={'Walk':(1.5,.61,(0,.5,.75,.25) if wolf else (0,.5,.84,.34)),
            'Charge':(2,.52,(0,.5,.78,.28)),
            'Trot':(3.1,.42,(0,.5,.5,0)),
            'Gallop':(5.5,.22,(.08,.22,.59,.72))}
    stride=cycles.get(clip)
    breath=sin(w)
    push=drop=pitch=nod=jaw=turn=sway=roll=fall=kick=0
    if stride:
        run=clip=='Gallop'
        beat=w if run else 2*w
        pitch=(6 if run else 1.15)*sin(beat-.8)
        drop=(.058 if run else .023)*cos(beat-1)
        sway=(.018 if wolf else .043)*sin(w+.57)
        roll=(1.9 if wolf else 3.4)*sin(w)
        nod=-pitch*.64+2.7*sin(beat-1.6)
        jaw=9 if wolf else 3
    elif clip=='Idle':
        pitch=1.1*breath
        nod=3.5*sin(w-.5)
        turn=(13 if wolf else 9)*sin(w)+4*sin(2*w)
        jaw=2+2*sin(3*w)
        sway=.016*sin(w-.9)
    elif clip=='Hit':
        push,drop,pitch,nod,jaw,turn=curve(t,[(0,0,0,0,0,0,0),
            (.21,-.075,.026,3,15,18,24),(.48,-.04,.073,-2,-7,8,9),(1,0,0,0,0,0,0)])
    elif clip=='Death':
        fall=ease(t,.27,.76)
        kick=ease(t,.12,.43)*(1-ease(t,.58,.97))
        drop=(.43 if wolf else .51)*ease(t,.1,.64)
        roll=84*fall+7*ease(t,.6,.73)*(1-ease(t,.74,.88))
        sway=.18*fall
        nod=-18*kick
        jaw=14*fall
    else:
        push,drop,pitch,nod,jaw,turn=curve(t,BITE if clip=='Bite' else MAUL if clip=='Maul' else DISPLAY)
    p.delta=V((sway,push,-(.084 if wolf else .091)-drop))*scale
    p.q['Pelvis']=Y(roll)@X(-pitch*.35)
    p.q['Spine']=Y(roll)@X(pitch*.68)
    p.q['Chest']=Y(roll)@X(pitch)@Z(turn*.18)
    p.q['Neck']=Y(roll)@Z(turn*.66)@X(nod*.72+pitch*.45)
    p.q['Head']=Y(roll)@Z(turn)@X(nod+pitch*.45)
    p.q['Jaw']=p.q['Head']@X(-jaw)
    for side,s in [('L',-1),('R',1)]:
        flick=sin(w*3+s)*max(0,sin(w+s))**6 if clip=='Idle' else 0
        p.q['Ear.'+side]=p.q['Head']@X(jaw*.8+flick*18)@Y(s*(jaw*.35+4*flick))
        for pair,is_front in [('Fore',True),('Hind',False)]:
            upper,lower,paw,toe=[pair+part+'.'+side for part in ('Upper','Lower','Pastern','Toe')]
            rest=p.b[paw].head_local
            target=rest.copy()
            curl=0
            if stride:
                speed,stance,phase=stride
                u=(t-phase[(0 if is_front else 2)+int(s>0)])%1
                travel=stance*.5-u
                if u>stance:
                    swing=(u-stance)/(1-stance)
                    travel+=swing*swing*(3-2*swing)
                    lift=sin(swing*tau*.5)**2
                    target.z+=scale*lift*(.21 if run else .105 if wolf else .092)
                    curl=-lift*(34 if wolf else 19)
                target.y+=travel*speed*clips(wolf)[clip]/60
            elif clip=='Maul' and is_front:
                if s>0:
                    out,reach,height,curl=curve(t,[(0,0,0,0,0),(.32,.08,0,.24,-21),
                        (.53,.25,.13,.96,-31),(.63,.12,.58,.71,-11),
                        (.7,-.21,.56,.27,-22),(.79,-.08,.2,0,0),(1,0,0,0,0)])
                    target+=V((out,reach,height))*scale
                else:
                    target.z+=scale*.16*ease(t,.29,.48)*(1-ease(t,.59,.7))
            elif clip=='Bite':
                reach=ease(t,.46,.69)*(1-ease(t,.72,1))
                target.y+=scale*reach*(.27 if is_front else .145)
                target.z+=scale*.12*sin(tau*.5*ease(t,.43,.69))**2
            elif clip=='Death':
                offset=rest-p.b['Pelvis'].head_local
                folded=p.head('Pelvis')+Y(roll)@(offset+scale*V((s*.02,.16 if is_front else -.10,.21+.12*kick)))
                target=target.lerp(folded,ease(t,.12,.56))
                curl=-26*fall
            p.limb(upper,lower,target,Y(roll)@V((s*.16,-1 if is_front else 1,0)))
            p.q[paw]=Y(roll)@X(curl)
            p.q[toe]=Y(roll)@X(curl*.47)
    if wolf:
        for i in range(1,6):
            wag=(10 if stride else 6)*sin(w-.53*i)*(1-fall)
            p.q['Tail.'+str(i)]=Y(roll)@Z(wag*i*.48)@X(-jaw*.42+3*sin(w-.47*i))
    else:
        p.q['Tail']=p.q['Pelvis']@Z(5*sin(w))
    return p
