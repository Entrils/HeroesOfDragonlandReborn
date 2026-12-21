"""Periodic height fields in metres, sRGB albedo and URP masks for 4 m terrain tiles."""
import math

import bpy
import numpy as np

SIZE = 1024
Y, X = np.mgrid[:SIZE, :SIZE].astype(np.float32) / SIZE


def smooth(x):
    t = np.clip(x, 0, 1)
    return t*t*(3-2*t)


def field(rng, nx, ny=None, u=X, v=Y):
    ny = ny or nx
    grid = rng.uniform(-1, 1, (ny, nx)).astype(np.float32)
    x, y = u*nx, v*ny
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    a, b = smooth(x-i), smooth(y-j)
    return ((1-a)*((1-b)*grid[j % ny, i % nx]+b*grid[(j+1) % ny, i % nx]) +
            a*((1-b)*grid[j % ny, (i+1) % nx]+b*grid[(j+1) % ny, (i+1) % nx])).astype(np.float32)


def tint(rgb, tone):
    return np.array(rgb, dtype=np.float32)[None, None, :]*tone[..., None]


def scatter(rng, color, height, count, kind, density):
    # Work in small wrapped patches. Every pebble, midrib and twig can cross both seams.
    for _ in range(count):
        x, y = rng.integers(0, SIZE, 2)
        if rng.random() > density[y, x]:
            continue
        if kind == 'chip':
            r = 1.4 + 16 * rng.random()**3
            width = r*rng.uniform(.39, .92)
            palette = [(119,112,97), (82,78,69), (141,133,117), (106,103,92)]
        elif kind == 'leaf':
            r = rng.uniform(6, 18)
            width = r*rng.uniform(.26, .53)
            palette = [(137,100,51), (106,85,48), (163,124,62), (90,85,47), (110,91,67)]
        else:
            r = rng.uniform(5, 28)
            width = rng.uniform(.48, 1.5)
            palette = [(114,91,62), (84,73,53), (136,113,75)]
        angle = rng.uniform(0, math.tau)
        c, s = math.cos(angle), math.sin(angle)
        d = np.arange(-math.ceil(r+3), math.ceil(r+3)+1, dtype=np.float32)
        i, j = d[None, :], d[:, None]
        u, v = (i*c+j*s)/r, (i*s-j*c)/width
        patch = np.ix_((y+d.astype(int)) % SIZE, (x+d.astype(int)) % SIZE)
        if kind == 'chip':
            phi = np.arctan2(v, u)
            edge = 1-np.hypot(u,v)+.09*np.cos(5*phi+angle)+.055*np.cos(3*phi)
            relief = np.minimum(.66, np.maximum(0,edge)**.6)*r*.00165
            detail = .94+.085*u+.06*v
        elif kind == 'leaf':
            v += .2*np.sin(3*u)
            edge = 1-np.abs(v)-u*u-.12*u+.08*np.cos(14*u)
            vein = np.exp(-v*v*100)
            detail = .91+.16*vein+.055*np.cos(23*u+6*np.abs(v))+.09*np.sign(v)
            relief = .0015+.001*vein+.002*np.abs(v)
        else:
            edge = np.minimum(1-np.abs(u), 1-np.abs(v+.22*np.sin(u*4)))
            detail, relief = 1., .002
        coverage = smooth(edge*width+.42)
        grain = rng.uniform(.92,1.08,edge.shape)
        pigment = np.array(palette[rng.integers(len(palette))])*rng.uniform(.73,1.12)
        contact = np.exp(-np.square(np.minimum(edge,0)*width/1.3))
        base = color[patch] * (1-.22*contact[...,None])
        color[patch] = base + (tint(pigment, detail*grain)-base)*coverage[...,None]
        height[patch] += relief*coverage


def surface(kind):
    rng = np.random.default_rng(998+sum(map(ord,kind)))
    n = lambda scale: field(rng, scale)
    broad = n(4)+.48*n(9)+.25*n(17)
    grit = n(67)+.52*n(146)+.33*n(298)
    grain = rng.normal(0,1,X.shape).astype(np.float32)
    variation = 1+.115*broad+.08*grit+.042*grain
    height = .012*broad+.0023*grit+.00054*grain
    density = np.clip(.64+.45*n(8)+.22*n(21),.12,1)
    if kind == 'Bark':
        # Broken, tapering vertical plates and deep warped fissures.
        drift = .023*field(rng,6,3)+.011*field(rng,15,6)+.003*field(rng,42,19)
        groove = field(rng,33,6,X+drift,Y)+.36*field(rng,77,14,X+drift,Y)
        split = smooth((.18-np.abs(groove))/.18)
        fibre = field(rng,185,26,X+drift,Y)+.5*field(rng,375,49,X+drift,Y)
        lichen = smooth((broad+.47*grit+.12*grain-.54)*2)
        color = tint((105,88,68),variation+.19*fibre+.16*groove-.38*split)
        color += tint((15,29,18),lichen)
        height = .006*groove-.008*split+.0013*fibre+.00038*grain+.0011*lichen
    elif kind in ('ForestFloor','DirtPath','HighlandGravel'):
        forest = kind == 'ForestFloor'
        gravel = kind == 'HighlandGravel'
        base = (91,74,54) if forest else (115,115,107) if gravel else (128,106,79)
        moss = smooth((n(6)+.33*grit+.26*n(26)+.1*grain+.29)*1.3)
        color = tint(base,variation)
        color += tint((-9,20,1),moss*(1 if forest else .26))
        height += moss*.004
        scatter(rng,color,height,6400 if gravel else 1850 if forest else 3200,'chip',density)
        scatter(rng,color,height,2100 if forest else 420 if not gravel else 80,'twig',density)
        scatter(rng,color,height,940 if forest else 80 if not gravel else 25,'leaf',density)
    elif kind == 'BattlefieldPaving':
        # Staggered courses. Each block has a slightly different worn bevel and patina.
        u, v = X+.004*grit+.003*broad, Y+.003*n(44)+.002*grit
        row = np.floor(v*6).astype(int)
        col = np.floor(u*4+.5*(row%2)).astype(int)
        block = rng.uniform(-1,1,(6,4))[row%6,col%4]
        edge = np.minimum((.5-np.abs((u*4+.5*(row%2))%1-.5))/4, (.5-np.abs(v*6%1-.5))/6)
        worn = smooth((edge-.0015)/.013)
        moss = smooth((.038-edge)*27)*smooth(.45+grit*.55+broad)
        height += .024*worn+.004*block*worn
        color = tint((122,115,100), variation+.092*block-.41*(1-worn))
        color += tint((-20,4,-21),moss)
        scatter(rng,color,height,650,'chip',density*(1-worn))
    elif kind == 'CorruptedAsh':
        # Distances to two nearest periodic cell centres define branching shrinkage cracks.
        u, v = (X+.013*broad+.004*grit)*12, (Y+.011*n(9)+.004*grit)*12
        i,j = np.floor(u).astype(int), np.floor(v).astype(int)
        sites = rng.uniform(.14,.86,(2,12,12))
        first = second = np.full(X.shape,10.)
        for dx in (-1,0,1):
            for dy in (-1,0,1):
                a,b = sites[:,(j+dy)%12,(i+dx)%12]
                dist = np.hypot(u-i-dx-a,v-j-dy-b)
                second = np.minimum(second,np.maximum(first,dist))
                first = np.minimum(first,dist)
        crack = smooth(1-(second-first)/.098)
        height += .007*first-.011*crack
        color = tint((95,89,99),variation-.36*crack+.05*first)
        scatter(rng,color,height,650,'chip',density)
    else:
        raise ValueError(kind)
    # Centre differences with wrapping; bark repeats every 2 m, terrain every 4 m.
    size = 2 if kind == 'Bark' else 4
    dx,dy = [(np.roll(height,1,k)-np.roll(height,-1,k))*SIZE/(2*size) for k in (1,0)]
    normal = np.stack((dx,dy,np.ones_like(dx)),axis=-1)
    normal /= np.linalg.norm(normal,axis=-1,keepdims=True)
    mask = np.zeros((*X.shape,4),dtype=np.float32)
    mask[:,:,1] = 1
    mask[:,:,3] = np.clip(.124-.027*grit-.018*broad+.009*grain,.063,.185)
    return {'BaseColor':np.clip(color/255,0,1),'Normal':normal*.5+.5,'Mask':mask}


def trail_edges(path, forest):
    # The published 3.2 m path uses U=0..0.8 of a 4 m repeat. Break up both shoulders.
    rng = np.random.default_rng(591)
    ragged = .048*field(rng,5,9)+.024*field(rng,24)+.011*field(rng,81)
    distance = np.minimum(X,.8-X)
    weight = smooth((distance-.052+ragged)/.134)[...,None]
    return mix_maps(forest,path,weight)


def mix_maps(a,b,t):
    normal = (1-t)*a['Normal']+t*b['Normal']-.5
    normal /= np.maximum(np.linalg.norm(normal,axis=-1,keepdims=True),.0001)
    return {'Normal':.5+.5*normal,
            'BaseColor':((1-t)*a['BaseColor']**2.2+t*b['BaseColor']**2.2)**(1/2.2),
            'Mask':(1-t)*a['Mask']+t*b['Mask']}


def save(folder, stem, maps):
    for suffix, values in maps.items():
        name = f'T_{stem}_{suffix}'
        image = bpy.data.images.new(name, width=SIZE, height=SIZE, alpha=True)
        if suffix != 'BaseColor':
            image.colorspace_settings.name = 'Non-Color'
        rgba = np.ones((*X.shape,4),dtype=np.float32)
        rgba[:,:,:values.shape[2]] = values
        image.pixels.foreach_set(rgba.ravel())
        image.filepath_raw = str(folder/(name+'.png'))
        image.file_format = 'PNG'
        image.save()
        bpy.data.images.remove(image)
    print('Wrote',stem,flush=True)


def biome_surfaces(folder, pairs, biomes):
    maps = {}
    for kind in ('HighlandGravel','BattlefieldPaving','CorruptedAsh'):
        maps['BS_'+kind] = surface(kind)
        save(folder,'BS_'+kind,maps['BS_'+kind])
    maps['AF_ForestFloor'] = surface('ForestFloor')
    rng = np.random.default_rng(875)
    t = smooth((X-.15)/.7+.22*field(rng,5)+.095*field(rng,19)+.043*field(rng,61))
    t = np.where(X<.04,0,np.where(X>.96,1,t))[...,None]
    for first,second in pairs:
        a,b = maps[biomes[first]], maps[biomes[second]]
        save(folder,'BS_Transition'+first+second,mix_maps(a,b,t))
