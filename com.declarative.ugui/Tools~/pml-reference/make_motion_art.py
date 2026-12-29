#!/usr/bin/env python3
"""Original two-frame category tile art for MotionGuide. No game art or fonts."""
from pathlib import Path
from PIL import Image, ImageDraw
import math, uuid, re
out=Path(__file__).resolve().parents[2]/'Samples~'/'Presentation'
meta_template=(out/'MenuNormal.png.meta').read_text()
# Cool, low-contrast skins with a compact illuminated pictogram well.
icons=['controls','login','menu','content','navigator','mail','chat','files','manga','service','history']
colors=[(121,209,240),(134,218,189),(164,184,249),(227,191,124),(127,215,240),(225,197,134),(176,203,247),(144,214,181),(209,173,242),(151,176,188),(235,211,147)]

def tile(i,frame):
    # 3x supersampling produces crisp, antialiased curves at original PML-scale dimensions.
    k=3; w,h=198,49
    im=Image.new('RGBA',(w*k,h*k));d=ImageDraw.Draw(im)
    def xy(v): return tuple(round(a*k) for a in v)
    def line(points,fill,width=1):d.line([xy(v) for v in points],fill=fill,width=max(1,round(width*k)),joint='curve')
    def rect(b,fill=None,outline=None,width=1,r=0):
        if r:d.rounded_rectangle(xy(b),radius=r*k,fill=fill,outline=outline,width=width*k)
        else:d.rectangle(xy(b),fill=fill,outline=outline,width=width*k)
    def ellipse(b,fill=None,outline=None,width=1):d.ellipse(xy(b),fill=fill,outline=outline,width=width*k)
    tint=colors[i]; glow=tuple(min(255,int(x*(1.13 if frame else .84))) for x in tint)
    # Shadow and beveled capsule; frame 1 changes lighting, not layout.
    rect((1,4,197,48),(20,35,54,110),r=12)
    grad=Image.new('RGBA',im.size);gd=ImageDraw.Draw(grad)
    top=(72,111,145) if not frame else (100,155,194)
    bottom=(32,57,83) if not frame else (46,87,127)
    for y in range(h*k):
        t=y/(h*k-1);c=tuple(round(a*(1-t)+b*t) for a,b in zip(top,bottom));gd.line((0,y,w*k,y),fill=c+(255,))
    mask=Image.new('L',im.size);ImageDraw.Draw(mask).rounded_rectangle(xy((1,1,196,45)),radius=11*k,fill=255)
    im.paste(grad,(0,0),mask);d=ImageDraw.Draw(im)
    rect((1,1,196,45),outline=(160,199,228,255) if frame else (115,151,185,255),r=11)
    line([(48,3),(185,3)],(207,228,244,135));line([(48,43),(185,43)],(14,30,49,210))
    ellipse((5,4,43,42),(23,47,72,255),outline=glow+(255,),width=1)
    ellipse((8,7,40,39),(37,66,90,255),outline=(108,153,180,255))
    # Deliberately simple glyphs: line geometry in a 24x24 box, no borrowed logos.
    c=glow+(255,); x,y=24,23
    if i==0:
        rect((13,18,35,29),outline=c,r=3);line([(17,23),(24,23)],c,2);line([(20.5,19.5),(20.5,26.5)],c,2);ellipse((28,20,31,23),c);ellipse((32,24,35,27),c)
    elif i==1:
        rect((16,20,32,32),outline=c,r=2);d.arc(xy((19,11,29,24)),180,360,fill=c,width=2*k);ellipse((22,24,26,28),c)
    elif i==2:
        for j in range(3):rect((15,14+j*7,33,17+j*7),c,r=1)
    elif i==3:
        for xx in (14,25):
            for yy in (13,24):rect((xx,yy,xx+9,yy+9),outline=c,r=2)
    elif i==4:
        ellipse((13,12,35,34),outline=c);line([(18,29),(22,18),(31,15),(27,26),(18,29)],c,2)
    elif i==5:
        rect((12,16,36,31),outline=c,r=2);line([(13,17),(24,25),(35,17)],c,2)
    elif i==6:
        rect((12,14,36,28),outline=c,r=5);line([(18,28),(16,33),(24,28)],c,2)
        for xx in (18,24,30):ellipse((xx-1,20,xx+1,22),c)
    elif i==7:
        line([(13,17),(21,17),(24,20),(35,20),(35,32),(13,32),(13,17)],c,2)
    elif i==8:
        rect((12,13,36,33),outline=c,r=2);line([(24,14),(24,32)],c,1);line([(16,19),(21,19)],c);line([(27,19),(32,19)],c)
    elif i==9:
        ellipse((13,12,35,34),outline=c);line([(19,18),(29,18),(29,21),(24,25),(24,27)],c,2);ellipse((23,29,25,31),c)
    else:
        ellipse((13,12,35,34),outline=c);line([(24,15),(24,23),(30,26)],c,2)
    for j in range(3):
        xx=181+j*4;ellipse((xx,21,xx+2,23),glow+(255 if frame else 130,))
    return im.resize((w,h),Image.Resampling.LANCZOS)
for i,icon in enumerate(icons):
    for frame in (0,1):
        name=f'Category{i+1:02d}_{frame}.png';tile(i,frame).save(out/name)
        meta=out/(name+'.meta')
        if not meta.exists():meta.write_text(re.sub(r'^guid: [0-9a-f]+','guid: '+uuid.uuid5(uuid.NAMESPACE_URL,'com.declarative.ugui/Presentation/'+name).hex,meta_template,flags=re.M))
print('Generated',len(icons)*2,'original category sprites')
