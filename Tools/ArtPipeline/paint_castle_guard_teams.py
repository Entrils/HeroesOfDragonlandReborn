"""Generate the wardens' registered albedo, tangent normal and metallic/smoothness atlas."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

folder = Path(__file__).resolve().parents[2] / "Assets/Art/Textures/Characters/CastleGuard"
size = 2048
tile = size // 4
rng = np.random.default_rng(18071)
maps = {k: Image.new(mode, (size, size)) for k, mode in
        [('BaseColor','RGB'), ('TeamA_BaseColor','RGB'), ('TeamB_BaseColor','RGB'),
         ('Normal','RGB'), ('Mask','RGBA')]}
# Tempered iron, polished rims, old brass, riveted mail, hide, heraldic wool, visor shadow, lining.
palette = [(55,62,69), (135,140,143), (127,98,57), (66,71,76),
           (66,43,33), (103,85,69), (22,24,27), (49,44,41)]
metals = [.86,.95,.81,.82,.02,0,.50,0]
gloss = [.52,.71,.46,.39,.27,.15,.23,.19]
Y,X = np.mgrid[:tile,:tile]
for i in range(16):
    kind = i % 8
    cloud = np.asarray(Image.fromarray(rng.integers(0,255,(16,16),dtype=np.uint8)).resize(
        (tile,tile),Image.Resampling.BICUBIC)).astype(float)/255
    fine = rng.normal(0,1,(tile,tile))
    scores = Image.new("L",(tile,tile))
    draw = ImageDraw.Draw(scores)
    for _ in range(330 if kind < 4 else 65):
        x,y = rng.integers(0,tile,2)
        length = rng.exponential(10)+2
        draw.line((x,y,x+length,y+length*rng.normal(-.45,.31)),fill=int(rng.integers(60,220)))
    scar = np.asarray(scores.filter(ImageFilter.GaussianBlur(.35)))/255
    pit = np.maximum(0,(.42-cloud)*3)*np.maximum(0,fine-.6)
    weave = np.sin(X*1.35)*np.cos(Y*1.41)
    grain = (cloud-.5)*27+fine*2 + scar*32 - pit*20
    height = .55*fine+2.7*scar-2*pit
    if kind in (5,7):
        grain += weave*9
        height += weave*3
    if kind == 4:
        height += 1.8*np.sin(Y*.78+cloud*23)
    dy,dx=np.gradient(height*.16)
    normals=np.stack((-dx,dy,np.ones_like(dx)),axis=-1)
    normals/=np.linalg.norm(normals,axis=-1,keepdims=True)
    origin = (i%4*tile, size-(i//4+1)*tile)
    def paste(channel,data):
        maps[channel].paste(Image.fromarray(np.uint8(np.clip(data,0,255))),origin)
    paste('Normal',(normals*.5+.5)*255)
    paste('Mask',np.stack((np.clip(metals[kind]-.22*pit,0,1),np.clip(.95-.18*pit+.05*cloud,0,1),
                          np.zeros_like(dx),np.clip(gloss[kind]+.12*(cloud-.5)-.10*pit+.10*scar,0,1)),axis=-1)*255)
    for channel,tint in [('BaseColor',palette[kind]),('TeamA_BaseColor',(39,69,101)),
                         ('TeamB_BaseColor',(112,43,44))]:
        color=np.array(tint if kind==5 else palette[kind])+grain[...,None]
        if kind in (0,1,2,3):
            patina=np.maximum(0,(.38-cloud)*2.1)[...,None]
            color+=patina*np.array((38,8,-17) if kind!=2 else (-29,18,8))
        # Woven border and a split lance / three bars on the cloth panels.
        if kind==5:
            u,v=X/tile,Y/tile
            border=(abs(u-.10)<.005)|(abs(u-.90)<.005)|(abs(v-.89)<.006)
            if channel.startswith('TeamB'):
                badge=(np.minimum(abs(u-.50),np.minimum(abs(u-.40),abs(u-.60)))<.017)&(abs(v-.48)<.15-abs(u-.5)*.4)
            else:
                badge=(abs(abs(u-.5)-(.60-v)*.58)<.022)&(v>.27)&(v<.6)
            color[border|badge]=np.array((151,133,98))+grain[border|badge,None]
        paste(channel,color)
for name,atlas in maps.items():
    atlas.save(folder/f"T_CastleGuard_{name}.png", compress_level=6)
