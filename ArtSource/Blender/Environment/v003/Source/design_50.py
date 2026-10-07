"""50 authored island designs, plus the four approved v002 islets."""
from pathlib import Path
from collections import Counter
import math,json,random,hashlib
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

ROOT=Path(__file__).resolve().parents[1]
PREVIOUS=json.loads((ROOT.parent/'v002/Source/geometry.json').read_text(encoding='utf-8'))
DESIGNS=[]

def oval(cx,cy,rx,ry,n=11,phase=0):
    return [(cx+rx*math.cos(a)*(1+.10*math.sin(3*a+phase)),cy+ry*math.sin(a)*(1+.07*math.cos(5*a+phase))) for a in [i*math.tau/n for i in range(n)]]

def ribbon(points,widths):
    left=[];right=[]
    for i,(x,y) in enumerate(points):
        a=points[max(0,i-1)];b=points[min(len(points)-1,i+1)];dx,dy=b[0]-a[0],b[1]-a[1];length=math.hypot(dx,dy)
        nx,ny=-dy/length,dx/length
        left.append((x+nx*widths[i],y+ny*widths[i]));right.append((x-nx*widths[i],y-ny*widths[i]))
    return left+right[::-1]

def arc(cx,cy,rx,ry,a0,a1,width,seed):
    rng=random.Random(seed);N=23;outer=[];inner=[]
    for i in range(N):
        t=i/(N-1);a=math.radians(a0+(a1-a0)*t);wave=1+.06*math.sin(5*a+seed)
        thick=width*(.55+.45*math.sin(math.pi*t))
        outer.append((cx+rx*wave*math.cos(a),cy+ry*wave*math.sin(a)))
        inner.append((cx+(rx-thick)*wave*math.cos(a),cy+(ry-thick)*wave*math.sin(a)))
    return outer+inner[::-1]

def add(family,names,shapes,targets,mode='gentle'):
    for j,(name,polys,target) in enumerate(zip(names,shapes,targets)):
        code=f'S{len(DESIGNS)+5:02d}'
        DESIGNS.append(dict(code=code,title=name,family=family,variant=j,polys=polys,trees_target=target,mode=mode,small=True,kind=family,seed=1109+len(DESIGNS)*137))

add('forest',['세곶 숲섬','긴등 숲섬','부채 숲섬','한쪽턱 숲섬','별잎 숲섬'],[
 [[(-34,-23),(-12,-17),(-4,-30),(12,-34),(18,-14),(35,-11),(39,3),(21,10),(16,30),(2,35),(-7,13),(-30,18),(-40,5)]],
 [[(-49,-8),(-36,-19),(-19,-13),(-4,-20),(8,-9),(36,-11),(49,1),(31,9),(15,6),(1,18),(-15,10),(-34,15),(-45,6)]],
 [[(-36,-27),(-12,-30),(7,-22),(29,-12),(39,3),(33,24),(15,33),(-7,29),(-25,17),(-33,2)]],
 [[(-38,-21),(-15,-25),(-1,-17),(20,-20),(34,-10),(26,5),(35,22),(12,29),(-7,15),(-26,19),(-40,7)]],
 [[(-31,-5),(-39,-21),(-23,-28),(-9,-15),(5,-35),(18,-26),(14,-6),(37,-6),(40,10),(18,15),(10,34),(-3,28),(-11,11),(-33,15)]]
],[68,60,74,63,56])

add('sandbar',['굽이 사주','새부리 모래섬','쌍꼬리 모래섬','세마디 자갈톱','사선 표류섬'],[
 [ribbon([(-45,-12),(-28,0),(-9,-3),(9,9),(27,8),(43,21)],[3,8,5,7,3,2])],
 [[(-36,-16),(-18,-24),(0,-18),(22,-7),(43,15),(39,21),(18,5),(2,0),(-3,11),(-20,10),(-37,-2)]],
 [[(-34,-13),(-15,-21),(4,-19),(17,-35),(23,-32),(14,-11),(32,6),(30,12),(8,0),(-7,7),(-26,5)]],
 [ribbon([(-44,3),(-25,-2),(-8,1),(8,-12),(23,-9),(41,-18)],[5,10,2.5,8,2.5,6])],
 [[(-47,-28),(-29,-23),(-7,-10),(8,-10),(14,1),(30,13),(43,29),(37,32),(17,15),(0,5),(-16,-4),(-32,-8),(-47,-19)]]
],[4,7,6,5,3],'dune')

add('cliff',['칼날 암벽섬','두 단 절벽섬','방패 바위섬','톱니 능선섬','경사 암반섬'],[
 [[(-42,-12),(-22,-17),(-5,-9),(20,-6),(42,5),(29,13),(5,7),(-12,13),(-35,2)]],
 [[(-30,-27),(-4,-29),(4,-15),(25,-17),(31,2),(18,7),(24,27),(5,31),(-9,14),(-29,17),(-37,-5)]],
 [[(-31,-12),(-28,-30),(-6,-36),(19,-20),(36,-1),(26,20),(5,31),(-19,24),(-36,6)]],
 [[(-34,-21),(-17,-30),(-4,-16),(9,-31),(22,-20),(17,-4),(36,7),(27,22),(11,9),(0,29),(-15,19),(-12,4),(-31,4)]],
 [[(-42,-23),(-16,-29),(11,-19),(34,-8),(41,8),(24,23),(0,22),(-19,6),(-38,4)]]
],[0,4,0,2,6],'cliff')

add('lagoon',['넓은 활 석호섬','좁은 입구 만섬','낫 모양 산호섬','엇갈린 석호섬','곁섬이 있는 만섬'],[
 [arc(0,0,41,30,-20,208,14,20)],
 [arc(0,0,34,36,-56,253,12,21)],
 [arc(-4,2,46,28,-35,185,11,22)],
 [arc(-5,5,37,29,-5,196,12,23),oval(20,-23,16,6,9,.3)],
 [arc(0,1,37,35,-38,232,16,24),oval(-4,-26,7,5,9,1.2)]
],[38,45,22,34,48],'lagoon')

add('linked',['세 언덕 연결섬','굽은 목 숲섬','가느다란 허리섬','계단목 연결섬','길쭉한 구슬섬'],[
 [ribbon([(-42,-8),(-28,-6),(-16,-2),(0,1),(15,5),(27,12),(40,15)],[6,15,3.2,12,3,14,5])],
 [ribbon([(-34,20),(-20,19),(-7,9),(0,-5),(16,-14),(32,-10)],[8,15,3,3.5,15,7])],
 [[(-43,-14),(-27,-25),(-9,-19),(-4,-3),(5,-2),(13,-20),(29,-23),(43,-7),(33,16),(17,21),(6,5),(-5,4),(-17,21),(-35,15)]],
 [ribbon([(-35,-25),(-24,-18),(-23,-4),(-4,-2),(2,14),(20,13),(34,24)],[9,13,3,4,3,14,7])],
 [ribbon([(-51,0),(-36,0),(-23,3),(-8,6),(8,4),(22,-3),(38,-6),(49,-2)],[4,11,2.5,10,2.5,9,2,6])]
],[75,63,68,65,60],'linked')

stack_layouts=[
 [(-20,0,13,17),(17,4,9,12)],
 [(-28,-10,11,10),(0,10,14,12),(28,-11,9,14)],
 [(-29,17,9,12),(-5,2,12,13),(21,-12,10,10),(39,-25,5,7)],
 [(-24,-17,8,10),(-25,10,10,9),(1,23,12,10),(27,12,8,11),(25,-16,11,8)],
 [(-37,-15,6,9),(-25,9,8,8),(-6,-13,9,11),(2,20,7,10),(21,3,11,12),(37,21,6,7),(39,-18,5,6)]
]
add('stacks',['쌍봉 암초','삼각 암주 군도','사선 네 암주','다섯 봉우리 암초','일곱 바위 군도'],[[oval(*p,9,j*.7) for j,p in enumerate(row)] for row in stack_layouts],[0]*5,'stacks')

add('wetland',['갈라진 물길섬','세갈래 습지섬','굽이 수로섬','횡단 물길섬','물길 삼각주섬'],[
 [[(-36,-26),(-15,-33),(2,-26),(23,-30),(40,-13),(33,9),(19,26),(-5,30),(-29,17),(-40,-4)]],
 [[(-37,-20),(-24,-34),(-5,-27),(12,-35),(34,-23),(40,-3),(29,13),(35,27),(12,33),(-3,21),(-27,24),(-40,3)]],
 [[(-44,-17),(-21,-24),(-5,-14),(19,-25),(39,-9),(44,11),(18,26),(-3,18),(-26,26),(-44,9)]],
 [[(-37,-25),(-18,-32),(1,-22),(25,-27),(43,-3),(33,20),(13,32),(-4,25),(-25,33),(-40,13)]],
 [[(-34,-28),(-19,-39),(-6,-29),(8,-42),(20,-28),(39,-25),(28,-7),(39,11),(21,30),(1,24),(-19,29),(-38,11),(-30,-6)]]
],[65,74,68,76,60],'wetland')

add('tidal',['낮은 세 여울','길쭉한 돌판 여울','부서진 산호 띠','발자국 자갈 군도','낮은 고리 여울'],[
 [[(-37,-9),(-22,-17),(-6,-9),(-3,6),(-19,14),(-36,6)],oval(17,-8,11,7),oval(32,14,8,5)],
 [[(-47,-12),(-30,-20),(-6,-13),(23,-15),(43,-3),(46,9),(21,14),(-1,8),(-27,13),(-44,4)]],
 [arc(-5,0,39,26,-9,104,8,3),arc(-5,0,39,26,124,246,10,2),oval(25,-24,9,4)],
 [oval(-34,-17,12,7),oval(-11,-7,8,5),oval(5,11,12,6),oval(29,19,10,7)],
 [arc(0,0,34,27,5,288,9,61),oval(13,-22,9,4)]
],[0,1,0,0,2],'tidal')

add('inlet',['세 손가락 만섬','쌍갈래 협만섬','깊은 쐐기 만섬','지그재그 곶섬','게발 해안섬'],[
 [[(-40,-25),(-27,-31),(-16,-8),(-14,15),(-5,17),(-2,-25),(9,-30),(14,13),(23,15),(29,-16),(39,-21),(43,3),(32,30),(1,38),(-29,29)]],
 [[(-39,-27),(-22,-30),(-16,3),(-5,17),(5,17),(18,-22),(32,-27),(40,-9),(30,24),(8,37),(-18,28),(-35,10)]],
 [[(-38,-30),(-25,-33),(-15,-9),(-7,19),(3,12),(20,-30),(34,-24),(43,6),(25,34),(-5,38),(-29,23),(-41,0)]],
 [[(-41,-20),(-25,-29),(-9,-12),(3,-19),(16,-9),(33,-19),(41,-5),(24,6),(32,20),(18,31),(1,15),(-12,27),(-25,11),(-40,9)]],
 [[(-40,-16),(-29,-31),(-15,-18),(-8,1),(4,2),(11,-22),(25,-34),(39,-22),(33,-9),(23,-12),(19,9),(30,20),(16,34),(-3,29),(-23,33),(-36,19),(-26,7),(-29,-8)]]
],[46,51,54,48,57],'inlet')

add('peaks',['작은 분화구섬','안부 두 봉우리섬','세 능선 봉우리섬','한쪽 절벽 산섬','무너진 분화구섬'],[
 [[(-33,-21),(-15,-35),(6,-32),(30,-21),(40,0),(29,25),(4,36),(-22,27),(-39,6)]],
 [[(-43,-13),(-31,-26),(-8,-23),(0,-9),(16,-19),(36,-14),(43,4),(27,24),(5,19),(-5,6),(-20,22),(-39,12)]],
 [[(-43,-24),(-20,-32),(-7,-14),(9,-24),(29,-31),(40,-13),(21,8),(14,31),(-3,39),(-14,19),(-32,15)]],
 [[(-34,-27),(-5,-36),(17,-23),(38,-10),(32,14),(14,35),(-7,28),(-20,10),(-40,4)]],
 [arc(0,0,36,32,-20,248,19,44)]
],[8,29,32,19,12],'peaks')

assert len(DESIGNS)==50

def inside(x,y,poly):
    hit=False
    for (ax,ay),(bx,by) in zip(poly,poly[1:]+poly[:1]):
        if (ay>y)!=(by>y) and x<(bx-ax)*(y-ay)/(by-ay)+ax:hit=not hit
    return hit
def segdist(x,y,a,b):
    dx=b[0]-a[0];dy=b[1]-a[1];t=max(0,min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy)))
    return math.hypot(x-a[0]-t*dx,y-a[1]-t*dy)
def dist(x,y,p):return min(segdist(x,y,a,b) for a,b in zip(p,p[1:]+p[:1]))
def g(x,y,a,b,s,t):return math.exp(-((x-a)/s)**2-((y-b)/t)**2)

def height(d,x,y,p,part):
    j=d['variant'];mode=d['mode'];edge=dist(x,y,p);noise=.25*math.sin(x*.29+j)+.22*math.cos(y*.22-x*.1)
    if mode=='gentle':
        peaks=[(-17,6,11),(10,1,13),(4,18,10),(-20,0,16),(9,4,9)]
        px,py,h=peaks[j];z=2+h*g(x,y,px,py,17+j*2,14+j)+5*g(x,y,-px,-py,13,17)+noise;taper=8
    elif mode=='dune':z=.9+(2.2+j*.35)*g(x,y,-25,-8,19,12)+noise*.3;taper=6
    elif mode=='cliff':
        if j==0:z=7+20*g(x,y,2,0,45,10)
        elif j==1:z=9 if x>1 else 23
        elif j==2:z=25+noise
        elif j==3:z=10+18*g(x,y,-8,8,25,18)+noise*2
        else:z=3+max(0,min(1,(x+36)/72))*23
        taper=1.6 if j<3 else 3.0
        if x<-24 and y<-5:z=min(z,2.4)
    elif mode=='lagoon':z=1.5+(3+j)*g(x,y,-19,16,19,19)+noise*.4;taper=6
    elif mode=='linked':
        z=1.2+9*g(x,y,-27,-4,13,19)+7*g(x,y,23,9,13,17)+4*g(x,y,0,0,12,12)+noise;taper=6
    elif mode=='stacks':z=9+((part*11+j*7)%22)+noise*2;taper=1.4
    elif mode=='wetland':
        z=2.7+6*g(x,y,-17,19,22,14)+noise*.6;taper=7
        creek=[abs(x-4-6*math.sin(y*.11)),min(abs(x*.7+y*.6+5),abs(x*.5-y*.8-4)),abs(y-8*math.sin(x*.105)),abs(y+4),min(abs(y-.6*x+12),abs(y+.7*x+10))][j]
        if y<19:z=min(z,-.8+max(0,creek-1.2)*1.8)
    elif mode=='tidal':z=.5+.25*j+.4*math.sin(x*.055+part)+noise*.12;taper=4
    elif mode=='inlet':z=2.7+13*g(x,y,-19,22,15,19)+6*g(x,y,21,16,17,19)+noise;taper=4 if x<-20 else 7
    else:
        if j==0:
            r=math.hypot(x,y);z=4+21*math.exp(-((r-18)/9)**2)
        elif j==1:z=3+27*g(x,y,-25,-2,13,19)+20*g(x,y,23,3,15,16)
        elif j==2:z=4+28*g(x,y,-7,9,19,19)+10*g(x,y,20,-16,18,15)
        elif j==3:z=3+32*g(x,y,18,12,26,31)
        else:z=5+19*g(x,y,-17,12,18,27)+10*g(x,y,10,22,21,14)
        taper=3;z+=noise
    return -.18+(z+.18)*min(1,edge/taper)

def material(d,x,y,z,slope):
    mode=d['mode'];n=math.sin(x*.14)+math.cos(y*.13)
    if mode in ['cliff','stacks']:return '#697779' if n<0 else '#889189'
    if mode=='peaks' and (z>16 or slope>.9):return '#797D73' if n<0 else '#969487'
    if mode=='tidal':return '#969F94' if d['variant'] in [0,1,3] else '#DED0A5'
    if mode=='dune':return '#A8AA95' if x>12 else '#E5C991' if z<1.7 else '#A6B173'
    if mode=='wetland' and z<1.7:return '#869A76'
    if slope>1.2:return '#7A8278'
    if z<1.5:return '#E1C68B'
    if mode=='lagoon' and z<2.5:return '#EAD4A1'
    return '#6A8451' if n<-.4 else '#809356' if n<1 else '#719452'

def make_mesh(d):
    rng=random.Random(d['seed']);V=[];F=[]
    for part,p in enumerate(d['polys']):
        if sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(p,p[1:]+p[:1]))<0:p.reverse()
        pts=[];step=2.8
        for a,b in zip(p,p[1:]+p[:1]):
            n=max(1,math.ceil(math.dist(a,b)/step));pts.extend((a[0]+(b[0]-a[0])*k/n,a[1]+(b[1]-a[1])*k/n) for k in range(n))
        boundary=list(range(len(pts)));xmin,xmax=min(q[0] for q in p),max(q[0] for q in p);ymin,ymax=min(q[1] for q in p),max(q[1] for q in p)
        x=xmin+step*.5
        while x<xmax:
            y=ymin+step*.5
            while y<ymax:
                xx=x+rng.uniform(-.22,.22)*step;yy=y+rng.uniform(-.22,.22)*step
                if inside(xx,yy,p) and dist(xx,yy,p)>.65:pts.append((xx,yy))
                y+=step
            x+=step
        vv,ee,ff,_,_,_=delaunay_2d_cdt([Vector(q) for q in pts],[],[boundary],1,.0001,False)
        verts=[(q.x,q.y,height(d,q.x,q.y,p,part)) for q in vv];base=len(V);V+=verts;edges=Counter()
        for f in ff:
            assert len(f)==3
            a,b,c=[Vector(verts[i]) for i in f];normal=(b-a).cross(c-a);slope=math.hypot(normal.x,normal.y)/max(.001,abs(normal.z));cent=(a+b+c)/3
            F.append(([base+i for i in f],material(d,cent.x,cent.y,cent.z,slope)))
            for aa,bb in zip(f,f[1:]+f[:1]):edges[tuple(sorted((aa,bb)))]+=1
        bottom=len(V);V.extend((x,y,-5) for x,y,z in verts)
        for f in ff:F.append(([bottom+i for i in reversed(f)],'#65736C'))
        for (a,b),n in edges.items():
            if n==1:F.append(([base+a,base+b,bottom+b,bottom+a],'#687870'))
    d['vertices']=V;d['faces']=F;d['rx']=max(abs(q[0]) for q in V);d['ry']=max(abs(q[1]) for q in V)

def populate(d):
    rng=random.Random(d['seed']+991);adult=[];target=d['trees_target'];V=d['vertices']
    xmin,xmax=min(v[0] for v in V),max(v[0] for v in V);ymin,ymax=min(v[1] for v in V),max(v[1] for v in V)
    for attempt in range(24000):
        if len(adult)>=target:break
        x=rng.uniform(xmin,xmax);y=rng.uniform(ymin,ymax);pair=next(((i,p) for i,p in enumerate(d['polys']) if inside(x,y,p)),None)
        if pair is None:continue
        i,p=pair;edge=dist(x,y,p);z=height(d,x,y,p,i)
        if edge<2.2 or z<1.05:continue
        slope=math.hypot(height(d,x+.5,y,p,i)-height(d,x-.5,y,p,i),height(d,x,y+.5,p,i)-height(d,x,y-.5,p,i))
        if slope>1.2:continue
        if d['mode']=='dune' and x>-12:continue
        if d['mode'] in ['cliff','peaks'] and z>18:continue
        if any((x-a['pos'][0])**2+(y-a['pos'][1])**2<3.5**2 for a in adult):continue
        family='W01' if edge<5 else 'P01' if z<4 and rng.random()<.45 else 'B02' if z>7 and rng.random()<.35 else 'B01'
        adult.append(dict(code=family,pos=(x,y,z),scale=rng.uniform(.8,1.15),rotation=rng.uniform(0,math.tau)))
    instances=adult.copy()
    for j,a in enumerate(adult[::2]):
        x,y,z=a['pos'];xx=x+1.1;yy=y+.7;pair=next(((i,p) for i,p in enumerate(d['polys']) if inside(xx,yy,p)),None)
        if pair:
            i,p=pair;zz=height(d,xx,yy,p,i)
            if zz>1:instances.append(dict(code='U02' if j%4==0 else 'U01',pos=(xx,yy,zz),scale=rng.uniform(.75,1.05),rotation=rng.uniform(0,math.tau)))
    d['instances']=instances;d['mature_trees_actual']=len(adult);d['tree_mix']=dict(Counter(p['code'] for p in adult));d['anchor']=(0,0)
    # Small soil pockets justify the few trees on otherwise rocky or tidal ground.
    if d['mode'] in ['cliff','tidal'] and adult:
        for fi,f in enumerate(d['faces']):
            ix,col=f
            if len(ix)!=3:continue
            a,b,c=[Vector(d['vertices'][k]) for k in ix];cent=(a+b+c)/3;normal=(b-a).cross(c-a)
            if cent.z>1 and math.hypot(normal.x,normal.y)<abs(normal.z)*1.2 and any((cent.x-p['pos'][0])**2+(cent.y-p['pos'][1])**2<4.5**2 for p in adult):d['faces'][fi]=(ix,'#899467')
    d['form']=d['title'];d['source']='new v003 design'

assets=[]
for old in PREVIOUS['islands']:
    if old['code'].startswith('S'):
        old['family']='approved';old['source']='approved v002 geometry preserved';assets.append(old)
for d in DESIGNS:
    make_mesh(d);populate(d);assets.append(d)
    print('DESIGNED',d['code'],d['family'],len(d['polys']),'land pieces',d['mature_trees_actual'],'trees',flush=True)
assert len(assets)==54 and len(set(a['code'] for a in assets))==54
signatures=[hashlib.sha256(json.dumps(a['polys'],sort_keys=True).encode()).hexdigest() for a in assets]
assert len(set(signatures))==54
data={'version':'v003','scope':'54 small islands only; large islands remain approved v002','plants':PREVIOUS['plants'],'islands':assets}
(ROOT/'Source'/'geometry.json').write_text(json.dumps(data,ensure_ascii=False),encoding='utf-8')
print('DESIGN_COMPLETE',len(assets),flush=True)
