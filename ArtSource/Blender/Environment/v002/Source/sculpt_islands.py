"""Distinct authored coastlines, constrained triangulation and island-specific relief."""
from pathlib import Path
from collections import Counter
import json,math,random
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

ROOT=Path(__file__).resolve().parents[1]
OLD=json.loads((ROOT.parent/'v001'/'Source'/'geometry.json').read_text(encoding='utf-8'))

# Coordinates are metres. Every coast is authored independently; no radial rings.
DESIGNS=[
 dict(code='S01',title='쌍둔덕 숲섬',kind='forest',form='두 숲 언덕 + 낮고 좁은 연결부',trees=80,anchor=(0,0),polys=[[( -40,-9),(-37,-20),(-25,-25),(-14,-21),(-8,-10),(0,-6),(9,-9),(13,-18),(24,-21),(34,-14),(39,-3),(33,9),(23,15),(12,12),(4,4),(-5,5),(-11,16),(-23,20),(-34,14),(-39,4)]]),
 dict(code='S02',title='세 기둥 암초섬',kind='rock',form='분리된 암주 3개 + 낮은 바위 선반',trees=0,anchor=(0,0),polys=[[(-25,-9),(-19,-15),(-7,-12),(-1,-3),(-5,8),(-15,13),(-25,5)],[ (4,-5),(12,-10),(21,-5),(23,5),(14,13),(6,7)],[(28,11),(34,8),(40,13),(38,20),(30,21),(26,16)]]),
 dict(code='S03',title='갈고리 모래톱',kind='gravel',form='꺾인 사주 + 자갈 끝단 + 분리된 작은 모래톱',trees=5,anchor=(-29,0),polys=[[(-45,-9),(-32,-12),(-19,-9),(-7,-4),(6,4),(20,9),(35,10),(43,5),(42,-2),(36,-6),(29,-4),(27,0),(18,1),(5,-4),(-9,-13),(-24,-19),(-38,-19),(-47,-14)],[(44,-15),(51,-14),(55,-9),(51,-5),(47,-7)]]),
 dict(code='S04',title='초승달 야영섬',kind='cove',form='깊은 열린 만 + 높은 서쪽 곶 + 낮은 동쪽 곶',trees=64,anchor=(-23,0),polys=[[(-35,-21),(-40,-10),(-40,5),(-30,24),(-12,32),(7,30),(26,21),(35,6),(34,-10),(26,-20),(19,-19),(24,-7),(23,3),(13,13),(0,18),(-15,13),(-23,3),(-23,-10),(-27,-21)]]),
 dict(code='I01',title='출발섬',kind='forest',form='길게 뻗은 해안 대지 + 북서쪽 숲 능선',trees=265,anchor=(15,-5),polys=[[(-68,-40),(-54,-63),(-25,-71),(13,-68),(37,-52),(50,-21),(45,7),(56,37),(41,73),(10,91),(-20,79),(-39,52),(-50,30),(-74,20),(-81,-7)]]),
 dict(code='I02',title='정비섬',kind='rock',form='항아리 모양 항만 + 두 암반 곶 + 안쪽 골짜기',trees=180,anchor=(-37,8),polys=[[(-73,-55),(-82,-23),(-77,14),(-62,47),(-29,63),(2,59),(26,42),(47,49),(69,26),(74,2),(61,-27),(39,-48),(27,-43),(39,-18),(33,4),(16,20),(-4,27),(-29,18),(-44,-2),(-45,-31),(-56,-50)]]),
 dict(code='I03',title='표류섬',kind='gravel',form='긴 꼬리가 휘는 사구섬 + 난파선 해안',trees=50,anchor=(-27,-14),polys=[[(-91,-13),(-72,-29),(-42,-34),(-12,-24),(15,-11),(48,0),(72,5),(84,15),(84,32),(73,41),(59,35),(70,26),(67,18),(42,17),(11,11),(-12,6),(-37,13),(-61,11),(-79,0)]]),
 dict(code='I04',title='등대섬',kind='rock',form='높은 절벽 탁상지 + 가는 남쪽 능선 + 독립 암주',trees=34,anchor=(-8,14),polys=[[(-42,-15),(-46,15),(-33,44),(-8,57),(16,42),(26,19),(19,-6),(12,-25),(18,-42),(7,-61),(-2,-76),(-13,-68),(-9,-47),(-23,-30)],[ (32,-37),(40,-41),(49,-33),(47,-22),(36,-20),(29,-28)]]),
 dict(code='I05',title='산호섬',kind='cove',form='넓은 석호를 감싸는 낮은 산호 사주 + 작은 위성 섬',trees=96,anchor=(-42,9),polys=[[(-75,-36),(-85,-5),(-79,32),(-54,60),(-20,74),(17,69),(45,55),(64,27),(76,6),(69,-18),(55,-24),(54,-3),(42,20),(18,38),(-10,43),(-34,31),(-49,10),(-51,-12),(-59,-31)],[(28,-46),(44,-48),(53,-39),(47,-29),(35,-30),(25,-37)]]),
 dict(code='I06',title='풍차섬',kind='forest',form='세 갈래 완만한 구릉 + 옛 경작지의 단차',trees=185,anchor=(4,5),polys=[[(-79,-37),(-58,-56),(-30,-51),(-17,-29),(6,-33),(21,-61),(47,-67),(69,-51),(73,-24),(52,-5),(45,13),(66,31),(56,59),(30,70),(8,58),(-4,34),(-29,28),(-51,39),(-73,23),(-86,-3)]]),
 dict(code='I07',title='채석섬',kind='rock',form='비대칭 각진 해안 + 깊은 계단식 채석 구덩이',trees=4,anchor=(37,-18),polys=[[(-73,-49),(-44,-65),(8,-65),(16,-54),(51,-52),(68,-24),(65,18),(47,21),(44,48),(4,58),(-9,46),(-52,49),(-65,15),(-78,11)]]),
 dict(code='I08',title='관측섬',kind='rock',form='두 봉우리와 높은 안부 + 톱니 모양 긴 암릉',trees=118,anchor=(-8,29),polys=[[(-30,-87),(-44,-62),(-38,-36),(-50,-17),(-43,5),(-57,26),(-42,43),(-36,72),(-14,90),(4,73),(23,77),(42,58),(34,37),(46,17),(32,-4),(39,-25),(23,-39),(24,-63),(7,-78),(-10,-71)]]),
 dict(code='I09',title='온실섬',kind='forest',form='습지 수로로 갈라진 넓은 저지대 + 북쪽 숲 언덕',trees=330,anchor=(-33,19),polys=[[(-83,-44),(-64,-68),(-41,-58),(-28,-76),(-4,-65),(10,-74),(35,-55),(60,-59),(80,-39),(84,-13),(67,3),(75,28),(56,59),(24,69),(-6,60),(-30,71),(-63,50),(-70,22),(-91,10),(-88,-17)]])
]

def inside(x,y,poly):
    hit=False
    for (ax,ay),(bx,by) in zip(poly,poly[1:]+poly[:1]):
        if (ay>y)!=(by>y) and x<(bx-ax)*(y-ay)/(by-ay)+ax:hit=not hit
    return hit

def segdist(x,y,a,b):
    dx=b[0]-a[0];dy=b[1]-a[1];t=max(0,min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy)))
    return math.hypot(x-a[0]-t*dx,y-a[1]-t*dy)

def coastdist(x,y,p):return min(segdist(x,y,a,b) for a,b in zip(p,p[1:]+p[:1]))
def g(x,y,cx,cy,sx,sy):return math.exp(-((x-cx)/sx)**2-((y-cy)/sy)**2)

def elevation(d,x,y,p):
    c=d['code'];edge=coastdist(x,y,p);noise=.45*math.sin(x*.19+y*.08)+.3*math.cos(y*.25-x*.12)
    if c=='S01':h=1.2+12*g(x,y,-25,1,15,16)+8*g(x,y,23,-2,12,14);taper=8
    elif c=='S02':
        h=(28 if x<0 else 19 if x<26 else 12)+noise*2;taper=1.7
        if x<-17 and y<-3:h=2.3+noise*.25
    elif c=='S03':h=.5+2.4*g(x,y,-34,-13,13,6)+noise*.15;taper=7
    elif c=='S04':h=4+15*g(x,y,-33,9,11,17)+6*g(x,y,4,26,22,10);taper=3 if x<-26 else 8
    elif c=='I01':
        h=6+28*g(x,y,-42,37,23,43)+11*g(x,y,-8,62,33,25)+noise;taper=12 if y<0 else 4
        if -46<y<42 and -1<x<30:h=5.3
    elif c=='I02':h=4+29*g(x,y,-64,7,19,47)+22*g(x,y,45,32,30,18)+noise;taper=3 if x<-51 or x>42 else 13
    elif c=='I03':h=.8+5*g(x,y,-46,-10,36,14)+2*g(x,y,0,0,30,10)+noise*.3;taper=11
    elif c=='I04':
        h=51 if y>0 else 15+30*max(0,min(1,(y+65)/65));h+=noise*2
        if x>27:h=21+noise
        if abs(x+8)<12 and abs(y-14)<12:h=51
        if y<-53:h=1.3+max(0,y+70)*.8
        taper=1.4
    elif c=='I05':h=1.3+3.5*g(x,y,-57,20,19,32)+2.8*g(x,y,24,54,26,14)+noise*.22;taper=13
    elif c=='I06':
        h=5+14*g(x,y,-39,-5,33,32)+18*g(x,y,28,40,35,24)+9*g(x,y,39,-42,27,18)+noise*.5;taper=9
        if abs(x)<24 and -18<y<20:h=9+math.floor((y+18)/10)*1.2
    elif c=='I07':
        q=max(abs((x+11)/1.1),abs((y-3)/.9));h=7+min(4,math.floor(q/10))*5
        h+=noise*.15;taper=2.8
        if 10<x<25 and y<-20:h=min(h,1+max(0,y+63)*.42)
    elif c=='I08':h=9+43*g(x,y,-12,36,23,33)+31*g(x,y,5,-40,22,26)+noise*1.8;taper=2.8
    else:
        h=3+18*g(x,y,-13,44,55,25)+noise*.65;taper=8
        creek=min(abs(x-(10+9*math.sin(y*.045))),abs(y-(-28+.24*x)))
        if y<20:h=min(h,-1+max(0,creek-2.2)*1.65)
    h=max(.15,h) if c!='I09' else h
    h=-.18+(h+.18)*min(1,edge/taper)
    ax,ay=d['anchor']
    if c not in ['I01','S01','S02','S03','S04'] and math.hypot(x-ax,y-ay)<8:
        # A small buildable platform is an intentional local design feature.
        base={'I02':10,'I03':4,'I04':51,'I05':3.7,'I06':11.4,'I07':27,'I08':49,'I09':13}[c]
        h=base
    return h

def color(d,x,y,z,slope,edge):
    c=d['code'];patch=math.sin(x*.12)+math.cos(y*.15)
    if c=='S02':return '#626F70' if z>15 else '#87908B'
    if c=='I07':return ['#84847C','#A09B89','#706E63'][int(z/5)%3]
    if c in ['I04','I08'] and (slope>.6 or edge<5 or z>35):return '#727C7B' if patch<0 else '#93988B'
    if slope>1.2 and c not in ['I03','S03','I05']:return '#7A8177'
    if c in ['S03','I03']:
        return '#999D8E' if y>0 and x>5 else '#E7CD92' if z<2.7 else '#A8B17A'
    if c=='I05':return '#F0D9A6' if z<2.3 else '#8DAD65'
    if c=='I09' and z<2.3:return '#7B9175'
    if z<1.4 or (edge<7 and y<5 and c not in ['I04','I08']):return '#DDC28B'
    if c=='I06' and abs(x)<27 and abs(y)<24:return '#B1AD74' if int((y+30)/10)%2 else '#929562'
    return '#667D4F' if patch<-.3 else '#819553' if patch<1 else '#72934F'

assets=[]
for d in DESIGNS:
    if d['code']=='S04':d['anchor']=(-32,4)
    if d['code']=='I02':d['anchor']=(-54,10)
    if d['code']=='I05':d['anchor']=(-63,5)
    seed=sum(map(ord,d['code']));rng=random.Random(seed);V=[];F=[]
    step=3.1 if d['code'].startswith('S') else 5.0
    for poly in d['polys']:
        if sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(poly,poly[1:]+poly[:1]))<0:poly.reverse()
        points=[]
        for a,b in zip(poly,poly[1:]+poly[:1]):
            n=max(1,math.ceil(math.dist(a,b)/step))
            points.extend((a[0]+(b[0]-a[0])*j/n,a[1]+(b[1]-a[1])*j/n) for j in range(n))
        boundary=list(range(len(points)))
        xmin,xmax=min(p[0] for p in poly),max(p[0] for p in poly);ymin,ymax=min(p[1] for p in poly),max(p[1] for p in poly)
        x=xmin+step*.5
        while x<xmax:
            y=ymin+step*.5
            while y<ymax:
                xx=x+rng.uniform(-.24,.24)*step;yy=y+rng.uniform(-.24,.24)*step
                if inside(xx,yy,poly) and coastdist(xx,yy,poly)>.7:points.append((xx,yy))
                y+=step
            x+=step
        vv,ee,ff,_,_,_=delaunay_2d_cdt([Vector(p) for p in points],[],[boundary],1,.0001,False)
        base=len(V);verts=[(p.x,p.y,elevation(d,p.x,p.y,poly)) for p in vv];V+=verts
        edges=Counter()
        for face in ff:
            assert len(face)==3
            pts=[Vector(verts[i]) for i in face];normal=(pts[1]-pts[0]).cross(pts[2]-pts[0]);slope=math.hypot(normal.x,normal.y)/max(.001,abs(normal.z))
            x,y,z=sum(p.x for p in pts)/3,sum(p.y for p in pts)/3,sum(p.z for p in pts)/3
            F.append(([base+i for i in face],color(d,x,y,z,slope,coastdist(x,y,poly))))
            for a,b in zip(face,face[1:]+face[:1]):edges[tuple(sorted((a,b)))]+=1
        bottom=len(V);V.extend((x,y,-7) for x,y,z in verts)
        for face in ff:F.append(([bottom+i for i in reversed(face)],'#626F6B'))
        for (a,b),n in edges.items():
            if n==1:F.append(([base+a,base+b,bottom+b,bottom+a],'#657671'))
    instances=[];adult=[];target=d['trees'];tries=0
    xmin,xmax=min(v[0] for v in V),max(v[0] for v in V);ymin,ymax=min(v[1] for v in V),max(v[1] for v in V)
    while len(adult)<target and tries<60000:
        tries+=1;x=rng.uniform(xmin,xmax);y=rng.uniform(ymin,ymax)
        poly=next((p for p in d['polys'] if inside(x,y,p)),None)
        if poly is None:continue
        edge=coastdist(x,y,poly);z=elevation(d,x,y,poly);c=d['code'];ax,ay=d['anchor']
        if edge<3 or z<1.1:continue
        slope=math.hypot(elevation(d,x+.5,y,poly)-elevation(d,x-.5,y,poly),elevation(d,x,y+.5,poly)-elevation(d,x,y-.5,poly))
        if slope>1.2:continue
        if c not in ['S01','S02','S03'] and math.hypot(x-ax,y-ay)<12:continue
        if c=='I01' and abs(x-15)<9 and -51<y<46:continue
        if c=='I06' and abs(x)<27 and abs(y)<24:continue
        if c in ['S03','I03'] and x>(-23 if c=='S03' else -17):continue
        if c=='I07' and x<30:continue
        if c=='I04' and (y>0 or x>20):continue
        if c=='I08' and z>34:continue
        spacing=3.5 if c.startswith('S') else 4.4
        if any((x-p['pos'][0])**2+(y-p['pos'][1])**2<spacing**2 for p in adult):continue
        family='W01' if edge<6 else 'P01' if z<5 and rng.random()<.52 else 'B02' if z>7 and rng.random()<.35 else 'B01'
        adult.append(dict(code=family,pos=(x,y,z),scale=rng.uniform(.9,1.23),rotation=rng.uniform(0,math.tau)))
    assert len(adult)>0 or target==0,(d['code'],len(adult),target)
    instances.extend(adult)
    for i,p in enumerate(adult[::2]):
        x,y,z=p['pos'];xx=x+1.1;yy=y+.8
        poly=next((p for p in d['polys'] if inside(xx,yy,p)),None)
        if poly:instances.append(dict(code='U02' if i%4==0 else 'U01',pos=(xx,yy,elevation(d,xx,yy,poly)),scale=rng.uniform(.75,1.2),rotation=rng.uniform(0,math.tau)))
    old=next(a for a in OLD['islands'] if a['code']==d['code'])
    asset={**old,**d,'vertices':V,'faces':F,'instances':instances,'rx':max(abs(xmin),abs(xmax)),'ry':max(abs(ymin),abs(ymax)),'mature_trees_actual':len(adult),'tree_mix':dict(Counter(p['code'] for p in adult)),'terrain_generation':'Authored polygon coastlines / constrained Delaunay / separate elevation field per island'}
    assets.append(asset);print('SCULPTED',d['code'],len(V),len(F),'trees',len(adult),flush=True)
(ROOT/'Source'/'geometry.json').write_text(json.dumps({'blueprint':'v004 vegetation / v002 revised island forms','unit':'metre','plants':OLD['plants'],'islands':assets},ensure_ascii=False),encoding='utf-8')
print('SCULPT_COMPLETE',len(assets),flush=True)
