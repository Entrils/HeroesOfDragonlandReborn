"""Bake original in-place actions on the Border Scout skeleton, in metres, +Y forward."""
from math import cos, sin, tau, sqrt, radians, atan2, degrees
from pathlib import Path
import sys
import bpy
from mathutils import Vector as V, Quaternion as Q, Matrix

OUT = Path(__file__).resolve().parents[2] / 'ArtSource/Animations/BorderScout60'
FPS = 60
FRAMES = dict(Idle=228, Walk=50, Run=36, Backward=44, StrafeLeft=30, StrafeRight=30,
              Jump=27, Fall=54, Land=12, Dodge=36, LightAttack=39, HeavyAttack=66,
              Block=156, HitReaction=15, Stagger=48, Death=105)
GAIT = dict(Walk=(0,1.8,.55), Run=(0,5,.25), Backward=(0,-2,.54),
            StrafeLeft=(-2,0,.38), StrafeRight=(2,0,.38))
LOOPS = {'Idle','Fall','Block', *GAIT}
SIDES = [('Left',-1), ('Right',1)]
X = lambda a: Q((1,0,0), radians(a))
Y = lambda a: Q((0,1,0), radians(a))
Z = lambda a: Q((0,0,1), radians(a))
UP = V((0,0,1))

def clamp(x):
    return max(0,min(1,x))

def ease(t,a,b):
    u=clamp((t-a)/(b-a))
    return u*u*(3-2*u)

def curve(t, keys):
    """Non-uniform Hermite interpolation. Stop at extrema, carry speed through contact."""
    i=next((i for i in range(len(keys)-1) if t<=keys[i+1][0]),len(keys)-2)
    h=keys[i+1][0]-keys[i][0]
    u=clamp((t-keys[i][0])/h)
    def slope(i,k):
        if i==0 or i==len(keys)-1:
            return 0
        a,b,c=keys[i-1:i+2]
        l=(b[k]-a[k])/(b[0]-a[0])
        r=(c[k]-b[k])/(c[0]-b[0])
        return 0 if l*r<=0 else 2*l*r/(l+r)
    return [keys[i][k]*(1-u*u*(3-2*u))+keys[i+1][k]*u*u*(3-2*u)
            +h*u*(1-u)*((1-u)*slope(i,k)-u*slope(i+1,k))
            for k in range(1,len(keys[i]))]

# Chest winding, inclination, sword arm elevation, lateral spread, sweep,
# elbow bend, wrist release, counter-arm elevation. Times match AttackSample.
READY = (0,7,-9,15,-5,34,-6,4)
STRIKES = {
    'LightAttack': [
        (0,*READY), (.19,-22,4,13,35,-38,67,-26,-2),
        (.28,-19,6,36,39,-34,61,-23,-8),
        (.40,14,13,65,14,-4,23,-6,-24),
        (.52,32,16,56,5,21,25,12,-34),
        (.68,35,15,31,10,26,52,8,-26),
        (.83,15,11,12,19,9,50,-7,-8), (1,*READY)],
    'HeavyAttack': [
        (0,*READY), (.14,-15,12,25,34,-24,86,-19,14),
        (.28,-32,-8,125,22,-6,65,-26,35),
        (.34,-18,-3,137,15,2,39,-23,28),
        (.40,6,14,86,9,1,18,-6,3),
        (.50,22,29,21,8,10,18,16,-38),
        (.62,24,32,9,14,13,30,11,-49),
        (.75,17,25,14,18,8,43,1,-30), (.91,4,10,-3,19,-4,37,-8,1),
        (1,*READY)]
}

def stride(name,t,s):
    vx,vy,stance=GAIT[name]
    running=name=='Run'
    # Left and right contacts a half-cycle apart. Lead foot opens lateral steps.
    phase=(t-(.04 if s<0 else .54))%1
    duration=FRAMES[name]/FPS
    speed=V((vx,vy,0))*duration
    pos=V((s*(.298 if vx else .097 if running else .128),-s*.04 if vx else -.034 if running else -.024 if vy>0 else 0,.12))
    if phase<stance:
        travel=stance*.5-phase
        lift=0
        pitch=0
        if not vx:
            heel=7*ease(phase/stance,.24,0)
            toe=(22 if running else 13)*ease(phase/stance,.66,1)
            pitch=(heel-toe)*(1 if vy>0 else -1)
    else:
        u=(phase-stance)/(1-stance)
        # Match ground velocity on both sides of the swing.
        travel=stance*.5-phase+u*u*(3-2*u)
        lift=(.245 if running else .088 if not vx else .065)*sin(u*tau/2)**2
        if vx:
            travel+=.027*sin(tau*u)*sin(tau/2*u)
        if running:
            # Recover heel quickly behind the thigh, drive knee, then reach for contact.
            travel+=curve(u,[(0,0),(.25,-.067),(.51,-.034),(.78,.018),(1,0)])[0]
            lift=curve(u,[(0,0),(.16,.131),(.34,.284),(.54,.229),(.83,.065),(1,0)])[0]
        pitch=0 if vx else curve(u,[(0,-22 if running else -13),(.30,-65 if running else -26),
                                    (.82,10),(1,7)])[0]*(1 if vy>0 else -1)
    pos+=speed*travel
    # Pivot about the boot sole, including heel strike and toe-off.
    pivot=V((0,.22 if pitch<0 else -.087,-.116))
    pos+=pivot-X(pitch)@pivot
    pos.z+=lift
    return pos,pitch

def body(name,t):
    w=t*tau
    breath=sin(w-.45)
    hip=V((.012,-.008,.885))
    twist,lean,raise_r,spread,yaw,bend,wrist,raise_l=READY
    roll=pelvis_yaw=tilt=0
    elbow_l=37
    left_spread=16
    left_yaw=5
    feet={s:(V((s*.157,-s*.083,.12)),0) for _,s in SIDES}
    if name in GAIT:
        run=name=='Run'
        side=name.startswith('Strafe')
        vx,vy,stance=GAIT[name]
        p=w-tau*(.04+stance*.5)
        beat=cos(2*p-.28)
        swing=sin(p)
        hip=V((-(.033 if run else .018 if side else .047)*cos(p-.13),0,
               (.846-.042*beat if run else .85+.022*beat if not side else .814-.017*beat)))
        feet={s:stride(name,t,s) for _,s in SIDES}
        drive=swing*(1 if vy>=0 else -1)
        pelvis_yaw=(13 if run else 7)*drive if not side else -vx*3
        twist=-16*sin(p-.18) if run else -8*drive if not side else vx*5+4*swing
        lean=(15+2.7*cos(2*p-.56) if run else 9+1.6*beat if vy>0 else 6+1.5*beat)
        roll=(3 if run else 4)*cos(p-.4)+vx*2
        swing_arm=sin(p-.32)*(1 if vy>=0 else -1)
        raise_r=-10-(38 if run else 10 if side else 22)*swing_arm
        raise_l=-6+(42 if run else 13 if side else 27)*swing_arm
        bend=(78-17*sin(p-.59)) if run else (46 if side else 32)-12*swing_arm
        elbow_l=(84+17*sin(p-.59)) if run else (54 if side else 37)+14*swing_arm
        spread=17+3*cos(2*p-.68)
        wrist=-7+5*sin(p-.65)
    elif name in ('Idle','Block'):
        hip+=V((.017*sin(w),.006*cos(w),.004*breath))
        twist=2.1*sin(w-.7)
        lean-=1.55*breath
        raise_r+=2*sin(w-.92)
        raise_l-=2.6*sin(w-.8)
        bend+=2.4*sin(w-1.1)
        if name=='Block':
            hip+=V((-.045,.025,-.062))
            twist-=19
            lean+=9
            raise_l+=52
            left_yaw=-9
            elbow_l=79+3*breath
            raise_r+=37
            bend+=42
            yaw=12
    elif name in STRIKES:
        twist,lean,raise_r,spread,yaw,bend,wrist,raise_l=curve(t,STRIKES[name])
        wrist=curve(t-.024,STRIKES[name])[6]
        elbow_l=37+34*sin(t*tau/2)**2
        left_spread+=17*sin(t*tau/2)**2
        hip.x-=twist*.0016
        hip.z-=max(0,lean-7)*.0028
        pelvis_yaw=twist*.37
    elif name in ('Jump','Fall','Land','HitReaction','Stagger'):
        # Hip drop, forward hinge, shoulder turn, lateral load, arm drive.
        keys={
            'Jump':[(0,.055,12,-7,-.015,-19),(.17,-.018,3,-4,-.01,8),
                    (.45,-.04,-6,9,0,46),(.76,.032,5,12,.013,32),(1,.04,7,9,.01,26)],
            'Land':[(0,.04,7,9,.01,26),(.25,.189,24,-3,-.03,-9),
                    (.42,.196,29,-7,-.035,-24),(.77,.035,8,-2,-.01,-16),(1,0,0,0,0,0)],
            'HitReaction':[(0,0,0,0,0,0),(.13,.01,-12,-12,.014,7),(.27,.025,-24,-23,.041,17),
                           (.48,.061,-10,-14,.02,6),(.72,.033,6,5,-.009,-7),(1,0,0,0,0,0)],
            'Stagger':[(0,0,0,0,0,0),(.14,.05,-25,18,-.035,29),(.37,.164,18,7,.036,-24),
                       (.54,.19,31,-8,.065,-20),(.80,.083,15,-5,.015,2),(1,0,0,0,0,0)]}
        drop,hinge,twist,shift,drive=(.04,7+2*breath,9,.01,26+4*breath) if name=='Fall' else curve(t,keys[name])
        hip+=V((shift,-drop*.34,-drop))
        lean+=hinge
        roll=shift*100
        raise_r+=drive
        raise_l+=drive*.76
        spread+=abs(drive)*.51
        left_spread+=abs(drive)*.75
        bend+=abs(hinge)*.7
        if name in ('Fall','Jump','Land'):
            f=1 if name=='Fall' else ease(t,.06,.64) if name=='Jump' else 1-ease(t,0,.24)
            drive_knee=sin(t*tau/2)**2 if name=='Jump' else 0
            raise_r+=17*drive_knee
            raise_l-=31*drive_knee
            bend+=23*drive_knee
            for s in (-1,1):
                step=-s*(.15*f+.107*drive_knee)
                lift=(.18 if s<0 else .114)*f+(.15 if s<0 else .10)*drive_knee
                feet[s]=(feet[s][0]+V((0,step,lift)),-18*f-(5 if s<0 else 29)*drive_knee)
        if name=='HitReaction':
            raise_l+=18*ease(t,.04,.24)*(1-ease(t,.31,.8))
            elbow_l+=27*ease(t,.08,.32)*(1-ease(t,.35,.85))
            wrist-=12*ease(t,.12,.34)*(1-ease(t,.37,.87))
        if name=='Stagger':
            for s in (-1,1):
                a,b=(.17,.68) if s<0 else (.28,.89)
                f=sin(clamp((t-a)/(b-a))*tau/2)**2
                feet[s]=(feet[s][0]+V((s*.032*f,-s*.217*f,.132*f)),-27*f)
    elif name=='Death':
        # Sink, lose balance, land on the pelvis then shoulders, rebound once.
        z,back,angle,twist,fling=curve(t,[(0,.885,.008,-7,0,0),(.13,.812,.07,19,-14,26),
            (.30,.584,.24,-5,-9,3),(.47,.143,.467,29,6,48),(.53,.168,.49,54,4,53),
            (.62,.123,.515,91,0,26),(.69,.13,.515,83,0,31),(.79,.123,.515,89,0,25),
            (1,.123,.515,89,0,25)])
        hip=V((.012,-back,z+.025*ease(t,.51,.69)))
        tilt=angle*.89
        lean=-angle
        spread+=fling
        left_spread+=fling*1.25
        bend-=25*ease(t,.41,.84)
        elbow_l-=29*ease(t,.36,.8)
        raise_r+=5*ease(t,.28,.73)
        raise_l-=10*ease(t,.21,.76)
        for s in (-1,1):
            f=ease(t,.39,.92+s*.055)
            feet[s]=(V((s*(.157+.066*f),-s*.083*(1-f)+.272*f,.12+.032*sin(tau*.5*f))),77*f)
    torso=Z(twist)@Y(roll)@X(-lean)
    pelvis=Z(pelvis_yaw)@Y(roll*-.38)@X(tilt if name=='Death' else -lean*.26)
    arms={1:(raise_r,spread,yaw,bend,wrist),-1:(raise_l,left_spread,left_yaw,elbow_l,-4)}
    return hip,pelvis,torso,feet,arms


def shoulder_roll(t,rig):
    # One unwrapped revolution. Round the back, pass over the right shoulder
    # and unwind on the opposite hip while the motor supplies world travel.
    # Frame, pitch, spinal flexion, neck flexion, bank, axial twist, hip Y.
    f=t*FRAMES['Dodge']
    pitch,curl,chin,bank,twist,y=curve(f,[
        (0,2,5,-5,0,0,-.008), (4,20,20,10,5,8,-.095),
        (7,55,33,27,17,18,-.055), (10,92,46,43,33,26,.055),
        (13,135,50,54,38,22,.135), (16,181,48,54,29,10,.175),
        (20,245,44,37,2,-7,.14), (24,306,39,26,-10,-14,.03),
        (28,358,32,12,-7,-9,-.08), (31,375,20,0,-3,-4,-.135),
        (36,362,5,-5,0,0,-.008)])
    base=Y(bank)@X(-pitch)
    torso=base@X(-curl)@Z(twist)
    tuck=ease(f,6,12)*(1-ease(f,16,21))
    world={'Root':Q(),'Hips':base,'Spine':base@X(-curl*.46)@Z(twist*.45),
           'Chest':torso,'Neck':torso@Y(-13*tuck)@X(-chin*.55),
           'Head':torso@Y(-24*tuck)@X(-chin)@Z(-twist*.55)}
    for side,s in SIDES:
        # Trailing boot leaves first. Stagger extension so one foot plants under the body.
        thigh,knee,ankle,spread=curve(f,[
            (0,22,34,14,4),(4,76-s*8,90-s*8,35,9),
            (6,86-s*14,105-s*13,23,10),
            (8,80-s*20,94-s*19,-6,11),(12,64-s*17,86-s*20,-19,12),
            (16,91-s*10,123-s*9,-13,15),(20,105,137,-5,14),
            (24,98+s*9,132-s*6,6,12),(28,105+s*10,134-s*4,28-s*10,12),
            (31,84+s*7,102,33-s*7,10),(36,22,34,14,4)])
        leg=base@Z(-s*spread)@X(thigh)
        shin=leg@X(-knee)
        world[side+'UpperLeg']=leg
        world[side+'LowerLeg']=shin
        world[side+'Foot']=world[side+'Toes']=shin@X(ankle)
        # Reach into the dive, fold the elbows across the ribs, then open to recover.
        lift,wide,across,bend=curve(f,[
            (0,-2,15,-5,35),(4,14,27,-8,55),(8,73+s*9,21,5,35),
            (11,86+s*12,18,14,61),(15,52+s*11,14,18,105),
            (20,36+s*6,15,12,105),(24,49,20,7,74),
            (28,57-s*14,35,-6,38),(32,9-s*12,34,-8,37),(36,-2,15,-5,35)])
        arm=torso@Z(s*across)@X(lift)
        world[side+'Shoulder']=torso@Z(s*(3+lift*.09))@Y(-s*lift*.12)
        world[side+'UpperArm']=arm@Y(s*(90-wide))
        fore=arm@Z(s*19)@X(bend)@Y(s*(90-wide*.6))@X(s*62*tuck)
        world[side+'LowerArm']=fore
        palm=fore@Z(-s*7)
        if s>0:
            # Extend the wrist on contact and let the hand pass beside the head.
            palm=X(53*ease(f,6,9)*(1-ease(f,12,16)))@palm
        world[side+'Hand']=palm
    # Pelvis height calibrated on the skinned Scout, including boot soles and
    # shoulder plates. The last push off the toes bridges to hand contact.
    height,=curve(f,[
        (0,.896),(2,.847),(4,.756),(6,.798),(7,.790),(9,.656),
        (11,.690),(12,.684),(14,.603),(16,.521),(17,.476),
        (19,.316),(21,.185),(22,.144),(23,.172),(24,.246),(25,.308),
        (27,.394),(28,.427),(31,.638),(33,.796),(35,.887),(36,.896)])
    return V((0,y,height)),world

def solve(name,t,rig):
    if name=='Dodge':
        hip,world=shoulder_roll(t,rig)
        return hip,to_local(world,rig)
    hip,pelvis,torso,feet,arms=body(name,t)
    # Lower the centre of mass within reach of both boots, keeping some knee flexion.
    reach=.803
    for _,s in SIDES:
        diff=hip+pelvis@V((.11*s,0,0))-feet[s][0]
        over=diff.z-sqrt(max(0,reach**2-diff.x**2-diff.y**2))
        hip.z-=(over+sqrt(over**2+.019**2))*.5 if name in GAIT else max(0,over)
    head=torso.slerp(Q(),.67 if name!='Death' else .67*(1-ease(t,.33,.63)))
    world={'Root':Q(),'Hips':pelvis,'Spine':pelvis.slerp(torso,.49),
           'Chest':torso,'Neck':torso.slerp(head,.64),'Head':head}
    for side,s in SIDES:
        target,pitch=feet[s]
        d=target-hip-pelvis@V((.11*s,0,0))
        assert d.length<.81,(name,t,d)
        # Plane points with the knee, avoiding a pole singularity on the back fall.
        turnout=s*(7 if name in GAIT else 12)
        if name=='Death':
            turnout+=s*22*ease(t,.36,.9)
        lateral=Z(-turnout)@V((1,0,0))
        front=lateral.cross(d).normalized()
        basis=Matrix((front.cross(-d).normalized(),front,-d.normalized())).transposed().to_quaternion()
        a=(.4**2-.41**2+d.length_squared)/(2*d.length)
        k=sqrt(.4**2-a**2)
        world[side+'UpperLeg']=basis@X(degrees(atan2(k,a)))
        world[side+'LowerLeg']=basis@X(-degrees(atan2(k,d.length-a)))
        boot=Z(-turnout*.65)@X(pitch)
        world[side+'Foot']=boot
        world[side+'Toes']=boot@X(max(0,-pitch-5)*.5)
        lift,spread,sweep,flex,wrist=arms[s]
        shrug=clamp((lift+spread-25)/110)
        world[side+'Shoulder']=torso@Z(s*(shrug*11+3))@Y(-s*shrug*14)
        arm=torso@Z(sweep)@X(lift)@Y(s*(90-spread))
        fore=torso@Z(sweep)@X(lift)@Z(s*min(23,flex*.29))@X(flex)@Y(s*(90-spread*.64))
        world[side+'UpperArm']=arm
        world[side+'LowerArm']=fore
        world[side+'Hand']=fore@Z(s*wrist)
    return hip,to_local(world,rig)

def to_local(world,rig):
    # Convert world-space deltas to rest-relative local bone quaternions.
    out={}
    for b in rig.data.bones:
        rest=b.matrix_local.to_quaternion()
        parent=world[b.parent.name] if b.parent else Q()
        out[b.name]=rest.inverted()@parent.inverted()@world[b.name]@rest
    return out

def bake(rig,name):
    count=FRAMES[name]
    frames=[solve(name,i/count,rig) for i in range(count+1)]
    curves={}
    max_step=(0,'',0)
    for bone in rig.pose.bones:
        bone.rotation_mode='QUATERNION'
        q=[frame[1][bone.name] for frame in frames]
        for i in range(1,len(q)):
            # Flip sign only. Repeated make_compatible calls can accumulate
            # conversion error on the small rotations of a breathing loop.
            if q[i].dot(q[i-1])<0:
                q[i].negate()
            max_step=max(max_step,(q[i].rotation_difference(q[i-1]).angle*360/tau,bone.name,i))
        if name in LOOPS:
            assert abs(q[-1].dot(q[0]))>.99999,(name,bone.name,q[-1],q[0])
        curves[bone.path_from_id('rotation_quaternion')]=q
    hips=rig.data.bones['Hips']
    loc=[hips.matrix_local.to_quaternion().inverted()@(pos-hips.head_local) for pos,_ in frames]
    curves[rig.pose.bones['Hips'].path_from_id('location')]=loc
    print(name, 'peak rotation',max_step,'max hip step',round(max((a-b).length for a,b in zip(loc,loc[1:])),4),flush=True)
    action=bpy.data.actions.new('AN_BorderScout60_'+name)
    action.use_fake_user=True
    slot=action.slots.new('OBJECT',rig.name)
    bag=action.layers.new('Motion').strips.new(type='KEYFRAME').channelbag(slot,ensure=True)
    for path,track in curves.items():
        for axis in range(len(track[0])):
            fc=bag.fcurves.new(data_path=path,index=axis)
            fc.keyframe_points.add(len(track))
            fc.keyframe_points.foreach_set('co',[v for i,value in enumerate(track) for v in (i+1,value[axis])])
            for point in fc.keyframe_points:
                point.interpolation='LINEAR'
            fc.update()
    return action

def main():
    scene=bpy.context.scene
    scene.render.fps=FPS
    scene.render.fps_base=1
    rig,=[o for o in bpy.data.collections['EXPORT'].all_objects if o.type=='ARMATURE']
    rig.animation_data_clear()
    track=rig.animation_data_create()
    for p in rig.pose.bones:
        p.matrix_basis=Matrix.Identity(4)
    selected=[name for name in FRAMES if '--only' in sys.argv and name in sys.argv[sys.argv.index('--only')+1:]]
    if '--only' in sys.argv and not selected:
        raise ValueError('Specify at least one motion name after --only')
    selected=selected or (['Dodge'] if '--dodge-only' in sys.argv else list(FRAMES))
    actions={name:bake(rig,name) for name in selected}
    def activate(name):
        track.action=actions[name]
        track.action_slot=track.action.slots[0]
        scene.frame_start=1
        scene.frame_end=1+FRAMES[name]
        scene.frame_set(1)
    activate(selected[0])
    if '--check' in sys.argv:
        return
    OUT.mkdir(parents=True,exist_ok=True)
    # Store a compact editable action library. The original .blend remains untouched.
    library=OUT/'BorderScout60.blend'
    if len(selected)<len(FRAMES):
        with bpy.data.libraries.load(str(library)) as (src,dst):
            dst.actions=['AN_BorderScout60_'+name for name in FRAMES if name not in selected]
        assert all(dst.actions)
        actions.update({a.name.removeprefix('AN_BorderScout60_'):a for a in dst.actions})
    bpy.data.libraries.write(str(library),set(actions.values()),fake_user=True,compress=True)
    sys.path.insert(0,str(Path(__file__).parent))
    from export_fbx import export_collection
    for obj in bpy.data.objects:
        if obj.type=='MESH':
            obj.hide_viewport=True
    for name in selected:
        activate(name)
        export_collection(OUT/'FBX'/(track.action.name+'.fbx'),animation_only=True,bake_animation=True)

if __name__=='__main__':
    main()
