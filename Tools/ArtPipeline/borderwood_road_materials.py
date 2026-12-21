"""Blender-only materials for the road lighting and surface study."""
import bpy


class Surface:
    def __init__(self, name, color=(.3,.3,.3), rough=.7):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.mat.diffuse_color = (*color,1)
        self.tree = self.mat.node_tree
        self.shader = self.tree.nodes.get('Principled BSDF')
        self.shader.location = (620,300)
        self.tree.nodes.get('Material Output').location = (980,300)
        self.set('Base Color', (*color,1))
        self.set('Roughness',rough)

    def set(self, name, value):
        self.put(self.shader.inputs[name], value)

    def put(self, socket, value):
        if isinstance(value,bpy.types.NodeSocket):
            self.tree.links.new(value,socket)
        else:
            socket.default_value = value

    def node(self, kind, x, y):
        n = self.tree.nodes.new('ShaderNode'+kind)
        n.location = (x,y)
        return n

    def mix(self, a, b, weight, x,y, mode='MIX'):
        n = self.node('MixRGB', x,y)
        n.blend_type = mode
        for i,v in enumerate((weight,a,b)):
            self.put(n.inputs[i],v)
        return n.outputs[0]

    def attr(self, name, x,y):
        n = self.node('Attribute',x,y)
        n.attribute_name = name
        return n.outputs['Fac']

    def normal(self, rgb, height, strength, distance):
        norm = self.node('NormalMap',-180,-250)
        norm.inputs['Strength'].default_value = strength
        self.put(norm.inputs['Color'],rgb)
        bump = self.node('Bump',180,-280)
        bump.inputs['Distance'].default_value = distance
        bump.inputs['Strength'].default_value = .38
        self.put(bump.inputs['Height'],height)
        self.put(bump.inputs['Normal'],norm.outputs[0])
        self.set('Normal',bump.outputs[0])

    def scan(self, folder, name, coord, x, box=False):
        result = []
        for j,suffix in enumerate(('diff','rough','nor_gl','disp')):
            texture = self.node('TexImage',x,700-340*j)
            texture.label = name+'  /  '+suffix
            path = folder / f'{name}_{suffix}_2k.jpg'
            image = bpy.data.images.load(str(path),check_existing=True)
            if tuple(image.size) != (2048,2048):
                raise ValueError(path)
            if j:
                image.colorspace_settings.name = 'Non-Color'
            texture.image = image
            if box:
                texture.projection = 'BOX'
                texture.projection_blend = .36
            self.put(texture.inputs[0],coord)
            result.append(texture.outputs[0])
        return result

    def noise(self, coord, scale,x,y):
        n = self.node('TexNoise',x,y)
        n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = 4
        self.put(n.inputs['Vector'],coord)
        return n.outputs['Fac']


def road(folder):
    s = Surface('Cart track  •  mud, water and forest floor',(.21,.105,.052))
    samples = []
    for j,key in enumerate(('brown_mud','forest_floor')):
        uv = s.node('UVMap',-1840+j*510,1060)
        uv.uv_map = ('Clay','Litter')[j]
        samples.append(s.scan(folder,key,uv.outputs[0],-1600+j*510))
    edge = s.attr('litter',-1040,1110)
    wet = s.attr('wet',-490,1080)
    diff,rough,rgb,h = [s.mix(a,b,edge,-545,680-j*340) for j,(a,b) in enumerate(zip(*samples))]
    s.set('Base Color',s.mix(diff,(.26,.31,.38,1),wet,-120,660,'MULTIPLY'))
    s.set('Roughness',s.mix(rough,(.15,.15,.15,1),wet,-120,350))
    s.normal(rgb,h,.68,.028)
    return s.mat


def mineral(folder, kind):
    bark = kind=='Bark'
    s = Surface(kind+'  •  fissures and lichen',(.19,.142,.08) if bark else (.25,.265,.215))
    coord = s.node('TexCoord',-1750,840).outputs['UV' if bark else 'Object']
    scale = s.node('VectorMath',-1520,810)
    scale.operation = 'MULTIPLY'
    s.put(scale.inputs[0],coord)
    scale.inputs[1].default_value = (2,1.42,1) if bark else (.72,.72,.72)
    diff,r,normal,h = s.scan(folder,'bark_brown_02' if bark else 'mossy_rock',scale.outputs[0],-1180,not bark)
    tint = {'Bark':(.66,.62,.56,1),'Limestone':(.73,.71,.67,1),'Boulder':(.57,.67,.67,1)}[kind]
    if not bark:
        # Box projection has no consistent UV tangent. Derive relief from the height scan.
        s.set('Base Color',s.mix(diff,tint,.86,-430,620,'MULTIPLY'))
        bump = s.node('Bump',80,-170)
        bump.inputs['Distance'].default_value = .064
        bump.inputs['Strength'].default_value = .62
        s.put(bump.inputs['Height'],h)
        s.set('Normal',bump.outputs[0])
    else:
        s.set('Base Color',s.mix(diff,tint,.77,-440,660,'MULTIPLY'))
        s.normal(normal,h,.76,.032)
    s.set('Roughness',r)
    return s.mat


def leaf(name,low,high,transmission=.26,grass=False):
    s = Surface(name,high,.61)
    uv = s.node('TexCoord',-1510,440).outputs['UV']
    separate = s.node('SeparateXYZ',-1210,680)
    s.put(separate.inputs[0],uv)
    mottling = s.noise(uv,9,-1230,300)
    f = s.mix(separate.outputs['Y'],mottling,.36,-910,650)
    colour = s.mix((*low,1),(*high,1),f,-680,580)
    if not grass:
        # The folded leaves and fern pinnae share a central ridge at u=0.5.
        dist = s.node('Math',-920,260)
        dist.operation = 'SUBTRACT'
        s.put(dist.inputs[0],separate.outputs['X'])
        dist.inputs[1].default_value = .5
        ridge = s.node('Math',-675,256)
        ridge.operation = 'ABSOLUTE'
        s.put(ridge.inputs[0],dist.outputs[0])
        rib = s.node('Math',-450,255)
        rib.operation = 'LESS_THAN'
        s.put(rib.inputs[0],ridge.outputs[0])
        rib.inputs[1].default_value = .018
        colour = s.mix(colour,(*high,1),rib.outputs[0],-205,610)
        bump = s.node('Bump',70,50)
        s.put(bump.inputs['Height'],rib.outputs[0])
        bump.inputs['Distance'].default_value = .00032
        s.set('Normal',bump.outputs[0])
    s.set('Base Color',colour)
    trans = s.node('BsdfTranslucent',595,540)
    s.put(trans.inputs['Color'],colour)
    mix = s.node('MixShader',950,360)
    s.put(mix.inputs[0],transmission)
    s.put(mix.inputs[1],s.shader.outputs[0])
    s.put(mix.inputs[2],trans.outputs[0])
    output = s.tree.nodes['Material Output']
    output.location = (1210,360)
    s.put(output.inputs[0],mix.outputs[0])
    return s.mat


def palette(folder):
    mats = {key:mineral(folder,key) for key in ('Bark','Limestone','Boulder')}
    mats['Soil'] = road(folder)
    for name,base,tip in [
            ('Leaves',(.022,.038,.013),(.11,.164,.052)),
            ('LeavesLight',(.04,.054,.009),(.275,.258,.066)),
            ('Sedge',(.022,.028,.007),(.24,.263,.067)),
            ('Straw',(.044,.033,.011),(.52,.322,.082)),
            ('Fern',(.013,.041,.018),(.115,.224,.064)),
            ('Fern tip',(.055,.078,.015),(.299,.336,.066)),
            ('Copper',(.082,.019,.005),(.58,.155,.018)),
            ('Ochre',(.11,.048,.009),(.72,.42,.074)),
            ('Ash',(.045,.018,.009),(.198,.088,.028))]:
        mats[name] = leaf(name,base,tip,.30,name in ('Sedge','Straw'))
    pool = Surface('Rain water  •  broken reflections',(.041,.032,.019),.073)
    pool.set('IOR',1.333)
    pool.set('Transmission Weight',.45)
    bump = pool.node('Bump',10,-190)
    pool.put(bump.inputs['Height'],pool.noise(pool.node('TexCoord',-750,0).outputs['Object'],6,-495,0))
    bump.inputs['Distance'].default_value = .002
    bump.inputs['Strength'].default_value = .16
    pool.set('Normal',bump.outputs[0])
    mats['Rain'] = pool.mat
    gold = Surface('Starwort  •  pale amber',(.98,.51,.077))
    gold.set('Emission Color',(1,.39,.036,1))
    gold.set('Emission Strength',.65)
    mats['Bloom'] = gold.mat
    return mats
