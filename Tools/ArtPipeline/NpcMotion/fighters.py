"""Humanoid motion. Grip and plant points in unscaled rig coordinates."""
from math import sin,cos,tau
from mathutils import Vector as V, Quaternion as Q
from border_scout_motion import X,Y,Z,curve,ease
from kinematics import Pose

# cadence, pursuit speed, stance width, lean, defensive load
STYLE={
    'CastleGuard':(54,3.2,.163,7, .041),
    'NeutralKnight':(56,3.2,.17,10,.056),
    'SparringGuard':(52,3,.145,5,.029),
    'NeutralArcher':(48,4.2,.151,6,.037),
    'NeutralMage':(60,3,.138,4,.028),
    'FortressKing_TeamA':(58,3.2,.178,4,.038),
    'FortressKing_TeamB':(55,3.2,.19,9,.055),
    'StoneWarden':(84,2.8,.224,13,.075)
}

def clips(kind):
    cadence=STYLE[kind][0]
    boss=kind=='StoneWarden'
    result=dict(Idle=cadence*3,Walk=cadence,Run=56 if boss else 36 if kind=='NeutralArcher' else 40)
    if boss:
        result.update(Cleave=93,Sweep=85,Stomp=98,EnragedCleave=72,EnragedStomp=79)
    elif kind=='NeutralArcher':
        result.update(Draw=72,Release=48)
    elif kind=='NeutralMage':
        result.update(Cast=81,Recover=38)
    else:
        result.update(Brace=144,Cleave=cadence+12,Thrust=cadence)
    result.update(Hit=29 if boss else 21,Death=123 if boss else 97)
    return result

def pose(rig,kind,clip,t):
    p=Pose(rig,'Hips')
    scale=p.b['Hips'].head_local.z/.93
    boss=kind=='StoneWarden'
    knight=kind=='NeutralKnight'
    mage=kind=='NeutralMage'
    archer=kind=='NeutralArcher'
    royal=kind.startswith('Fortress')
    training=kind=='SparringGuard'
    prone=clip=='Death' and (royal or kind=='CastleGuard')
    cadence,speed,width,lean,load=STYLE[kind]
    w=t*tau
    wave=sin(w)
    moving=clip in ('Walk','Run')
    run=clip=='Run'
    heavy=clip.startswith('Enraged')
    strike=clip.removeprefix('Enraged')
    brace=clip=='Brace'
    fall=roll=yaw=hip_turn=shift=push=attack=prep=slam=0
    lift=.93-load
    feet={s:(V((s*width,-s*.083,.12)),0) for s in (-1,1)}
    bow=spell=release=0
    if moving:
        stance=.32 if run else .56
        length=clips(kind)[clip]*(speed if run else 1.5)/60/scale
        phase=w-tau*(.04+stance*.5)
        step=sin(phase)
        hip_turn=(10 if run else 7)*step
        yaw=-(11 if run else 6)*step
        lean+=(10 if run else 3)+2*cos(2*phase-.4)
        shift=-(.033 if run else .052)*cos(phase-.14)
        roll=3.4*cos(phase-.33)
        lift=(.825-.036*cos(2*phase-.4) if run else .855+.021*cos(2*phase-.25))-(load-.038)*.55
        for s in (-1,1):
            u=(t-(.04 if s<0 else .54))%1
            f=(u-stance)/(1-stance)
            travel=stance*.5-u
            height=0
            pitch=7*ease(u/stance,.25,0)-16*ease(u/stance,.66,1)
            if f>0:
                swing=sin(tau*f*.5)**2
                travel+=f*f*(3-2*f)-(.072 if run else .016)*swing
                height=(.18 if run else .081)*swing
                pitch=curve(f,[(0,-16),(.32,-43 if run else -24),(.89,9),(1,7)])[0]
            pivot=V((0,.21 if pitch<0 else -.085,-.116))
            ankle=V((s*(width-.032),length*travel-.026,.12+height))
            feet[s]=(ankle+pivot-X(pitch)@pivot,pitch)
    elif clip in ('Idle','Brace'):
        lift+=.005*wave
        lean-=1.4*wave
        yaw=(3 if royal else 2)*sin(w-.7)
        shift=.013*sin(w-.4)
        if brace:
            lift-=.071
            shift-=.045
            lean+=9
            yaw-=21
    elif clip=='Hit':
        push,roll,drop,recoil=curve(t,[(0,0,0,0,0),(.21,-.055,7,.015,-23),
            (.55,-.03,-4,.077,10),(1,0,0,0,0)])
        yaw=roll*2
        lift-=drop
        lean+=recoil
    elif prone:
        # Long capes share the spine bone. Collapse onto knees then forearms.
        fall=ease(t,.31,.77)
        lift,push,lean,yaw=curve(t,[(0,lift,0,lean,0),(.17,.79,-.08,14,9),
            (.42,.495,.035,26,-7),(.50,.52,.085,29,-5),(.61,.44,.173,49,-2),
            (.76,.17,.315,89,1),(.82,.19,.32,84,0),(.93,.169,.328,88,0),(1,.169,.328,88,0)])
        for s in (-1,1):
            f=ease(t,.14,.53+s*.044)
            feet[s]=(V((s*(width+.04*f),-s*.083*(1-f)-.46*f,.12+.106*f)),-65*f)
    elif clip=='Death':
        fall=ease(t,.27,.68)
        lift,back,lean,yaw=curve(t,[(0,lift,0,lean,0),(.16,.76,.045,-14,-13),
            (.34,.53,.18,11,-7),(.50,.163,.435,-26,5),(.56,.19,.465,-53,4),
            (.67,.139,.5,-91,0),(.74,.163,.5,-83,0),(.86,.14,.5,-89,0),(1,.14,.5,-89,0)])
        push=-back
        for s in (-1,1):
            f=ease(t,.41,.88+.05*s)
            feet[s]=(V((s*(width+.053*f),-s*.083*(1-f)+.264*f,.12+.033*sin(tau*.5*f))),74*f)
    elif archer or mage:
        if clip in ('Release','Recover'):
            release=ease(t,0,.24)*(1-ease(t,.3,.89))
            progress=1-ease(t,.18,1)
        else:
            progress=t
        if archer:
            bow=progress
            yaw=-53*ease(progress,0,.91)
            lean*=1-ease(progress,0,.92)
        else:
            spell=progress
            yaw=17*ease(spell,0,.57)-43*ease(spell,.62,1)
            lean+=-9*ease(spell,0,.66)+16*ease(spell,.69,1)
        lift-=.032*sin(progress*tau*.5)
    else:
        contact={'Cleave':.507,'Sweep':.575,'Stomp':.615}[strike] if boss else .65
        start=contact-(.145 if heavy else .21)
        prep=ease(t,0,start)*(1-ease(t,start,contact))
        attack=ease(t,start,contact+.025)*(1-ease(t,contact+.084,1))
        slam=ease(t,contact-.065,contact+.038)*(1-ease(t,contact+.04,.93))
        wind=42 if strike=='Sweep' else 17 if strike=='Thrust' else 28
        yaw=-wind*prep+(wind-1)*attack
        hip_turn=yaw*.33
        lean+=-10*prep+(23 if boss else 13)*attack
        shift=.047*prep-.053*attack
        lift-=.037*prep+.046*attack+.036*slam
        push=.046*attack-.045*prep
        if strike=='Stomp':
            knee=ease(t,.06,start)*(1-ease(t,start,contact))
            shift=-.113*knee
            yaw*=.35
            feet[1]=(feet[1][0]+V((.022*knee,.21*knee,.343*knee)),9*knee)
    pelvis=Z(hip_turn)@Y(-roll*.23)@X(-lean*(.19+.7*fall))
    chest=Z(yaw)@Y(roll)@X(-lean)
    hip=V((shift,push,lift))*scale
    for side,s in [('Left',-1),('Right',1)]:
        origin=hip+pelvis@(p.b[side+'UpperLeg'].head_local-p.b['Hips'].head_local)
        d=origin-feet[s][0]*scale
        if d.z>0 and moving:
            over=d.z-(max(0,(.797*scale)**2-d.x**2-d.y**2))**.5
            hip.z-=(over+(over**2+.00028*scale**2)**.5)*.5
    p.delta=hip-p.b['Hips'].head_local
    head=chest.slerp(Q(),.75*(1-fall))
    if clip=='Idle':
        head=head@Z((6 if archer else 4)*sin(w-.9))
    p.q.update(Hips=pelvis,Spine=pelvis.slerp(chest,.48),Chest=chest,
               Neck=chest.slerp(head,.57),Head=head)
    if royal:
        # The long mantle is skinned to Spine. Tilt it clear during deep flexion.
        extra=ease(.93-lift,.05,.22)*(1-ease(fall,.16,.9))
        p.q['Spine']=p.q['Spine']@X(-27*extra)
    bob=(lift-.93+load)
    swing=sin(phase-.31) if moving else 0
    # Sword, shield and casting hand use separate targets so the gear stays braced.
    right=V((.378,.22,1.08+bob))
    left=V((-.347,.204,1.078+bob))
    if royal:
        right.z+=.105 if kind.endswith('A') else -.057
        left.y+=.08
    if boss:
        right.x=.492
        left.x=-.492
    if moving:
        right.y-=swing*(.14 if run else .091)
        left.y+=swing*(.21 if run else .11)
        right.z+=.07*run
        left.z+=.08*run
    blade_yaw=-19
    blade_pitch=39 if knight or training else 17
    if brace:
        right=V((.175,.404,1.369+.007*wave))
        left=V((-.181,.437,1.345+.009*wave))
        blade_yaw=17
        blade_pitch=69
    if strike in ('Cleave','Thrust','Sweep','Stomp'):
        high=V((.398,-.07,1.76))
        end=V((.033,.698,1.10))
        if strike=='Sweep' or kind.endswith('TeamB'):
            high=V((.623,-.035,1.452))
            end=V((-.15,.575,1.19))
        if strike=='Thrust':
            high=V((.38,-.16,1.18))
            end=V((.138,.777,1.32))
        if strike=='Stomp':
            high=V((.533,.09,1.503))
            end=V((.396,.25,.874))
        right=right.lerp(high,prep).lerp(end,attack)
        right.y+=.24*min(prep,attack)
        left+=V((-.046*prep,.18*prep-.125*attack,.16*prep+.046*attack))
        blade_yaw+=-35*prep+37*attack
        blade_pitch+=(48 if strike!='Thrust' else -24)*prep-(39 if strike=='Thrust' else 47)*attack
    right_q=Z(blade_yaw)@X(blade_pitch-(90 if kind=='CastleGuard' else 0))
    left_q=None
    if archer:
        draw=ease(bow,0,.86)
        left_q=(Y(-17)@X(20)).slerp(Z(26),draw)
        grip=V((-.468,.205,.974+bob)).lerp(V((-.249,.596,1.514)),draw)
        left=grip-left_q@V((-.068,.022,0))
        nock=grip+left_q@V((0,-.164-.38*bow,.063*bow))
        right_q=Z(52).slerp(Z(156),draw)
        right=right.lerp(nock-right_q@V((.063,.018,0)),ease(bow,.06,.86))
        right+=V((.083,-.115,.02))*release+V((.138,.108,.015))*sin(tau*.5*bow)**2
    if mage:
        gather=ease(spell,0,.58)
        fire=ease(spell,.63,1)
        right_q=Y(6+6*gather)@X(12*gather-18*fire)
        right=V((.438,.147,1.087+bob*.63+.105*gather-.05*fire))-right_q@V((.062,.025,0))
        left=left.lerp(V((-.393,.172,1.593)),gather).lerp(V((-.294,.58,1.39)),fire)
        left_q=Y(-76).slerp(Z(-76)@Y(26),gather)
    for side,s in [('Left',-1),('Right',1)]:
        point,pitch=feet[s]
        p.limb(side+'UpperLeg',side+'LowerLeg',point*scale,(s*.19,1,-fall if prone else fall))
        p.q[side+'Foot']=Z(-s*(6+15*fall))@X(pitch)
        p.q[side+'Toes']=p.q[side+'Foot']@X(max(0,-pitch-5)*.45)
        wrist=right if s>0 else left
        p.q[side+'Shoulder']=chest@Z(s*4)@Y(-s*max(0,wrist.z-1.28)*24)
        if prone:
            wrist=V((s*.39,.22,1.08)).lerp(V((s*.47,.88,.14)),ease(t,.11,.73))
        elif clip=='Death':
            wrist=wrist.lerp(V((s*.546,-.22,.14)),ease(t,.25,.72))
        pole=(s*.68,-1,.12)
        if archer and s>0:
            pole=(.64,-1,-.28)
        p.limb(side+'UpperArm',side+'LowerArm',wrist*scale,pole)
        hand=right_q if s>0 and not (royal or boss) else left_q if s<0 else None
        if hand is None:
            hand=p.q[side+'LowerArm']
        if clip=='Death':
            finish=Z(-s*68)@X(-90 if mage or archer or kind=='CastleGuard' else 0)
            hand=hand.slerp(finish,ease(t,.07,.39) if mage or archer else fall)
        p.q[side+'Hand']=hand
    return p
