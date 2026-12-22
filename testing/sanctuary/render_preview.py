"""Offline material/placement preview; not an in-game screenshot."""
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from pathlib import Path
import math
from verify_layout import ROOT,SRC,rooms,grid,stations,rects
A=SRC/'Assets'
# Main hall native world coordinates, same as the C# scene placement.
x0,y0,x1,y1=346,140,594,224
w,h=(x1-x0)*16,(y1-y0)*16
im=Image.new('RGBA',(w,h),(35,50,68,255))
atlas=Image.open(A/'MasonryAtlas.png')
def tile(i,j,m):
    x,y=(i-x0)*16,(j-y0)*16
    sx,sy=(i%8)*16,128*m+(j%8)*16
    im.paste(atlas.crop((sx,sy,sx+16,sy+16)),(x,y))
for j in range(y0,y1):
    for i in range(x0,x1):tile(i,j,4)
def put(n,x,b,w=None,h=None):
    a=Image.open(A/(n+'.png')).convert('RGBA')
    if w or h:a=a.resize((w or a.width,h or a.height),Image.Resampling.NEAREST)
    im.alpha_composite(a,((x-x0)*16-a.width//2,(b-y0)*16-a.height))
for x in [371,405,437,503,535,569]:put('Window',x,222,256,1056)
for x in [354,389,421,519,551,586]:put('Column',x,220,96,1168)
for x in range(352,590,8):put('Frieze',x,151)
put('StairLeft',391,220);put('StairRight',549,220)
for x in list(range(354,415,8))+list(range(529,590,8)):put('Rail',x,184)
put('Angel',470,211,688,912);put('Altar',470,218,416,192)
for x in [448,492]:put('Lamp',x,219)
for x in [363,399,541,577]:
    put('Seal',x,181,96,144);put('Lamp',x+5,183);put('Planter',x,220)
put('Counter',359,220);put('Seal',581,220);put('Conduit',588,220)
for j in range(y0,y1):
    for i in range(x0,x1):
        if grid[j][i]==1:tile(i,j,2 if j>=183 and j<=220 else 0)
        elif grid[j][i]==2:im.alpha_composite(Image.open(A/'Platform.png'),((i-x0)*16,(j-y0)*16))
put('Acolyte',488,220)
# approximated soft light, to evaluate colors; runtime uses EffectDrawing textures.
glow=Image.new('RGBA',im.size);d=ImageDraw.Draw(glow)
cx=(470-x0)*16;cy=(213-y0)*16
d.ellipse((cx-155,cy-155,cx+155,cy+155),fill=(92,222,255,140))
d.rectangle((cx-19,50,cx+19,cy),fill=(180,245,255,175))
glow=glow.filter(ImageFilter.GaussianBlur(38));im=Image.alpha_composite(im,glow)
im=im.convert('RGB').resize((1984,672),Image.Resampling.LANCZOS)
out=ROOT/'preview';out.mkdir(exist_ok=True)
im.save(out/'sanctuary_nave_preview.png')
# Schematic of entire level, showing collision and paths.
m=Image.new('RGB',(960*2,340*2),(22,32,49));d=ImageDraw.Draw(m)
for y in range(90,273):
    for x in range(145,892):
        if grid[y][x]!=1:d.rectangle((x*2,y*2,x*2+1,y*2+1),fill=(97,160,193) if grid[y][x]==2 else (219,233,242))
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',20)
for n,(x,y,w,h) in rooms.items():
    label=n.replace('HighSanctum','Upper sanctum').replace('Nave','Main nave').replace('Entrance','Entrance / exit')
    d.text(((x+w/2)*2,(y+h/2)*2),label,fill=(24,45,65),font=font,anchor='mm')
for x,y in stations:d.ellipse((x*2-4,y*2-14,x*2+4,y*2-6),fill=(20,96,158),outline=(255,255,255))
for x,y,w,h in rects('UpperGates'):d.rectangle((x*2,y*2,(x+w)*2,(y+h)*2),fill=(245,191,90))
d.text((125,30),'azure sanctuary — geometry overview',fill=(233,243,250),font=font)
d.text((125,58),'blue dots: residents   /   gold: rank gates   /   blue lines: traversal platforms',fill=(152,200,226),font=font)
m.crop((100,0,1840,590)).save(out/'sanctuary_layout.png')
