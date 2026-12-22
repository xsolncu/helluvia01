"""Static check only. Run with Python 3 and Pillow."""
from pathlib import Path
from collections import deque
from PIL import Image
import re
root=Path(__file__).resolve().parents[2]/'Content/Mechanics/Sanctuary'
def read(n):return (root/('Sanctuary'+n+'.cs')).read_text(encoding='utf8')
def group(n):
    s=read('Layout').split(n+'={')[1].split('};')[0]
    return [tuple(map(int,r.split(','))) for r in re.findall(r'new\(([\d,]+)\)',s)]
def rect(x,y,w,h):return {(i,j) for i in range(x,x+w) for j in range(y,y+h)}
occupied=set()
names=set()
for src,dx,dy in [('Arcades',0,0),('DecorCatalog',413,188)]:
    s=read(src)
    for n,x,y,w,h,m in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)',s):
        x,y,w,h=map(int,(x,y,w,h))
        names.add(n)
        with Image.open(root/f'Assets/Bays/{n}.png') as im:
            assert im.size==(16*w,16*h) and im.mode=='RGBA',n
            im.verify()
        for suffix in ('','Stone'):assert 'class AzureBay'+n+suffix+' :' in s
        if not m:m='1'*(w*h)
        assert len(m)==w*h
        cells={(dx+x+k%w,dy+y+k//w) for k,c in enumerate(m) if c=='1'}
        assert not occupied&cells,n
        occupied.update(cells)
assert occupied==rect(413,155,112,112)|rect(333,191,80,55)|rect(525,192,80,58)
print(len(names),'modules,',len(occupied),'unique frames')
def run(n):return list(map(int,read('DecorPlacements').split(n+'={')[1].split('}')[0].split(',')))
stairs=[18]*26+run('West')+[31]*25+run('East')+[19]*11+[20]*2+[21]*16
def solid(x,y):
    if x<413:return (y in (206,219) and not 394<=x<406) or y>=241
    if x>=525:return y in (209,219) or y>=241
    if y<188:return y==181
    if y<226:return (y>=219 or y==188+stairs[x-413]) and not (y>219 and 463<=x<477)
    if y>=241:return y==241 or y>=257 or x<451 or x>=487
    return False
ledges=[tuple(map(int,m)) for m in re.findall(r'\((\d+),(\d+),(\d+)\)',read('DecorPlacements').split('Ledges={')[1].split('};')[0])]
assert len(ledges)==11
steps={(413+i,188+stairs[i]) for i in [*range(26,44),*range(69,83)] if stairs[i]<31}
rocks=set().union(*(rect(x,y,w,1) for x,y,w in ledges))
platforms=rect(413,181,112,1)|rect(463,219,14,1)|rect(463,241,14,1)|rect(525,209,15,1)|rect(525,219,15,1)|steps|rocks
assert platforms<=occupied
for x,y,w in ledges:
    assert all((u,y) in platforms for u in range(x,x+w))
for name in re.findall(r'new\("(\w+)",',read('Trim')):
    assert (root/'Assets'/f'{name}.png').is_file(),name
with Image.open(root/'Assets/Empyrean.png') as im:
    assert im.size==(2048,1536) and im.convert('RGBA').getchannel('A').getextrema()==(255,255)
for cls in ['DecorTile','SceneArt']:assert 'SanctuaryMaterialArt.Back(' in read(cls)
print(len(ledges),'floating ledges,',len(steps),'one-way stair cells')
stations=group('Stations')
assert len(stations)==12
for locked in [False,True]:
    air={p for p in occupied if not solid(*p)}|platforms
    if locked:air-=rect(413,181,112,1)
    def clear(x,y):return all((a,b) in air for a in (x,x+1) for b in range(y-3,y))
    for x,y,w,h in group('Shafts'):
        top=185 if locked and y==181 else y
        assert all(clear(i,j) for i in range(x,x+w-1) for j in range(top,y+h+1)),(x,y)
        assert all((i,y+h) not in air for i in range(x,x+w))
    for x,y in steps|rocks:
        assert (x,y) in air and ((x,y+1) in air or y==218),(x,y)
    for x in (398,470,531):
        bottom=257 if x==470 else 241
        top=(185 if locked else 181) if x==470 else (199 if x==398 else 209)
        for yy in range(bottom*16,top*16-1,-1):
            assert all((i,j) in air for i in (x,x+1) for j in range((yy-46)//16,(yy-1)//16+1)),(x,yy)
    if locked:assert (470,181) not in air
    seen={(470,257)}
    q=deque(seen)
    while q:
        x,y=q.popleft()
        for nx,ny in ((x+1,y),(x-1,y),(x,y-1),(x,y+1),(x-1,y-1),(x+1,y-1),(x+1,y+1),(x-1,y+1)):
            if (nx,ny) not in seen and clear(nx,ny):
                seen.add((nx,ny));q.append((nx,ny))
    for k,p in enumerate(stations):
        assert (p not in air or p in platforms) and (p in seen)==(k!=4 or not locked),(locked,k,p)
    for y in (219,241):assert all(clear(x,y) for x in range(335,603) if y==241 or not 438<=x<=498)
    print('gate closed',locked,'reachable NPC stations',sum(p in seen for p in stations),'three clear lift routes')
for n,x,y in re.findall(r'new\("(\w+)",(\d+),(\d+)\)',read('Trim')):
    w,h=Image.open(root/f'Assets/{n}.png').size
    x,y=int(x)*16,int(y)*16
    for i,j,sw,sh in group('Shafts'):
        assert x+w<=16*i or x>=(i+sw)*16 or y+h<=16*j or y>=16*(j+sh),(n,x,y)
for n,h in [('Mist',228),('Cloudbank',302),('Nimbus',494)]:
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.size==(1536,h) and im.mode=='RGBA'
assert 'Preview=preview' in read('Access') and 'SanctuaryAccess.Preview ||' in read('Runtime')
print('PASS: no trim in flight lanes, four sky layers, preview entry')

# These checks model the authored stair geometry, not the game's collision engine.
placements=read('DecorPlacements')
assert 't.Slope=StairSlope(x,y)' in placements
assert 'West[west+1]==row+1' in placements and 'SlopeType.SlopeDownLeft' in placements
assert 'East[east-1]==row+1' in placements and 'SlopeType.SlopeDownRight' in placements
for name,left,runway in [('West',439,run('West')),('East',482,run('East'))]:
    heights=[(188+y)*16 for y in runway]
    segments=[]
    for n,h in enumerate(heights):
        a=heights[max(0,n-1)]
        b=heights[min(n+1,len(heights)-1)]
        if a>h or b>h:
            assert (left+n,h//16) in steps
        segments.append((max(a,h),max(h,b)))
    assert all(abs(a-b)<=16 for a,b in segments)
    assert all(a[1]==b[0] for a,b in zip(segments,segments[1:]))
    path=[a+(b-a)*u/16 for a,b in segments for u in range(16)]+[segments[-1][1]]
    assert sorted([path[0],path[-1]])==[16*(206 if name=='West' else 207),16*219]
    for width in (20,24):
        heights=[min(path[x:x+width]) for x in range(len(path)-width+1)]
        for direction in (heights,heights[::-1]):
            for stride in (1,3,6,9,12):
                assert all(abs(a-b)<=stride for a,b in zip(direction,direction[stride:]))
    print(name,sum(a!=b for a,b in segments),'ramps, continuous in both directions')
for n,size in [('Tracery',(640,1632)),('Zephyr',(768,512)),('Threshold',(240,16))]:
    with Image.open(root/f'Assets/{n}.png') as im:assert im.size==size and im.mode=='RGBA'
assert 'MagicPixel' not in read('Trim') and '"Join"' not in read('Trim')
for cls in ['DecorTile','SceneArt','Materials']:assert 'Back(' in read(cls)
assert 'DrawSources(sb,time)' in read('AmbientSystem')
# The two cut lines used to split the vertical beam. Test the actual four
# pixels either side of the axis at both interfaces, including their alpha.
def cross_section(name,start,y):
    with Image.open(root/f'Assets/Bays/{name}.png') as im:
        return [im.getpixel(((470-start)*16+u,y)) for u in range(-4,4)]
for up,x,down,z in [('CrownBridge',413,'Angel',455),('Reflection',450,'Meridian',465)]:
    a=cross_section(up,x,-1)
    b=cross_section(down,z,0)
    assert a==b and a==a[::-1],(up,down,a,b)
    assert a[3][-1]==255 and a[3][2]==255
    print(up,down,'8 px core RGBA match')
for n in names:
    with Image.open(root/f'Assets/Bays/{n}.png') as im:
        for i in range(0,im.height,2):
            a=im.crop((0,i,im.width,i+1)).tobytes()
            b=im.crop((0,i+1,im.width,i+2)).tobytes()
            assert a==b and all(a[j::8]==a[j+4::8] for j in range(4)),n
print('All 81 bays use exact 2x2 pixel clusters')
def profile(name,x):
    seq=read('Materials').split('[] '+name+'={')[1].split('};')[0].replace('f','')
    pts=[tuple(map(float,p.split(','))) for p in re.findall(r'\(([.0-9,]+)\)',seq)]
    assert pts==sorted(pts,key=lambda p:p[0])
    if x>=pts[0][0]:
        for (u,y),(v,z) in zip(pts,pts[1:]):
            if x<v:return round((y+(z-y)*(x-u)/(v-u))*8)/8
    return 9999
for x,y in [(470,225),(454,230),(413,205),(525,209),(525,223),(470,186),(470,252),(489,173)]:
    assert profile('Roof' if y>=181 else 'Spire',x)<=y
for x,y in [(520,171),(523,178),(524,185),(527,196),(416,172),(416,184),(409,193),(604,195),(334,195)]:
    assert profile('Roof' if y>=181 else 'Spire',x)>y
for group in ('WarmLights','ColdLights'):
    arr=read('AmbientSystem.Lights').split(group+'={')[1].split('};')[0]
    anchors=[list(map(float,r.replace('f','').split(','))) for r in re.findall(r'new\(([^()]+)\)',arr)]
    assert len(anchors)==(80 if group=='WarmLights' else 74)
    for x,y,*rest in anchors:assert (int(x),int(y)) in occupied
    print(group,len(anchors),'fixtures,',sum(int(r[2]) if len(r)>2 else 1 for r in anchors),'emission points')
assert (root/'Assets/Plume.png').is_file()
assert 'DrawRoomMotion(sb,t)' in read('AmbientSystem.Sources')
assert 'DrawOffering(sb,t)' in read('AmbientSystem.Motion')
assert 'DrawFootfall(sb,t)' in read('AmbientSystem.Motion')
residents=re.findall(r'public sealed class (\w+) : SanctuaryResident\s*\{\s*protected override int Station=>(\d+);\s*protected override string Sprite=>"(\w+)"',read('Residents'))
assert sorted(int(idx) for _,idx,_ in residents)==list(range(len(stations)))
assert set(re.findall(r'Ensure<(Sanctuary\w+)>\(\);',read('Runtime')))=={name for name,_,_ in residents}
for name,idx,sprite in residents:
    assert Image.open(root/f'Assets/{sprite}.png').size==(48,46)
assert (root/'Assets/Sigil.png').is_file()
assert 'ShouldSave => false' in read('Subworld')
assert 'SanctuaryAccess.Active' in read('LightLift')
print('PASS: wall atlas, coverage, sky, beam, all NPC registrations and sprites')

# Test the actual atlas samples, rather than a flattened screenshot.
def pixel_at(x,y):
    i,j=x//16+321,y//16+148
    for src,dx,dy in [('Arcades',0,0),('DecorCatalog',413,188)]:
        for name,u,v,w,h,m in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)',read(src)):
            col,row=i-int(u)-dx,j-int(v)-dy
            if 0<=col<int(w) and 0<=row<int(h) and (not m or m[row*int(w)+col]=='1'):
                with Image.open(root/f'Assets/Bays/{name}.png') as im:
                    return im.getpixel((col*16+x%16,row*16+y%16))
    raise AssertionError((i,j))
for x,y in [(2384,112),(2320,136),(3180,706),(3346,710),(4510,1360)]:
    assert pixel_at(x,y)[3]<12,(x,y,pixel_at(x,y))
for x,y in [(2384,142),(3198,706),(3356,720),(4518,1360)]:
    r,g,b,a=pixel_at(x,y)
    assert a>=240 and b>=245,(x,y)
print('PASS: crown, eastern roof, lookout and trial crystal alpha samples')

import math
wind=read('Trim.Wind')
fabric=re.findall(r'new\("(\w+)", (\d+), (\d+), (true|false)\)',wind)
assert len(fabric)==36 and {r[0] for r in fabric}=={p.stem for p in (root/'Assets/Fabric').glob('*.png')}
swags=re.findall(r'new\("SilkFall",(\d+),(\d+)\)',read('Trim'))
assert len(swags)==4
for n,x,y,style in fabric+[('SilkFall',int(x)*16,int(y)*16,'false') for x,y in swags]:
    path=root/'Assets'/('' if n=='SilkFall' else 'Fabric')/(n+'.png')
    with Image.open(path) as im:
        w,h=im.size
        assert im.mode=='RGBA' and im.getchannel('A').getextrema()==(0,255),n
    x,y=int(x),int(y)
    assert not (w%2 or h%2 or x%2 or y%2),n
    assert (x//16,y//16) in occupied,n
    flag=style=='true'
    size=h if flag else w
    limit=6 if flag else 4
    amt=min(limit,size*(.046 if flag else .036))
    # Sample strip displacements through a full breeze. Equal offsets are
    # batched, so each strip must cover the original span once.
    movement=0
    for frame in range(90):
        t=frame*.12
        q=x*.0037+y*.0019
        gust=.72*math.sin(1.83*t-q)+.28*math.sin(3.1*t+.7*q)
        offsets=[]
        for k in range(0,size,2):
            u=k/(size-2)
            weight=u*u if flag else math.sin(math.pi*u)
            offsets.append(2*round(weight*(.72*gust+.28*math.sin(t*3.65-x*.016-5.7*u))*amt/2))
        assert offsets[0]==0 and (flag or offsets[-1]==0),n
        assert max(abs(p-q) for p,q in zip(offsets,offsets[1:]))<=2,n
        movement=max(movement,max(map(abs,offsets)))
    assert 0<movement<=limit,n
for n in ('Petal','Leaf'):
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.size==(12,12) and im.getchannel('A').getextrema()==(0,255)
assert 'SanctuaryAmbientSystem.Enabled' in read('Trim')
assert 'DrawCloth(sb,time,moving)' in read('Trim') and 'if(moving)DrawLeaves' in read('Trim')
print('PASS: 40 textile placements, pinning and motion bounds, petal and leaf assets')
