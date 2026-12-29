#!/usr/bin/env python3
"""Materialize a local PlayOnline comparison from the user's original ZIPs.
No third-party art is distributed with the package. Python 3.8+, no dependencies.
"""
import argparse, shutil, struct, uuid, zipfile
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--png',required=True,type=Path)
p.add_argument('--ang',required=True,type=Path)
p.add_argument('--out',required=True,type=Path,help='A new directory inside the Unity project Assets directory')
p.add_argument('--motion',action='store_true',help='Also reconstruct the animated category screen using original extracted frames')
p.add_argument('--context',action='store_true',help='Include the contextual guide using the original shared help chrome')
p.add_argument('--cascade',action='store_true',help='Include the three-level menu template and original sample audio')
a=p.parse_args()
source=Path(__file__).resolve().parents[2]/'Samples~'/'Presentation'
assets={
 'Backdrop.png':('png','/help/img_s/bg01s.png',(640,480)),
 'Sheet.png':('png','/help/img_s/sh01s.png',(40,380)),
 'Watermark.png':('png','/help/basis/img_i/bp01i.png',(190,190)),
 'Title.png':('png','/help/basis/img_i/tl01i.png',(594,78)),
 'Section.png':('png','/help/img_s/tx01s.png',(257,26)),
 'MenuNormal.png':('ang','/help/img_s/mn01s.ang.0000.0000.png',(254,24)),
 'MenuHover.png':('ang','/help/img_s/mn01s.ang.0001.0001.png',(254,24)),
 # Frame 2 is largely transparent; use frame 1 for press rather than assuming its sequence semantics.
 'MenuPressed.png':('ang','/help/img_s/mn01s.ang.0001.0001.png',(254,24)),
}
if a.motion:
    for i in range(1,12):
        for frame in (0,1):
            assets[f'Category{i:02d}_{frame}.png']=('ang',f'/help/img_s/si{i:02d}s.ang.{frame:04d}.{frame:04d}.png',(198,49))
if a.out.exists() and any(a.out.iterdir()):p.error('output must be new or empty; refusing to overwrite authored files')
resolved={}
with zipfile.ZipFile(a.png) as png,zipfile.ZipFile(a.ang) as ang:
    for name,(archive,suffix,dims) in assets.items():
        z={'png':png,'ang':ang}[archive]
        matches=[n for n in z.namelist() if n.endswith(suffix)]
        if len(matches)!=1:raise ValueError(f'{suffix}: expected exactly one input, got {len(matches)}')
        data=z.read(matches[0]);assert data[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',data[16:24])==dims, suffix
        resolved[name]=data
    a.out.mkdir(parents=True,exist_ok=True)
    for name,data in resolved.items():(a.out/name).write_bytes(data)
views=['BasicGuide.aui','Guide.auis']+(['MotionGuide.aui','MotionGuide.auis'] if a.motion else [])
if a.context or a.cascade:views.append('ContextGuide.aui')
if a.cascade:views.extend(['CascadeGuide.aui.txt','GuideClick.wav'])
for name in views:shutil.copyfile(source/name,a.out/name)
for name in list(assets)+views:
    meta=source/(name+'.meta')
    # Independent copy of the reference; don't reuse the package sample's GUIDs.
    target=a.out/meta.name
    lines=meta.read_text().splitlines()
    lines=[('guid: '+uuid.uuid4().hex) if line.startswith('guid: ') else line for line in lines]
    target.write_text('\n'.join(lines)+'\n')
print(f'Wrote {len(resolved)} original textures and a reconstructed AUI view to {a.out}')
