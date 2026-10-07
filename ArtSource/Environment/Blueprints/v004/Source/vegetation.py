from drawing_base import *
import math

VEG={
 'P01':dict(name='해안 야자수',role='열린 해안과 모래턱',color='#306E3B',crown=(0,0,3.5),notes=['가는 단일 줄기 + 7방향 긴 잎','해안의 강조 수형 / 숲 전체를 야자로 채우지 않음','이전 야자 3변형은 이 계열 안의 변형으로 취급']),
 'B01':dict(name='둥근 활엽수',role='흙이 있는 저지대·숲 가장자리',color='#577C47',crown=(0,0,3.6),notes=['낮게 갈라지는 굵은 가지 + 여러 잎 덩어리','둥글고 넓은 수관 / 군락의 주된 볼륨','어린나무 U02와 함께 높이 층을 구성']),
 'B02':dict(name='키 큰 숲 활엽수',role='섬 안쪽의 깊은 흙 지대',color='#365E46',crown=(0,0,3.7),notes=['굵은 주간과 넓은 밑동 / 위쪽에서 가지 분기','높이가 다른 수관 덩어리 / 숲 상층 형성','B01과 줄기 구조·분기 높이·수관 윤곽을 구분']),
 'W01':dict(name='바람에 휜 해안수',role='흙이 남은 바람받이 곶',color='#7A874C',crown=(2.1,0,3.2),notes=['한쪽으로 기운 줄기 + 옆으로 뻗은 굵은 가지','낮고 비대칭인 활엽 수관 / 노출 해안의 형태','순수 암반이나 물에 잠기는 여울에는 배치하지 않음']),
 'U01':dict(name='낮은 관목 군락',role='나무 아래·숲과 빈터 경계',color='#496C3E',crown=(0,0,1.5),notes=['여러 줄기 + 낮은 잎 덩어리 3개','큰 나무 아래를 채우는 하층 식생','큰 나무 수에 포함하지 않음']),
 'U02':dict(name='활엽수 어린나무',role='숲 틈·빈터 주변',color='#729250',crown=(0,0,1.5),notes=['B01의 어린 성장 단계 / 별도 수종이 아님','가는 줄기와 작은 수관 / 큰 나무와 크기 대비','큰 나무 수에 포함하지 않음'])}

def add_tube(v,f,path,radii,col):
    n=7;start=len(v)
    for (x,y,z),r in zip(path,radii):
        for j in range(n):
            a=j*math.tau/n;v.append((x+r*math.cos(a),y+r*math.sin(a),z))
    for ring in range(len(path)-1):
        for j in range(n):
            a=start+ring*n+j;b=start+ring*n+(j+1)%n
            f.append(([a,b,b+n,a+n],col if j%2 else '#936642'))
    f.append(([start+j for j in range(n-1,-1,-1)],col))
    top=start+(len(path)-1)*n;f.append(([top+j for j in range(n)],col))

def shade(col,m):
    rgb=[int(col[i:i+2],16) for i in [1,3,5]]
    return '#'+''.join(f'{max(0,min(255,int(t*m))):02X}' for t in rgb)

def add_crown(v,f,center,radii,col,phase=0):
    x,y,z=center;rx,ry,rz=radii;n=9;start=len(v)
    v.append((x,y,z-rz))
    for lat in [-.65,0,.68]:
        rad=math.sqrt(1-lat*lat)
        for j in range(n):
            a=j*math.tau/n+phase;warp=1+.055*math.sin(j*2.4+phase)
            v.append((x+rx*rad*math.cos(a)*warp,y+ry*rad*math.sin(a)*warp,z+rz*lat))
    top=len(v);v.append((x+.05*rx,y-.08*ry,z+rz))
    for j in range(n):
        nxt=(j+1)%n
        f.append(([start,start+1+nxt,start+1+j],shade(col,.78)))
        for ring in range(2):
            a=start+1+ring*n+j;b=start+1+ring*n+nxt
            f.append(([a,b,b+n,a+n],shade(col,.87+.10*ring+.05*math.cos(j))))
        f.append(([start+1+2*n+j,start+1+2*n+nxt,top],shade(col,1.09)))

def make_plant(code):
    if code=='P01':
        v,f,_,_=tree('T01');return v,f
    v=[];f=[];col=VEG[code]['color'];bark='#765337'
    if code=='B01':
        add_tube(v,f,[(0,0,0),(.10,0,1.8),(-.12,0,3.35)],[.32,.24,.16],bark)
        tips=[(-1.55,.15,4.0),(1.5,.5,4.1),(.1,1.7,4.25),(.2,-1.45,4.0)]
        for tip in tips:add_tube(v,f,[(.08,0,2.1),tip],[.17,.06],bark)
        for i,tip in enumerate(tips):add_crown(v,f,(tip[0],tip[1],tip[2]+.6),(1.8,1.65,1.45),col,i*.8)
        add_crown(v,f,(0,0,5.05),(2.15,1.95,1.55),col,.5)
    elif code=='B02':
        add_tube(v,f,[(0,0,0),(-.10,0,3),(.12,.05,6.9)],[.48,.30,.18],bark)
        for a in [0,1.8,3.2,4.7]:
            f.append(([len(v),len(v)+1,len(v)+2],bark));v.extend([(math.cos(a)*1.0,math.sin(a)*1.0,0),(math.cos(a+.2)*.36,math.sin(a+.2)*.36,0),(0,0,1.25)])
        for tip in [(-1.6,.2,7.5),(1.3,.5,7.9),(.1,-.9,8.8)]:add_tube(v,f,[(.1,0,5.8),tip],[.19,.065],bark)
        for i,(pt,rad) in enumerate([((-1.45,.3,7.8),(2.0,1.6,1.5)),((1.4,.6,8.2),(2.1,1.8,1.65)),((0,-.8,9.05),(1.8,1.65,1.6))]):add_crown(v,f,pt,rad,col,i*.7)
    elif code=='W01':
        add_tube(v,f,[(0,0,0),(.6,.1,1.5),(1.4,.15,2.8),(2.2,0,3.35)],[.30,.25,.19,.12],bark)
        for tip in [(.45,-.2,3.7),(3.8,.1,3.9),(2.5,1.3,3.9)]:add_tube(v,f,[(1.15,.1,2.6),tip],[.16,.05],bark)
        for i,(pt,rad) in enumerate([((.6,-.25,3.95),(1.75,1.35,.9)),((2.2,.3,4.25),(2.0,1.65,1.0)),((3.7,.1,4.1),(1.7,1.4,.85))]):add_crown(v,f,pt,rad,col,i*.8)
    elif code=='U01':
        for i,(x,y) in enumerate([(-.55,0),(.45,.3),(0,-.45)]):
            add_tube(v,f,[(x,y,0),(x+.1,y,.65)],[.06,.03],bark)
            add_crown(v,f,(x,y,.75+i*.10),(.85,.7,.65),col,i)
    else:
        bv,bf=make_plant('B01');v=[(x*.40,y*.40,z*.42) for x,y,z in bv];f=[(ix,col if cc.startswith('#5') else cc) for ix,cc in bf]
    return v,f

for code,d in VEG.items():
    d['mesh']=make_plant(code)
    v,f=d['mesh'];d['bounds']={view:(min(project(p,view)[0] for p in v),max(project(p,view)[0] for p in v),min(project(p,view)[1] for p in v),max(project(p,view)[1] for p in v)) for view in ['front','side','top','iso']}
    d['height']=max(z for x,y,z in v);d['width']=max(x for x,y,z in v)-min(x for x,y,z in v)

def instance(s,code,pos,sc,rot,view,cx,cy,k,detail=False):
    v,f=VEG[code]['mesh'];x,y,z=pos;co,si=math.cos(rot),math.sin(rot)
    vv=[(x+sc*(a*co-b*si),y+sc*(a*si+b*co),z+sc*c) for a,b,c in v]
    pp=[]
    for ix,col in f:
        pts=[vv[i] for i in ix]
        depth=sum(p[2] for p in pts)/len(pts) if view=='top' else (sum(p[1] for p in pts)/len(pts) if view=='front' else (-sum(p[0] for p in pts)/len(pts) if view=='side' else sum(p[0]+p[1]+p[2] for p in pts)/len(pts)))
        pp.append((depth,pts,col))
    for _,pts,col in sorted(pp,key=lambda p:p[0]):
        s.poly([(cx+project(p,view)[0]*k,cy+project(p,view)[1]*k) for p in pts],col,INK if detail else col,.25 if detail else .12)

def orthographic(s,code,view,cx,cy,ratio):
    lo,hi,up,down=VEG[code]['bounds'][view];k=2834.645669/ratio;cx-=(lo+hi)*k/2
    instance(s,code,(0,0,0),1,0,view,cx,cy,k,True)
    s.dimh(cx+lo*k,cx+hi*k,cy+down*k+23,f'{hi-lo:.2f} m',cy+down*k)
    if view!='top':s.dimv(cy+up*k,cy,cx+hi*k+18,f'{-up:.2f} m')

def species_sheets():
    s=Sheet('VEG-CATALOG','나무 4계열 + 하층 식생 2종','게임용 수형 디자인 / 줄기·분기·수관을 다르게 구성 / 아래 6종은 같은 축척 1:190으로 비교')
    for code,(x,y) in zip(VEG,[(48,138),(419,138),(790,138),(48,442),(419,442),(790,442)]):
        d=VEG[code];s.panel(x,y,351,286,code+' / '+d['name'])
        instance(s,code,(0,0,0),1,0,'iso',x+166,y+210,2834.645669/190,True)
        s.text(x+16,y+244,f"높이 {d['height']:.2f} m / 폭 {d['width']:.2f} m",10,KRB=True)
        s.text(x+16,y+269,d['role'],9.5)
    s.save()
    for code in ['P01','B01','B02','W01']:
        d=VEG[code];s=Sheet('VEG-'+code,code+' / '+d['name'],d['role']+' / 정면·측면 1:90 / 평면 1:110 / 치수는 제안 모델 기준')
        s.panel(48,138,360,466,'정면 / X-Z / 1:90');orthographic(s,code,'front',224,541,90)
        s.panel(426,138,360,466,'측면 / Y-Z / 1:90');orthographic(s,code,'side',598,541,90)
        s.panel(804,138,336,293,'평면 / X-Y / 1:110');orthographic(s,code,'top',972,280,110)
        s.panel(804,448,336,156,'형태를 구분하는 기준')
        # Each note is intentionally short enough to fit the annotation column.
        note={
          'P01':['가는 단일 줄기','7방향으로 길게 뻗는 잎','해안에서만 강조하는 수형'],
          'B01':['낮은 위치에서 4갈래 분기','둥근 잎 덩어리 5개가 겹침','넓은 수관 / 짧게 드러난 줄기'],
          'B02':['굵은 주간과 넓은 밑동','높은 곳에서 가지 분기','위로 이어지는 수관 3덩어리'],
          'W01':['한쪽으로 기운 줄기와 가지','낮고 넓은 비대칭 수관','흙이 남은 바람받이 해안']}[code]
        s.lines(824,489,note,11,30)
        s.panel(48,622,1092,114,'모델링 메모')
        s.lines(68,661,d['notes'],11,24)
        s.save()
    s=Sheet('VEG-UNDERSTORY','U01 · U02 / 숲의 아래층','관목과 어린나무를 큰 나무 아래와 숲 틈에 배치 / U02는 B01의 어린 단계 / 교목 수에 포함하지 않음')
    for code,x in [('U01',48),('U02',604)]:
        d=VEG[code];s.panel(x,138,536,598,code+' / '+d['name'])
        s.text(x+20,193,'정면 / 1:45',11);orthographic(s,code,'front',x+248,407,45)
        s.text(x+20,459,'평면 / 1:60',11);orthographic(s,code,'top',x+128,565,60)
        s.lines(x+264,513,[f"높이 {d['height']:.2f} m",f"폭 {d['width']:.2f} m",'큰 나무 밑·숲 틈에 배치','지면 중심 피벗'],10.5,29)
        s.text(x+20,697,d['notes'][0],10)
    s.save()

MIX={'forest':{'P01':12,'B01':32,'B02':22,'W01':6},'rock':{'P01':0,'B01':0,'B02':0,'W01':0},'gravel':{'P01':2,'B01':1,'B02':0,'W01':2},'cove':{'P01':12,'B01':20,'B02':8,'W01':8}}
def assign_species(d,polar):
    codes=[None]*len(d['plants']);remaining=set(range(len(codes)));recipe=MIX[d['kind']]
    for code in ['B02','W01','P01','B01']:
        def priority(i):
            x,y,z,sc,rot=d['plants'][i];a,r=polar(d,x,y)
            return (r,-z) if code=='B02' else (-r,-abs(x)) if code=='W01' else (y,abs(x)) if code=='P01' else (i,)
        chosen=sorted(remaining,key=priority)[:recipe[code]]
        for i in chosen:codes[i]=code;remaining.remove(i)
    assert not remaining and len(codes)==sum(recipe.values())
    return codes
