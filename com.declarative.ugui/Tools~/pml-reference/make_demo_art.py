#!/usr/bin/env python3
"""Generate original test skins; no PML assets included. Requires Pillow."""
from pathlib import Path
import math
from PIL import Image, ImageDraw

out = Path(__file__).resolve().parents[2] / 'Samples~' / 'Presentation'
out.mkdir(parents=True, exist_ok=True)

def gradient(w, h, top, bottom):
    im=Image.new('RGBA',(w,h)); d=ImageDraw.Draw(im)
    for y in range(h):
        t=y/max(1,h-1); d.line((0,y,w,y),fill=tuple(round(a+(b-a)*t) for a,b in zip(top,bottom)))
    return im

im=gradient(640,480,(50,83,117,255),(16,38,68,255));overlay=Image.new("RGBA",im.size);d=ImageDraw.Draw(overlay)
for y in range(0,480,4):d.line((0,y,640,y),fill=(183,220,255,13))
for r in (57,75,98,130):d.ellipse((320-r,240-r,320+r,240+r),outline=(180,221,255,60),width=1)
for dx in (-70,-32,32,70):d.ellipse((320-abs(dx),142,320+abs(dx),338),outline=(180,221,255,28))
Image.alpha_composite(im,overlay).save(out/'Backdrop.png')
im=gradient(40,380,(235,242,250,252),(177,199,218,252));d=ImageDraw.Draw(im);d.line((0,0,39,0),fill=(255,255,255,255));d.line((0,377,39,377),fill=(48,69,93,255),width=3);im.save(out/'Sheet.png')
im=Image.new('RGBA',(190,190));d=ImageDraw.Draw(im)
for r in (85,66,43):d.ellipse((95-r,95-r,95+r,95+r),outline=(48,91,133,30),width=3)
d.line((20,95,170,95),fill=(48,91,133,27),width=2);d.line((95,20,95,170),fill=(48,91,133,27),width=2)
d.ellipse((83,83,107,107),fill=(48,91,133,40));im.save(out/'Watermark.png')
im=Image.new('RGBA',(594,78));bar=gradient(594,40,(83,109,136,255),(20,40,64,255));mask=Image.new('L',bar.size);ImageDraw.Draw(mask).rounded_rectangle((0,0,593,39),radius=19,fill=255);im.paste(bar,(0,12),mask);d=ImageDraw.Draw(im);d.rounded_rectangle((1,13,592,50),radius=18,outline=(170,204,234,255));d.ellipse((542,4,592,54),fill=(40,65,95,255),outline=(204,228,246,255),width=2);d.ellipse((554,16,580,42),outline=(204,228,246,255),width=2);d.line((567,16,567,42),fill=(204,228,246,255));d.line((554,29,580,29),fill=(204,228,246,255));im.save(out/'Title.png')
im=gradient(257,26,(80,110,141,255),(32,56,84,255));d=ImageDraw.Draw(im);d.line((0,0,256,0),fill=(176,209,236,255));im.save(out/'Section.png')
for name,top,bottom,edge in [('Normal',(74,108,145,255),(35,61,91,255),(123,164,206,255)),('Hover',(139,183,220,255),(56,107,160,255),(222,243,255,255)),('Pressed',(44,78,113,255),(24,44,67,255),(111,164,207,255))]:
    im=gradient(254,24,top,bottom);mask=Image.new('L',im.size);ImageDraw.Draw(mask).rounded_rectangle((0,0,253,23),radius=12,fill=255);im.putalpha(mask);d=ImageDraw.Draw(im);d.rounded_rectangle((0,0,253,23),radius=12,outline=edge);im.save(out/f'Menu{name}.png')
