"""Paint royal damask, chased metal, cabochons and faction-specific tarnish.
Run with system Python (Pillow and NumPy), before exporting either king.
"""
from pathlib import Path
import numpy as np
from PIL import Image

root = Path(__file__).resolve().parents[2] / "Assets/Art/Textures/Characters"
for team in ("TeamA", "TeamB"):
    blue = team == "TeamA"
    source = root / "CastleGuard"
    dest = root / "FortressKings" / team
    stem = "T_FortressKing_" + team
    base = np.array(Image.open(source / f"T_CastleGuard_{team}_BaseColor.png").convert("RGB"))
    normal = np.array(Image.open(source / "T_CastleGuard_Normal.png").convert("RGB"))
    mask = np.array(Image.open(source / "T_CastleGuard_Mask.png").convert("RGBA"))
    tile = len(base) // 4
    y,x = np.mgrid[:tile,:tile] / tile
    rng = np.random.default_rng(814 if blue else 932)
    for index in range(16):
        row,col = divmod(index,4)
        section = np.s_[(3-row)*tile:(4-row)*tile,col*tile:(col+1)*tile]
        rgb = base[section].astype(float)
        detail = rgb.mean(axis=2)
        grain = np.clip(detail-np.median(detail),-21,24)
        kind = index%8
        if kind in (0,1,2):
            palette = ([(53,64,76),(153,159,157),(161,125,69)] if blue else
                       [(63,58,56),(149,127,99),(151,96,59)])
            rgb = np.array(palette[kind])+grain[...,None]
            if kind==2:
                # A repeating linenfold engraving runs around the crown bands.
                leaves = np.abs(np.sin(8*np.pi*x)-np.sin(6*np.pi*y))<.095
                rgb += leaves[...,None]*np.array((16,12,5))
                mask[section][...,3] = np.clip(147+grain+leaves*28,0,255)
        if kind in (5,7):
            phase=2*np.pi
            warp=np.sin(phase*6*x)*np.sin(phase*4*y)
            vines=np.abs(np.cos(phase*(5*x+.23*np.sin(phase*3*y))))**12
            weave=rng.normal(0,2.4,x.shape)+2.6*np.cos(phase*(x*149+y*83))
            border=(abs(abs(x-.5)-.44)<.006)|(abs(y-.89)<.006)
            hue=([26,55,83] if blue else [93,33,40]) if kind==5 else ([34,40,44] if blue else [47,37,35])
            rgb=np.array(hue)+(grain*.65+weave+9*warp+8*vines)[...,None]
            if kind==5:
                rgb[border]=np.array((148,118,71))+grain[border,None]
        if index==14:
            tint=(28,111,135) if blue else (150,38,38)
            grain=grain*.22+10*np.sin(8*x+7*y)
            rgb=np.array(tint)+grain[...,None]
            mask[section]=[43,255,0,237]
            normal[section]=[128,128,255]
        if index==6:
            fibres=np.cos(2*np.pi*(93*x+1.6*y+.55*np.sin(10*y+18*x)))
            tips=np.exp(-((x-.51)/.115)**2-((y-.19)/.27)**2)
            hue=np.array((146,139,117) if blue else (62,54,49))
            rgb=hue+(grain*.73+fibres*8-44*tips)[...,None]
            mask[section]=[0,235,0,49]
        base[section]=np.uint8(np.clip(rgb,0,255))
    for name,pixels in [('BaseColor',base),('Normal',normal),('Mask',mask)]:
        Image.fromarray(pixels).save(dest/f'{stem}_{name}.png')
