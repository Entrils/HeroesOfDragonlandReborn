"""Regalia for the two keeps. Geometry is modelled in metres with +Y forward."""
from math import sin,cos,pi,tau
from random import Random
import bpy
from mathutils import Vector
from dusk_forge import Forge,finish,X,Y,Z
from dusk_raiment import materials,diamond,chain


def switch(mat,socket,red):
    tree=mat.node_tree
    mix=tree.nodes.new('ShaderNodeMixRGB')
    mix.location=(-120,430)
    tree.links.new(socket.links[0].from_socket,mix.inputs[1])
    tree.links.new(red,mix.inputs[2])
    tree.links.new(mix.outputs[0],socket)
    curve=mix.inputs[0].driver_add('default_value')
    driver=curve.driver
    driver.type='AVERAGE'
    var=driver.variables.new()
    var.type='SINGLE_PROP'
    var.name='team'
    var.targets[0].id_type='SCENE'
    var.targets[0].id=bpy.context.scene
    var.targets[0].data_path='["Team B"]'
    curve.is_valid=True



def palette(skin,images,blue):
    m=materials()
    m['edge']=finish('Moon silver',(.09,.102,.107),(.56,.59,.56),.88,.28,47,.00041)
    m['bronze']=finish('Burnished copper',(.048,.011,.006),(.488,.174,.059),.85,.342,28,.00062)
    m['trim']=m['gold'] if blue or images else m['bronze']
    m['iron']=finish('Funeral iron',(.003,.004,.006),(.047,.036,.038),.82,.375,55,.00094)
    m['shell']=m['metal'] if blue or images else m['iron']
    cold=(.009,.12,.27)
    hot=(.37,.016,.005)
    m['cloth']=finish('Mantle',(.003,.007,.024) if blue or images else (.021,.001,.005),
                      cold if blue or images else hot,.132,.69,14,.001)
    m['stone']=finish('Blood opal',(.019,.003,.001),(.89,.034,.002),.31,.24,7,glow=.52) if not blue else finish(
        'Ice opal',(.004,.064,.125),(.013,.52,.95),.39,.19,7,glow=.56)
    m['eye']=finish('Vigil',(.002,.003,.004),(.014,.56,1) if blue else (1,.069,.004),.2,.26,7,glow=3.9)
    if images:
        bpy.context.scene['Team B']=0
        bpy.context.scene.id_properties_ui('Team B').update(min=0,max=1)
        atlas=skin.data.materials[0]
        tex=atlas.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image=images[1]
        tex.location=(-760,740)
        switch(atlas,atlas.node_tree.nodes['Principled BSDF'].inputs['Base Color'],tex.outputs[0])
        cloth=m['cloth']
        tree=cloth.node_tree
        ramp=tree.nodes.new('ShaderNodeValToRGB')
        ramp.location=(-380,720)
        for t,col,e in zip((.285,.72),((.028,.002,.003),hot),ramp.color_ramp.elements):
            e.position=t
            e.color=(*col,1)
        tree.links.new(next(n for n in tree.nodes if n.type=='TEX_NOISE').outputs[0],ramp.inputs[0])
        switch(cloth,tree.nodes['Principled BSDF'].inputs['Base Color'],ramp.outputs[0])
    return m


def face(f,m,guard,blue):
    b='Head'
    trim=m['edge'] if guard else m['trim']
    # The folded mask projects past the old face. Recessed louvers sit under the brow.
    def p(x,z):
        return Vector((x,(.202 if guard else .18)-.55*abs(x)-.27*max(0,1.66-z),z))
    h=1.697 if guard else 1.68
    for s in (-1,1):
        def panel(material,profile,depth,offset=0):
            points=[p(x*s,h+z)+Y*offset for x,z in profile]
            f.plate(b,material,points[::s],Y*depth,.072,.44)
        panel(m['black'],[(0,.046),(.112,.067),(.121,-.024),(0,-.061)],.007)
        panel(m['shell'],[(0,-.013),(.11,.017),(.142,-.016),(.088,-.106),(.012,-.139)],.016)
        panel(m['shell'],[(0,.01),(.102,.039),(.134,.086),(0,.087)],.019)
        panel(trim,[(0,.01),(.11,.037),(.12,.05),(0,.023)],.009,.018)
        panel(trim,[(.012,-.14),(.084,-.116),(.14,-.024),(.085,-.093)],.006,.016)
        if not guard:
            panel(m['eye'],[(.021,.001),(.094,.021),(.061,.005),(.039,-.005)],.004,.012)
        for i in range(5):
            x=.028+.015*i
            panel(m['black'],[(x,-.029+.004*i),(x+.006,-.025+.004*i),
                              (x+.002,-.107+.009*i),(x-.004,-.109+.009*i)],.004,.02)
            f.bead(b,trim,p(s*x,h+.052+i*.004)+Y*.022,.0037,8)
    f.plate(b,trim,[p(x,h+z)+Y*.02 for x,z in [(0,.086),(.019,.018),(.009,-.092),(0,-.145),(-.009,-.092),(-.019,.018)]],
            Y*.009,.09,1.18)
    if guard:
        diamond(f,b,p(0,1.772)+Y*.016,.021,.034,m['gold'],m['metal'])
    else:
        diamond(f,b,p(0,1.791)+Y*.021,.033,.062,trim,m['stone'])


def coronet(f,m,blue):
    b='Head'
    trim=m['trim']
    for z,r,w in [(1.775,.157,.007),(1.815,.16,.012),(1.84,.165,.005)]:
        f.link(b,trim,(0,0,z),X*r,Y*r,w,52)
    for i in range(12):
        a=tau*i/12
        u=X*sin(a)+Y*cos(a)
        v=X*cos(a)-Y*sin(a)
        c=u*.16+Z*1.785
        height=(.354 if i==0 else .293 if i%2==0 else .187) if blue else (.227 if i==0 else .132 if i%2==0 else .084)
        tip=c+Z*height+u*(.038 if blue else .092)
        outline=[c-v*.043,c-v*.033+Z*.081,tip,c+v*.033+Z*.081,c+v*.043]
        f.plate(b,m['shell'],outline,u*.011,.062,1)
        for s in (-1,1):
            f.tube(b,trim,[c+s*v*.042,c+s*v*.031+Z*.074,tip+u*.012], [.005,.006,.0014],8)
        f.plate(b,trim,[c+Z*.022,c+v*.014+Z*.077,tip+u*.012,c-v*.014+Z*.077],u*.018,.082,.48)
        f.bead(b,m['stone'],c+u*.024+Z*.061,.008)
        if blue and i%2==0:
            f.link(b,trim,c+u*.029+Z*.131,v*.023,Z*.041,.003)
    if blue:
        return
    for s in (-1,1):
        def point(t):
            return Vector((s*(.116+.214*sin(2.077*t)),.016-.192*t+.112*sin(t*pi),1.747+.412*t**1.49))
        pts=[point(i/32) for i in range(33)]
        f.tube(b,m['iron'],pts,[.073*(1-i/33)**.83*(1+.064*cos(pi*i)) for i in range(33)],19)
        for i in range(1,29,2):
            c=pts[i]
            w=(pts[i+1]-pts[i-1]).normalized()
            u=w.cross(Y).normalized()
            r=.073*(1-i/33)**.83
            f.link(b,trim if i<7 or i==17 else m['iron'],c,u*r,w.cross(u)*r,.086*r)
        f.tube(b,trim,pts[27:],[.02,.016,.012,.008,.004,.0005],11)

def plume(f,m):
    rng=Random(316)
    b='Head'
    f.bead(b,m['gold'],(0,-.013,1.862),(.049,.052,.044))
    for j in range(49):
        offset=rng.uniform(-.067,.067)
        reach=rng.uniform(.19,.42)
        height=rng.uniform(.105,.205)
        rows=[]
        for i in range(15):
            t=i/14
            c=Vector((offset*sin(2*t)+.06*t*t,-.015-reach*t*t,1.877+height*sin(3.55*t)-.071*t**3))
            dx=X*(.001+.019*sin(pi*t)**.65)
            rows.append([c-dx,c+Z*.009,c+dx])
        f.grid(b,m['cloth'] if j%7 else m['black'],rows)


def mantle(f,m,guard,blue):
    b='Spine'
    def p(u,v):
        # A continuous velvet outer layer draped over the split train.
        a=u*(1.71 if guard else 1.79)
        fold=.018*cos(23*a+2*v)+.009*sin(43*a-3*v)
        x=((.402 if guard else .446)-.158*v+.071*sin(v*pi)+fold)*sin(a)
        y=-((.333 if guard else .402)-.195*v+fold)*cos(a)-(.131 if guard else .178)*(1-v)**1.37-.036+.053*v**7
        z=(.304 if guard else .096)+(1.16 if guard else 1.405)*v
        z+=.032*(1-v)**2*cos(a*8)+.018*sin(19*a)*(1-v)**4-.042*abs(u)
        return Vector((x,y,z))
    f.grid(b,m['cloth'],[[p(i/60,j/36) for i in range(-60,61)] for j in range(37)])
    trim=m['edge'] if guard else m['trim']
    for i in (0,1):
        f.tube(b,trim,[p(j/60,.008+.035*i)-.003*Y for j in range(-60,61)],.004,6)
        for s in (-1,1):
            f.tube(b,trim,[p(s*(1-.027*i),j/36)+s*X*.003 for j in range(37)],.005,6)
    if not guard:
        for s in (-1,1):
            for i in range(4):
                x=.076+i*.047
                z=.76-i*.082
                path=[(0,z-.147),(s*x,z),(s*x*.82,z+.071),(s*.03,z-.07)]
                if not blue:
                    path=[(0,z+.035),(s*x,z-.043),(s*x*.97,z+.088),(s*.062,z+.005)]
                line=[]
                for (u,v),(x1,z1) in zip(path,path[1:]):
                    line.extend(p(u+(x1-u)*t/10,v+(z1-v)*t/10)-Y*.011 for t in range(11))
                f.tube(b,trim,line,.006,6)
        f.tube(b,trim,[p(0,i/56)-Y*.009 for i in range(18,49)],.007,7)


def ermine(f,m,blue,count):
    rng=Random(442)
    for i in range(count):
        a=rng.random()*tau
        t=rng.random()
        side=X*cos(a)-Y*sin(a)
        r=.119+.201*t
        c=Vector((r*sin(a),(.135+.102*t)*cos(a)-.009,1.547+.035*sin(pi*t)-t*(.049+.074*cos(a)**2)))
        flow=(X*sin(a)+Y*cos(a))*(.065-.029*t)+side*rng.uniform(-.034,.034)
        drop=.022+.085*t**2
        k=rng.uniform(.67,1.22)
        size=rng.uniform(.001,.0035) if count>3000 else rng.uniform(.007,.017)
        rows=[]
        for j in range(6):
            u=j/5
            w=size*(1.001-u**1.6)
            q=c+k*(u*flow+Z*(.029*sin(pi*u)-drop*u*u))+side*.007*sin(pi*u+3*a)
            rows.append([q-w*side,q+Z*w*.78,q+w*side])
        f.grid('Chest',(m['pale'] if i%7 else m['ivory']) if blue else (m['soot'] if i%6 else m['black']),rows)


def unpose(f,b,first):
    bone=f.skin.parent.pose.bones[b]
    inv=bone.bone.matrix_local@bone.matrix.inverted()
    for i in range(first,len(f.v)):
        f.v[i]=tuple(inv@Vector(f.v[i]))


def harness(f,m,guard,blue):
    trim=m['edge'] if guard else m['trim']
    for s in (-1,1):
        for i in range(3):
            z=1.255-i*.056
            outline=[(.006,z+.035),(.149,z+.092),(.249,z+.163),(.198,z+.048),(.024,z-.027)]
            pts=[Vector((x*s,.224-.92*x*x,h)) for x,h in outline]
            f.plate('Chest',m['shell'],pts[::s],Y*.012,.086,1.21)
            f.tube('Chest',trim,[p+Y*.014 for p in pts[2:]+pts[:1]],.0033,7)
        c=Vector((s*.247,.188,1.43))
        end=Vector((s*.029,.249,1.319))
        chain(f,'Chest',trim,c,end,.047,16,.0036)
        diamond(f,'Chest',c,.032,.049,trim,m['cloth'] if guard else m['stone'])
        if guard:
            continue
        bone=('Left' if s<0 else 'Right')+'UpperArm'
        first=len(f.v)
        for j in range(5):
            cy=.14-.074*j
            z=1.445+.029*sin(pi*j/4)
            x=.244+.021*sin(pi*j/4)
            base=Vector((x*s,cy,z))
            tip=base+Vector((s*(.278+.04*sin(pi*j/4)),.033-.021*j,.079+.042*j))
            if blue:
                profile=[base-Z*.077,base+X*s*.17-Z*.065,tip,
                         base+X*s*.15+Z*.076,base+Z*.105]
                f.plate(bone,m['metal'],profile[::s],Y*.039,.08,.51)
                f.tube(bone,trim,[p+Y*.039 for p in profile[:3]],.005,8)
                f.plate(bone,m['edge'],[base+Y*.054,base+X*s*.163+Y*.059,tip+Y*.041,
                                         base+X*s*.119+Z*.043+Y*.052][::s],Y*.004)
            else:
                tip+=Z*.047
                f.bead(bone,m['iron'],base+X*s*.091,(.157,.092,.13),16)
                mid=base.lerp(tip,.57)
                f.tube(bone,m['iron'],[base,mid,tip],[.124,.068,.001],10)
                axis=(tip-base).normalized()
                u=axis.cross(Y).normalized()
                f.link(bone,trim,mid,u*.069,axis.cross(u)*.069,.008)
                f.tube(bone,trim,[mid+.069*Y,tip],.006,7,.17)
        unpose(f,bone,first)
    diamond(f,'Chest',(0,.252,1.32),.041,.078,trim,m['cloth'] if guard else m['stone'])


def dress(skin,close,images,blue):
    guard=bool(images)
    f=Forge(skin)
    m=palette(skin,images,blue)
    face(f,m,guard,blue)
    mantle(f,m,guard,blue)
    harness(f,m,guard,blue)
    if guard:
        plume(f,m)
    else:
        coronet(f,m,blue)
        weapon(f,m,blue)
        m['pale']=finish('Frost ermine',(.065,.057,.043),(.426,.399,.325),.017,.9,45,.002)
        m['soot']=finish('Charred pelt',(.006,.004,.004),(.091,.052,.04),.025,.891,52,.002)
        ermine(f,m,blue,1500)
        pile=Forge(skin)
        ermine(pile,m,blue,23000)
        obj=pile.build('Dusk winter mantle')
        close.objects.link(obj)
        bpy.data.collections['EXPORT'].objects.unlink(obj)
    fluting(f,m,guard,blue)
    f.build('Dusk court armour',1)


def weapon(f,m,blue):
    b='RightHand'
    hand=f.skin.parent.pose.bones[b]
    origin=hand.matrix@hand.bone.matrix_local.inverted()@Vector((.85,.022,1.42))
    first=len(f.v)
    trim=m['trim']
    direction=Vector((.81,.302,.058) if blue else (.864,.47,1.54))-origin
    length=direction.length
    axis=direction.normalized()
    cross=Y.cross(axis).normalized()
    normal=axis.cross(cross)
    def p(x,h,d=0):
        return origin+axis*h+cross*x+normal*d
    low=-.235 if blue else -.65
    high=.152 if blue else length
    f.tube(b,m['hide2'],[p(0,low),p(0,high)],.022,16)
    for i in range(33):
        h=low+(high-low)*i/32
        f.link(b,trim if i%4==0 else m['hide'],p(0,h),.022*cross,.022*normal,.003,12,5)
    f.bead(b,trim,p(0,low),.043)
    diamond(f,b,p(0,low,.039),.019,.03,trim,m['stone'])
    if blue:
        for s in (-1,1):
            outline=[p(0,.134),p(s*.051,.148),p(s*.048,length*.79),p(0,length)]
            f.plate(b,m['edge'],outline[::s],normal*.011,.076,1)
            f.plate(b,m['metal'],[p(0,.146,.018),p(s*.031,.157,.018),p(s*.019,length*.767,.018),
                                  p(0,length*.895,.018)][::s],normal*.005,.08,.54)
            f.plate(b,trim,[p(0,.106),p(s*.131,.125),p(s*.212,.051),p(s*.159,.169),p(0,.173)][::s],normal*.035,.1,.414)
            f.tube(b,trim,[p(0,.16,.032),p(s*.076,.232,.027),p(s*.048,.284,.027)],.008,9,.17)
        f.tube(b,trim,[p(0,.174,.027),p(0,length*.897,.027)],.004,8,.27)
        diamond(f,b,p(0,.15,.051),.041,.074,trim,m['stone'])
    else:
        def q(x,y,d=0):
            return p(x,length+y,d)
        for s in (-1,1):
            blade=[(0,-.085),(.127,-.081),(.21,-.202),(.233,-.098),(.242,.012),
                   (.22,.119),(.16,.211),(.119,.112),(0,.065)]
            f.plate(b,m['iron'],[q(s*x,h,-.024) for x,h in blade][::s],normal*.048,.066,.302)
            for sign in (-1,1):
                f.grid(b,m['edge'],[[q(s*x,h,.026*sign),q(s*x*1.12,h*1.13,0)] for x,h in blade[2:7]])
                f.tube(b,trim,[q(s*x*.87,h*.74,.035*sign) for x,h in blade[2:7]],.006)
                f.tube(b,trim,[q(s*.034,.001,.04*sign),q(s*.125,.023,.04*sign),q(s*.166,.087,.04*sign)],.01,8,.21)
        f.tube(b,m['metal'],[q(0,-.16),q(0,.089),q(0,.281)],[.035,.051,.001],8)
        diamond(f,b,q(0,0,.052),.046,.089,trim,m['stone'])
    unpose(f,b,first)


def fluting(f,m,guard,blue):
    trim=m['edge'] if guard else m['trim']
    for s,side in [(-1,'Left'),(1,'Right')]:
        # Vambrace cuffs follow the forearm in bind space.
        b=side+'LowerArm'
        for i in range(3):
            x=.564+i*.079
            r=(.104 if not guard else .092)-i*.009
            c=X*(s*x)+Z*1.42
            f.link(b,trim,c,Y*r,Z*r,.005,24,7)
            f.link(b,m['iron'],c+.011*s*X,Y*r,Z*r,.007,24,7)
            for j in range(10):
                a=tau*j/10
                f.bead(b,trim,c+(Y*cos(a)+Z*sin(a))*r+.011*s*X,.005,8)
        if not guard:
            b=side+'LowerLeg'
            for j in range(2):
                c=Vector((s*.115,.105,.376-.081*j))
                f.plate(b,m['shell'],[c+X*x+Z*z-Y*abs(x)*.63 for x,z in
                       [(0,.083),(.093,.139),(.077,.024),(0,-.076),(-.077,.024),(-.093,.139)]],
                        Y*.017,.09,.63)
                f.tube(b,trim,[c+Y*.018+X*x+Z*z-Y*abs(x)*.63 for x,z in
                       [(-.09,.135),(-.075,.024),(0,-.076),(.075,.024),(.09,.135)]],.004,7)
            if not blue:
                f.tube('Head',m['bronze'],[(s*.078,.102,1.575),(s*.116,.138,1.612),
                                            (s*.133,.167,1.694)],[.026,.018,.0006],10)
