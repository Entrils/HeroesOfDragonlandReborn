"""Draw the two seven-cell rows consumed by ForgeIcons, in ITEM_DATA order."""
from math import cos, sin, tau
from PIL import Image, ImageDraw, ImageColor, ImageFilter
from build_arsenal_data import UI, read, meta
from build_tactical_items import ITEM_DATA

S = 3
N = 256
ink, gold, light, brass = '#100f18', '#e6ae58', '#fff1be', '#905026'
tones = 'df634e 62e4e6 8bdfb2 ff5a34 a0b8d7 64ed77 ff642b 52caff a393ca ffd454 5cdbff 81eeac b8733e e74549'.split()
atlas = Image.new('RGBA', (7*N, 2*N))


def draw_icon(i):
    rgb = ImageColor.getrgb('#'+tones[i])
    def tone(k):
        return tuple(min(255, int(v*k)) for v in rgb)
    image = Image.new('RGBA', (S*N, S*N))
    d = ImageDraw.Draw(image)
    def pt(x,y): return (round(x*S), round(y*S))
    def line(points, color, w=3):
        d.line([pt(x,y) for x,y in points], fill=color, width=w*S, joint='curve')
    def shape(points, color, edge=ink, w=4):
        d.polygon([pt(x,y) for x,y in points],fill=color)
        if edge: line(points+[points[0]],edge,w)
    def oval(x,y,r,h,c,edge=None,w=3):
        d.ellipse((pt(x-r,y-h),pt(x+r,y+h)),fill=c,outline=edge,width=S*w)
    def box(x,y,a,b,c,edge=ink,w=3):
        d.rounded_rectangle((pt(x,y),pt(a,b)),radius=5*S,fill=c,outline=edge,width=w*S)
    def star(x,y,r,c=light,n=4):
        shape([(x+cos(tau*j/(2*n))*r*(.32 if j%2 else 1), y+sin(tau*j/(2*n))*r*(.32 if j%2 else 1))
               for j in range(2*n)],c,None)
    def cross(x,y,c):
        for color,w in ((ink,23),(c,16)):
            line([(x-26,y),(x+26,y)],color,w)
            line([(x,y-26),(x,y+26)],color,w)
    def plank(x,y,h):
        shape([(x-14,y+h),(x-14,y+16),(x,y),(x+14,y+16),(x+14,y+h)],'#934822')
        line([(x-9,y+h-6),(x-9,y+19),(x,y+6)],gold,4)
        line([(x+7,y+24),(x+3,y+50),(x+8,y+h-6)],'#5a291e',3)

    oval(128,130,94,94,tone(.47))
    image=image.filter(ImageFilter.GaussianBlur(23*S))
    d=ImageDraw.Draw(image)
    oval(128,130,101,101,None,tone(.65),2)
    for j in range(12):
        a=tau*(j+.5)/12
        star(128+101*cos(a),130+101*sin(a),5,gold)
    oval(128,216,83,10,ink)
    if i == 0:
        shape([(49,171),(150,84),(207,135),(106,219),(43,205)],'#ddbb85')
        for x in range(66,120,18): line([(x,172),(x+41,198)],brass)
        shape([(52,71),(136,44),(178,145),(88,180)],'#f1dcb7')
        for j in range(5): line([(62+j*7,82+j*20),(123+j*8,63+j*20)],'#ae8151',3)
        oval(148,99,66,67,'#d7ad79',ink,5)
        for j in range(4): oval(148,99,56-j*10,57-j*10,None,light,4)
        oval(148,99,18,19,ink)
        cross(91,160,'#bd3025')
    elif i < 6:
        box(105,27,151,66,brass)
        line([(111,32),(144,32)],gold,6)
        body=[(101,65),(155,65),(155,92),(202,123),(193,187),(163,212),(93,212),(63,187),(54,123),(101,92)]
        if i%2: body=[(101,65),(155,65),(155,91),(196,139),(174,204),(128,224),(82,204),(60,139),(101,91)]
        shape(body,tone(.22),ink,7)
        shape([(128+(x-128)*.87,146+(y-146)*.88) for x,y in body],tone(.55),gold,3)
        shape([(74,137),(111,114),(155,125),(182,112),(170,176),(127,201),(92,175)],tone(.87),None)
        line([(86,149),(93,124),(114,104)],light,6)
        box(91,50,165,73,brass)
        line([(98,56),(157,56)],light,4)
        box(96,80,160,91,gold)
        oval(128,157,39,39,tone(.22),gold,4)
        if i==1: star(128,157,31,'#defaff')
        if i==2:
            for x in (100,123): line([(x,140),(x+16,157),(x,174)],light,8)
        if i==3: shape([(139,124),(105,162),(126,162),(115,189),(153,150),(132,150)],light,None)
        if i==4: shape([(104,139),(152,139),(148,167),(128,187),(108,167)],tone(1.15),light,4)
        if i==5: cross(128,157,light)
        star(171,112,12)
    elif i<10:
        line([(135,85),(157,43),(183,56),(198,33)],ink,14)
        line([(135,85),(157,43),(183,56),(198,33)],gold,8)
        star(198,33,26,'#ff912a',7)
        star(198,33,14)
        box(99,60,159,94,brass)
        line([(104,68),(154,68)],light,5)
        oval(125,149,76,76,ink)
        for r in range(69,12,-2): oval(125-(69-r)*.35,149-(69-r)*.42,r,r,tone(.24+(69-r)*.012))
        oval(125,149,70,70,None,gold,3)
        oval(125,149,51,51,tone(.28),gold,4)
        if i==6:
            shape([(103,183),(94,152),(107,159),(100,128),(121,142),(132,104),(151,141),(159,164),(142,187)],tone(1.2),None)
            shape([(112,178),(124,147),(140,169),(133,185)],light,None)
        if i==7:
            for j in range(6):
                a=tau*j/6
                def p(x,y): return (125+x*cos(a)-y*sin(a),149+x*sin(a)+y*cos(a))
                line([p(0,0),p(41,0)],light,5)
                line([p(23,-10),p(32,0),p(23,10)],light,4)
        if i==8:
            for x,y,r in [(123,128,19),(105,148,18),(144,148,19),(126,160,16)]:
                oval(x,y,r,r,tone(1.18),light,2)
            line([(100,174),(138,174),(116,184)],light,4)
        if i==9: star(125,149,44,light,8)
        star(73,107,14)
    elif i==12:
        for j in range(5): plank(60+34*j,39+12*(j%2),166)
        for y in (95,166):
            box(37,y,220,y+22,'#615565')
            line([(40,y+4),(216,y+4)],'#d6c3a2',3)
            for x in (59,128,197): oval(x,y+11,6,6,gold,ink,2)
        line([(50,193),(199,83)],ink,22)
        line([(50,193),(199,83)],brass,15)
        line([(50,188),(197,79)],gold,3)
    elif i==13:
        box(56,40,73,222,brass)
        line([(61,43),(61,217)],gold,4)
        shape([(65,17),(80,43),(65,59),(50,43)],gold)
        shape([(75,57),(137,45),(202,66),(220,52),(209,123),(216,167),(171,149),(116,158),(75,148)],'#981c32',gold,5)
        shape([(83,66),(138,53),(130,145),(82,139)],tone(1),None)
        shape([(108,80),(134,99),(146,69),(158,100),(184,83),(170,128),(119,128)],gold,ink,3)
        star(145,111,12,light)
    else:
        plank(128,76,136)
        for y in (141,180,197): box(104,y,152,y+12,gold)
        for sign in (-1,1):
            shape([(128,162),(128+sign*64,125),(128+sign*83,62),(128+sign*45,95),(128,123)],brass,gold)
        shape([(128,24),(181,88),(128,153),(75,88)],tone(.36),gold,6)
        shape([(128,34),(128,143),(86,88)],tone(.75),None)
        if i==10:
            shape([(75,89),(106,66),(149,66),(181,89),(149,111),(106,111)],light)
            oval(128,88,17,22,tone(.55),ink)
            oval(128,88,7,17,ink)
            star(135,78,9)
        else: cross(128,88,light)
    return image.resize((N,N), Image.Resampling.LANCZOS)


for i in range(len(ITEM_DATA)):
    atlas.paste(draw_icon(i), (i%7*N, i//7*N))
path = UI/'TacticalItems.png'
atlas.save(path)
meta(path, 'TextureImporter:'+read(UI/'ForgeItems.png.meta').split('TextureImporter:')[1])
