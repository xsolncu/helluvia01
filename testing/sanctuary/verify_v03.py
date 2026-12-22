"""Static map and frame checks. Run with Python 3 and Pillow."""
from pathlib import Path
from collections import deque
import re
from PIL import Image
src=Path(__file__).resolve().parents[2]/'Content/Mechanics/Sanctuary'
def read(n):return (src/('Sanctuary'+n+'.cs')).read_text(encoding='utf8')
layout=read('Layout')
catalog=read('DecorCatalog')
decor=read('DecorPlacements')
def values(s):return tuple(map(int,s.split(',')))
def group(key):
    return [values(v) for v in re.findall(r'new\(([\d,]+)\)',re.search(key+r'=\{([^}]+)\}',layout)[1])]
def area(r):
    x,y,w,h=r
    return {(i,j) for i in range(x,x+w) for j in range(y,y+h)}
rooms={k:values(v) for k,v in re.findall(r'Rectangle (\w+)=new\(([\d,]+)\)',layout)}
air=set()
for r in [*rooms.values(),*group('Passages'),*group('Shafts')]:air.update(area(r))
gates=set().union(*map(area,group('UpperGates')))
platforms=set()
for x,y,w,h in group('Shafts'):
    levels=[j for j in range(y+2,y+h) if (x==531 and j==207) or j in (158,233,260) or (y+h-j)%3==0]
    assert max(b-a for a,b in zip([y]+levels,levels+[y+h]))<=4
    platforms.update((i,j) for j in levels for i in range(x,x+w))
used=set()
for n,x,y,w,h,m in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+),"([01]+)"\)',catalog):
    x,y,w,h=map(int,(x,y,w,h))
    im=Image.open(src/'Assets/Bays'/f'{n}.png')
    assert im.size==(16*w,16*h) and len(m)==w*h
    a=im.getchannel('A')
    for k,c in enumerate(m):
        u,v=k%w,k//w
        assert a.crop((16*u,16*v,16*u+16,16*v+16)).getextrema()==(255*int(c),)*2
        if c=='0':continue
        pos=413+x+u,188+y+v
        assert pos not in used
        used.add(pos)
    for suffix in ('','Stone'):assert 'class AzureBay'+n+suffix+' :' in catalog
assert used==area(rooms['Nave'])
print('nave frames:',len(used))
for n,x,b in re.findall(r'new\("(\w+)",(\d+),(\d+)\)',decor):
    x,b=int(x),int(b)
    w,h=values(re.search('"'+n+r'"=>\(([\d,]+)\)',catalog)[1])
    assert Image.open(src/'Assets/Decor'/f'{n}.png').size==(16*w,16*h)
    cells=area((x-w//2,b-h,w,h))
    assert not cells&used and cells<=air and not cells&platforms,n
    used.update(cells)
def stairs(side):return list(values(re.search(side+r'=\{([\d,]+)\}',decor)[1]))
heights=[18]*26+stairs('West')+[31]*25+stairs('East')+[19]*11+[20]*2+[21]*16
assert len(heights)==112 and max(abs(a-b) for a,b in zip(heights,heights[1:]))<=1
for col,h in enumerate(heights):
    for row in {h,*range(31,38)}:air.remove((413+col,188+row))
stations=group('Stations')
for x,y in stations:assert (x,y) not in air and (x,y-1) in air,(x,y)
for closed in (True,False):
    available=air-gates if closed else air
    seen={(470,292)}
    q=deque(seen)
    while q:
        x,y=q.popleft()
        for a,b in [(x-1,y),(x+1,y),(x,y-1),(x,y+1),(x+1,y-1),(x-1,y-1),(x-1,y+1),(x+1,y+1)]:
            if (a,b) not in seen and all((i,j) in available for i in (a,a+1) for j in range(b-3,b)):
                seen.add((a,b));q.append((a,b))
    for k,p in enumerate(stations):assert (p in seen)==(k!=4 or not closed),(k,p,closed)
    print('gate closed',closed,'accessible stations',sum(p in seen for p in stations))
print('PASS: frame masks, clearances, shaft spacing, stairs, gates, NPC support and prop conflicts')
