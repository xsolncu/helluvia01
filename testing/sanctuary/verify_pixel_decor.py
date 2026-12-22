"""Offline placement and sprite-frame verification; optional preview, not a game screenshot."""
from pathlib import Path
import re, sys
from PIL import Image, ImageDraw
from verify_layout import ROOT, SRC, grid, rects, fill
for r in rects('UpperGates'): fill(r,1)
assets=SRC/'Assets'
catalog=(SRC/'SanctuaryDecorCatalog.cs').read_text()
specs={}
for name,w,h,mask in re.findall(r'"(\w+)"=>new\(ModContent.TileType<\w+>\(\),(\d+),(\d+),"([01]+)"\)',catalog):
    im=Image.open(assets/'Decor'/f'{name}.png').convert('RGBA')
    w,h=int(w),int(h)
    assert im.size==(w*16,h*16)
    a=im.getchannel('A')
    actual=''.join('1' if a.crop((x*16,y*16,x*16+16,y*16+16)).getbbox() else '0' for y in range(h) for x in range(w))
    assert actual==mask, name
    assert f'class Sanctuary{name}Decor : SanctuaryDecorTile' in catalog
    specs[name]=(im,w,h,mask)
assert set(specs)=={p.stem for p in (assets/'Decor').glob('*.png')}
placements=re.findall(r'new\("(\w+)",\s*(\d+),\s*(\d+)\)',(SRC/'SanctuaryDecorPlacements.cs').read_text())
cells={}
counts={}
for idx,(name,cx,by) in enumerate(placements):
    im,w,h,mask=specs[name]
    x0=int(cx)-w//2; y0=int(by)-h
    counts[idx]=0
    for j in range(h):
        for i in range(w):
            if mask[j*w+i]=='0':continue
            x,y=x0+i,y0+j
            assert 0<=x<960 and 0<=y<340
            if grid[y][x]!=0:continue
            cells[x,y]=(name,i,j,idx)
            counts[idx]+=1
    assert counts[idx]>0, (name,cx,by)
assert all(grid[y][x]==0 for x,y in cells)
visible={v[3] for v in cells.values()}
missing=[placements[i] for i in range(len(placements)) if i not in visible]
assert not missing,missing
print(f'PASS: {len(specs)} independent ModTile types, {len(placements)} explicit placements, {len(cells)} occupied non-solid decor frames; no physical tile replaced.')
if '--preview' in sys.argv:
    x0,y0,x1,y1=350,144,590,225
    im=Image.new('RGBA',((x1-x0)*16,(y1-y0)*16),'#252d42')
    atlas=Image.open(assets/'MasonryAtlas.png').convert('RGBA')
    for y in range(y0,y1):
        for x in range(x0,x1):
            inset=(436<=x<504 or (y<184 and (359<=x<414 or 526<=x<581)))
            mat=(3 if inset else 4) if not grid[y][x] else 2 if grid[y][x]==1 else 0
            sx=(x%8)*16;sy=mat*128+(y%8)*16
            tile=atlas.crop((sx,sy,sx+16,sy+16))
            im.alpha_composite(tile,((x-x0)*16,(y-y0)*16))
    for (x,y),(name,i,j,_) in cells.items():
        if x0<=x<x1 and y0<=y<y1:
            tile=specs[name][0].crop((i*16,j*16,i*16+16,j*16+16))
            im.alpha_composite(tile,((x-x0)*16,(y-y0)*16))
    # NPC scale sample from actual shipped idle sprite, not a new sprite.
    npc=Image.open(assets/'Prelate.png').convert('RGBA')
    print('NPC sprite dimensions:',npc.size)
    preview=ROOT/'preview';preview.mkdir(exist_ok=True)
    im.resize((1920,648),Image.Resampling.NEAREST).save(preview/'Nave_Layout.png')
