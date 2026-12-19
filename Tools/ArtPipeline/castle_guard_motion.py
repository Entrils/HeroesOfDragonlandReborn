"""In-place guard motion. Targets and poles are in armature space, in metres."""
import math
import bpy
from mathutils import Vector, Matrix, Quaternion, Euler
from export_fbx import export_collection

def author(rig, root):
    scene = bpy.context.scene
    scene.render.fps = 30
    rig.animation_data_create()
    actions = []
    def orient(name, world):
        p = rig.pose.bones[name]
        parent = p.parent
        basis = parent.matrix.to_quaternion() @ parent.bone.matrix_local.to_quaternion().inverted()
        p.rotation_quaternion = p.bone.matrix_local.to_quaternion().inverted() @ basis.inverted() @ world
        bpy.context.view_layer.update()

    def limb(side, upper, lower, end, target, pole):
        a,b = [rig.pose.bones[side+n] for n in (upper,lower)]
        origin=a.head.copy()
        axis=Vector(target)-origin
        distance=min(axis.length,a.length+b.length-.001)
        axis.normalize()
        bend=Vector(pole)
        bend=(bend-axis*bend.dot(axis)).normalized()
        along=(a.length**2-b.length**2+distance**2)/(2*distance)
        joint=origin+axis*along+bend*math.sqrt(max(0,a.length**2-along**2))
        for bone,direction in [(a,joint-origin),(b,Vector(target)-joint)]:
            rest=bone.bone
            delta=(rest.tail_local-rest.head_local).rotation_difference(direction)
            orient(bone.name,delta @ rest.matrix_local.to_quaternion())
        end_rest=rig.data.bones[side+end].matrix_local.to_quaternion()
        if end=='Hand':
            end_rest=b.matrix.to_quaternion() @ b.bone.matrix_local.to_quaternion().inverted() @ end_rest
        orient(side+end,end_rest)

    # Anticipation, weight transfer through contact, follow-through, and recovery.
    poses=[(0,(.37,.23,1.08),(.20,.74,.64),0),
           (.28,(.46,-.04,1.48),(.18,-.78,.60),-22),
           (.49,(.40,-.10,1.65),(-.10,-.91,.39),-31),
           (.65,(.10,.47,1.22),(-.19,.96,.20),17),
           (.79,(-.13,.37,1.07),(-.75,.59,-.28),26),
           (1,(.37,.23,1.08),(.20,.74,.64),0)]
    def strike(t):
        j=next((k for k in range(len(poses)-1) if t<=poses[k+1][0]),len(poses)-2)
        a,b=poses[j:j+2]
        f=(t-a[0])/(b[0]-a[0])
        # Cubic Hermite with time-weighted shared tangents through contact.
        out=[]
        for key in (1,2,3):
            vals=[Vector(p[key]) if key<3 else p[key] for p in poses]
            prev=max(0,j-1); nxt=min(len(poses)-1,j+2)
            m=(vals[j+1]-vals[prev])*(b[0]-a[0])/(b[0]-poses[prev][0]) if j else vals[j]*0
            n=(vals[nxt]-vals[j])*(b[0]-a[0])/(poses[nxt][0]-a[0]) if j+2<len(poses) else vals[j]*0
            out.append((2*f**3-3*f*f+1)*vals[j]+(f**3-2*f*f+f)*m+
                       (-2*f**3+3*f*f)*vals[j+1]+(f**3-f*f)*n)
        return out

    for kind,frames in [('Idle',96),('March',36),('Cleave',42),('Brace',72)]:
        action=bpy.data.actions.new('AN_CastleGuard_'+kind)
        action.use_fake_user=True
        rig.animation_data.action=action
        attitude_keys={}
        strike_frames=[round(p[0]*frames) for p in poses]
        for frame in range(frames+1):
            t=frame/frames
            wave=math.sin(t*math.tau)
            walk=kind=='March'
            wrist,blade,twist=strike(t if kind=='Cleave' else 0)
            if kind=='Brace':
                wrist=Vector((.12,.34,1.40)); blade=Vector((-.38,.14,.91))
            wrist.z+=.009*wave
            if walk:
                wrist.y-=wave*.042
                wrist.z+=.015*math.cos(2*t*math.tau)
            hips=rig.pose.bones['Hips']
            hips.location=hips.bone.matrix_local.to_quaternion().inverted() @ Vector(
                ((.021*wave if walk else twist*.0007),0,-.045+(.012*math.cos(2*t*math.tau) if walk else .004*wave)))
            for name,angles in [('Hips',(0,0,twist*.22)),('Spine',(-3,0,twist*.34)),
                                ('Chest',(-4+wave,0,twist+(4*wave if walk else 0))),
                                ('Head',(0,0,twist*.25))]:
                delta=Euler(tuple(math.radians(v) for v in angles)).to_quaternion()
                orient(name,delta @ rig.data.bones[name].matrix_local.to_quaternion())
            for side,sign in [('Right',1),('Left',-1)]:
                phase=(t+(0 if sign==1 else .5))%1
                stride=.20*math.cos(phase*math.tau) if walk else sign*-.052
                lift=.074*max(0,-math.sin(phase*math.tau))**2 if walk else 0
                limb(side,'UpperLeg','LowerLeg','Foot',(sign*.153,stride,.12+lift),(0,1,0))
                target=wrist if sign==1 else Vector((-.31,.22+.07*wave*walk,1.13+.0018*abs(twist)))
                limb(side,'UpperArm','LowerArm','Hand',target,(sign*.7,-.85,-.35))
            # The sword points up in the hand's rest frame.
            hand=rig.pose.bones['RightHand']
            direction=blade.normalized()
            forearm=hand.head-hand.parent.head
            fingers=(forearm-direction*forearm.dot(direction)).normalized()
            grip=Matrix((fingers,direction.cross(fingers),direction)).transposed().to_quaternion()
            orient(hand.name,grip @ hand.bone.matrix_local.to_quaternion())
            if kind=='Cleave' and frame in strike_frames:
                attitude_keys[frame]=hand.matrix.to_quaternion()
            for p in rig.pose.bones:
                p.keyframe_insert('rotation_quaternion',frame=frame+1,group=p.name)
            hips.keyframe_insert('location',frame=frame+1,group=hips.name)
        if kind=='Cleave':
            # Interpolate blade attitude between choreographed poses. Projecting
            # the elbow independently on every frame can flip the wrist at contact.
            for segment,(start,end) in enumerate(zip(strike_frames,strike_frames[1:])):
                for frame in range(start,end+1):
                    scene.frame_set(frame+1)
                    t=(frame-start)/(end-start)
                    if segment in (0,1,4):
                        t=t*t*(3-2*t)
                    elif segment==2:
                        t=t*t*(2-t)
                    else:
                        t=t+t*t-t*t*t
                    orient(hand.name,attitude_keys[start].slerp(attitude_keys[end],t))
                    hand.keyframe_insert('rotation_quaternion',frame=frame+1,group=hand.name)
        actions.append((action,frames))
    for action,frames in actions:
        rig.animation_data.action=action
        rig.animation_data.action_slot=action.slots[0]
        scene.frame_start=1; scene.frame_end=frames+1; scene.frame_set(1)
        export_collection(root/f'Assets/Art/Animations/CastleGuard/{action.name}.fbx',animation_only=True)
    rig.animation_data.action=None
    for p in rig.pose.bones:
        p.rotation_quaternion=Quaternion()
        p.location=(0,0,0)
    bpy.context.view_layer.update()
