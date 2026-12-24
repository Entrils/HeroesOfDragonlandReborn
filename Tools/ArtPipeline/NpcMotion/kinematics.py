"""Pose in armature space, in metres with +Y forward. Quaternions are rest deltas."""
from math import sqrt
from mathutils import Vector as V, Quaternion as Q, Matrix
from border_scout_motion import X,Y,Z,clamp

class Pose:
    def __init__(self,rig,pivot):
        self.b=rig.data.bones
        self.pivot=pivot
        self.delta=V((0,0,0))
        self.q={'Root':Q()}

    def head(self,name):
        b=self.b[name]
        if name==self.pivot:
            return b.head_local+self.delta
        p=b.parent
        return self.head(p.name)+self.q[p.name]@(b.head_local-p.head_local)

    def limb(self,upper,lower,target,pole):
        """Two segments, with a soft limit at extension. No scaling of limb bones."""
        a,b=self.b[upper],self.b[lower]
        axis=target-self.head(upper)
        limit=a.length+b.length
        x=axis.length/limit
        d=max(abs(a.length-b.length)+.002,limit*(min(x,.935)+.058*(1-1/(1+max(0,x-.935)/.058))))
        axis.normalize()
        bend=V(pole)
        bend=(bend-axis*bend.dot(axis)).normalized()
        along=(a.length**2-b.length**2+d*d)/(2*d)
        offset=sqrt(max(0,a.length**2-along**2))*bend
        for bone,direction in [(a,axis*along+offset),(b,axis*(d-along)-offset)]:
            self.q[bone.name]=(bone.tail_local-bone.head_local).rotation_difference(direction)

    def local(self):
        result={}
        for b in self.b:
            parent=self.q[b.parent.name] if b.parent else Q()
            rest=b.matrix_local.to_quaternion()
            result[b.name]=rest.inverted()@parent.inverted()@self.q[b.name]@rest
        return result

    def matrices(self):
        out=[]
        for b in self.b:
            m=self.q[b.name].to_matrix().to_4x4()
            if b.name!='Root':
                m.translation=self.head(b.name)-self.q[b.name]@b.head_local
            out.append(m)
        return out
