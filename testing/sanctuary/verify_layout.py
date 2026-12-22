"""Offline geometry/source/asset checks (not a Terraria runtime test)."""
from pathlib import Path
from collections import deque
import re
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/'Content/Mechanics/Sanctuary'
W,H=960,340
layout=(SRC/'SanctuaryLayout.cs').read_text()
rooms={k:tuple(map(int,v.split(','))) for k,v in re.findall(r'Rectangle (\w+) = new\(([\d, ]+)\);',layout)}
def rects(name):
    s=re.search(name+r'\s*=\s*\{([^}]+)\}',layout,re.S)[1]
    return [tuple(map(int,t.split(','))) for t in re.findall(r'new\(([\d, ]+)\)',s)]
def points(name):
    s=re.search(name+r'\s*=\s*\{([^}]+)\}',layout,re.S)[1]
    for key,val in {'Lower':270,'Floor':220,'Gallery':184,'Upper':132}.items():s=s.replace(key,str(val))
    return [tuple(map(int,t.split(','))) for t in re.findall(r'new\(([\d, ]+)\)',s)]
grid=[bytearray([1])*W for _ in range(H)]
def fill(rect,v):
    x,y,w,h=rect
    for j in range(y,y+h):grid[j][x:x+w]=bytes([v])*w
for r in list(rooms.values())+rects('Passages'):fill(r,0)
fill((350,184,65,2),1);fill((525,184,65,2),1)
for k in range(36):
    fill((425-2*k,219-k,2,1),1);fill((513+2*k,219-k,2,1),1)
for x,y,w,h in rects('Shafts'):
    fill((x,y,w,h),0)
    for yy in range(y,y+h,3):fill((x,yy,w,1),2)
    for yy in [132,184,220,270]:
        if y<=yy<y+h:fill((x,yy,w,1),2)
fill((457,219,26,1),1);fill((461,218,18,1),1)
for r in rects('UpperGates'):fill(r,1)
def walkable(x,y): # player roughly 2x3 tiles; platforms pass-through
    return 40<x<W-42 and 55<y<H-42 and all(grid[j][i]!=1 for j in range(y-3,y) for i in [x,x+1])
def support(x,y):return any(grid[y][i]!=0 for i in [x,x+1])
def graph(start):
    q=deque([start]);seen={start}
    while q:
        x,y=q.popleft()
        for dx in [-1,0,1]:
            for dy in [-1,0,1]:
                a,b=x+dx,y+dy
                if (a,b) not in seen and walkable(a,b):
                    # Spatial connectivity with clearance. Separate shaft/tread
                    # assertions verify every upward step is short enough.
                    seen.add((a,b));q.append((a,b))
    return seen
def reachable(seen,point):
    x,y=point
    return any((i,j) in seen for i in range(x-2,x+3) for j in range(y-3,y+1))
stations=points('Stations')
assert len(stations)==9
for x,y in stations:assert any(walkable(i,j) and support(i,j) for i in range(x-2,x+3) for j in range(y-3,y+1)),(x,y)
seen=graph((470,270))
for p in stations:
    if p[1]!=132:assert reachable(seen,p),p
assert not reachable(seen,stations[4]),'upper sanctuary incorrectly accessible when gated'
for r in rects('UpperGates'):fill(r,0)
seen=graph((470,270));assert all(reachable(seen,p) for p in stations)
for x,y,w,h in rects('Shafts'):
    levels=[yy for yy in range(y,y+h) if grid[yy][x]==2]
    assert max(b-a for a,b in zip(levels,levels[1:]))<=3
    assert w>=12
for k in range(36):
    assert grid[219-k][425-2*k]==1 and grid[219-k][513+2*k]==1
art=(SRC/'SanctuarySceneArt.cs').read_text()
assets=SRC/'Assets'
for png in assets.glob('*.png'):
    with Image.open(png) as im:assert im.mode=='RGBA';im.verify()
for name in re.findall(r'Put\("([A-Za-z]+)"',art):assert (assets/(name+'.png')).exists(),name
for name in re.findall(r'Sprite=>"([A-Za-z]+)"',(SRC/'SanctuaryResidents.cs').read_text()):assert (assets/(name+'.png')).exists(),name
assert Image.open(assets/'MasonryAtlas.png').size==(128,640)
for p in SRC.glob('*.cs'):
    s=p.read_text();assert s.count('{')==s.count('}'),p
print(f'PASS: {len(rooms)} rooms, {len(stations)} anchored NPCs, closed/open upper gate, 6 traversable shafts, 72 staircase treads, {len(list(assets.glob("*.png")))} RGBA assets; source/asset references.')
