from drawing_base import *
from vegetation import VEG, MIX, instance, species_sheets, assign_species
import random, importlib, xml.etree.ElementTree as ET

SEA_LIGHT='#DDECEA'; SOIL='#647450'; GREY='#7C8380'; GRAVEL='#AAA994'
ISLES=[
 dict(code='S01',title='울창한 숲섬',kind='forest',rx=35,ry=31,trees=72,spacing=3.8,seed=11,
      geology='흙 언덕 + 노출 암반 + 일부 모래 해안',canopy='층이 겹치는 군락 / 관목·어린나무',
      notes=['야자 12 / 둥근 활엽 32 / 키 큰 활엽 22 / 해안수 6','중앙·북쪽은 활엽수 숲, 남쪽 작은 만에 야자','숲 사이 이동 길만 열고 관목·어린나무로 아래층 구성']),
 dict(code='S02',title='암반·바위섬',kind='rock',rx=29,ry=22,trees=0,spacing=4,seed=23,
      geology='드러난 암반 + 절리 + 부서진 돌',canopy='나무 0그루 / 잔디·모래 띠 없음',
      notes=['지형 자체가 바위 / 장식 바위만 얹지 않음','톱니 모양 해안과 높이가 다른 암반 능선','낮은 바위 선반이 있는 서쪽에서 수상 접근']),
 dict(code='S03',title='모래·자갈 표류섬',kind='gravel',rx=43,ry=13,trees=5,spacing=4.0,seed=37,
      geology='모래톱 + 자갈 퇴적대 + 표류목',canopy='야자 2 + 둥근 활엽 1 + 해안수 2 / 흙 지대만',
      notes=['낮고 길쭉한 사주 / 넓은 평탄 해변','한쪽은 고운 모래, 반대쪽은 자갈 퇴적대','표류 화물과 나무는 진입 동선 옆에 흩어 배치']),
 dict(code='S04',title='숲과 만의 야영섬',kind='cove',rx=37,ry=32,trees=48,spacing=3.8,seed=53,
      geology='깊게 들어온 만 + 숲 능선 + 암벽',canopy='야자 12 + 활엽 28 + 해안수 8 / 야영터만 빈터',
      notes=['야자 12 / 둥근 활엽 20 / 키 큰 활엽 8 / 해안수 8','뒤쪽 능선은 활엽수 숲, 만 주변에 야자 군락','야영 흔적은 작은 빈터 한 곳 / 나머지는 자연'])]

def delta(a,b):return math.atan2(math.sin(a-b),math.cos(a-b))
def boundary(d,a):
    kind=d['kind']
    if kind=='forest': f=1+.10*math.sin(3*a+.3)+.055*math.cos(5*a); f*=1-.12*math.exp(-(delta(a,-1.4)/.35)**2)
    elif kind=='rock':
        rough=[1.04,.92,1.13,1.06,.81,.84,1.14,1.08,.94,1.10,.78,.73,.88,1.07,.94,1.02,.87,.91,1.13,.96,1.04,.86,1.0,1.09]
        t=(a%math.tau)/math.tau*len(rough);j=int(t);f=rough[j]*(1-(t-j))+rough[(j+1)%len(rough)]*(t-j)
        f*=1+.07*math.sin(2*a+.8)
    elif kind=='gravel':f=1+.12*math.sin(3*a)+.04*math.cos(5*a);f*=1-.25*math.exp(-(delta(a,-1.5)/.55)**2)
    else:f=(1+.09*math.sin(3*a)+.08*math.cos(2*a))*(1-.68*math.exp(-(delta(a,-math.pi/2)/.65)**2))
    mid=d.get('mainid')
    if mid=='I02':f=(1+.10*math.sin(3*a+.9)+.06*math.cos(7*a))*(1-.34*math.exp(-(delta(a,math.pi)/.6)**2))
    elif mid=='I04':f*=1+.16*math.sin(a+.7)-.12*math.cos(3*a)
    elif mid=='I05':f*=1+.18*math.cos(3*a+.2)
    elif mid=='I06':f=1+.13*math.sin(2*a+1.1)+.07*math.cos(4*a)
    elif mid=='I07':f=(1+.12*math.sin(3*a+.3))*(1-.34*math.exp(-(delta(a,.3)/.5)**2))
    elif mid=='I08':f=(1+.22*math.cos(a+.6)+.12*math.sin(4*a+.8))*(1-.25*math.exp(-(delta(a,-2.1)/.4)**2))
    elif mid=='I09':f=1+.14*math.sin(3*a+2)+.10*math.cos(2*a+.4)
    return d['rx']*math.cos(a)*f,d['ry']*math.sin(a)*f

def polar(d,x,y):
    a=math.atan2(y/d['ry'],x/d['rx']);bx,by=boundary(d,a)
    rr=math.hypot(x/d['rx'],y/d['ry'])/max(.001,math.hypot(bx/d['rx'],by/d['ry']))
    return a,rr

def ground(d,x,y):
    a,r=polar(d,x,y)
    if r>=1:return -.08-(r-1)*18
    kind=d['kind']
    if kind=='rock':
        peak=2.5+8*math.exp(-((x+7)**2/105+(y-4)**2/80))+5*math.exp(-((x-12)**2/75+(y-4)**2/130))
        shelf=.18 if x<-d['rx']*.52 else .90
        z=peak*min(1,(1-r)/.10)*shelf+.15
    elif kind=='gravel':z=(.6+1.9*math.exp(-((x+22)**2/360+(y-4)**2/55)))*min(1,(1-r)/.38)
    elif kind=='forest':
        peak=3.5+5.3*math.exp(-((x+5)**2/480+(y-8)**2/380))
        edge=.42 if y<0 else .11
        z=peak*min(1,(1-r)/edge)
    else:
        peak=3.0+7.5*math.exp(-((x+7)**2/380+(y-13)**2/190))+2.0*math.exp(-((x-24)**2/70+(y+5)**2/220))
        edge=.48 if y<2 else .13
        z=peak*min(1,(1-r)/edge)
    return z

def surface(d,x,y,z):
    a,r=polar(d,x,y);kind=d['kind']
    if r>1:return '#94B6AB' if kind!='rock' else '#749892'
    mid=d.get('mainid')
    if mid=='I02' and abs(y)<8 and x<10 and r<.8:return SOIL
    if mid=='I08' and y<5 and r<.77:return GREEN
    if mid=='I04' and y<0 and r<.6:return SOIL
    if mid=='I06' and abs(x)<20 and abs(y)<12:return '#A6AC6D'
    if mid=='I09' and x>2 and r<.65:return '#63896D'
    if kind=='rock':return ['#656F6D','#7C8380','#92958A'][int(abs(x*.7+y*.8))%3]
    if kind=='gravel':
        if x<-15 and y>1 and r<.72:return SOIL
        return GRAVEL if y>2+2*math.sin(x*.16) else SAND
    if kind=='forest':
        if y< -14 and abs(x)<13:return SAND
        if r>.8 and (y>0 or abs(x)>22):return GREY
        return SOIL if r<.72 else GREEN
    if y<1 and r>.64:return SAND
    if y>9 and r>.84:return GREY
    return SOIL if z>4 else GREEN

def terrain(d):
    n=48;v=[(0,0,ground(d,0,0))];faces=[]
    rings=[.2,.4,.6,.78,.90,1,1.15]
    for r in rings:
        for j in range(n):
            x,y=boundary(d,j*math.tau/n);x*=r;y*=r;v.append((x,y,ground(d,x,y)))
    for ri,r in enumerate(rings):
        for j in range(n):
            ne=(j+1)%n;outer=1+ri*n
            ids=[[0,outer+j,outer+ne]] if ri==0 else [[outer-n+j,outer+j,outer+ne],[outer-n+j,outer+ne,outer-n+ne]]
            for ix in ids:
                x=sum(v[i][0] for i in ix)/3;y=sum(v[i][1] for i in ix)/3;z=sum(v[i][2] for i in ix)/3
                faces.append((ix,surface(d,x,y,z)))
    return v,faces

def plantable(d,x,y):
    a,r=polar(d,x,y)
    if r>.78 or ground(d,x,y)<1.2:return False
    if d['kind']=='forest' and abs(x)<2.5 and y<6:return False
    if d['kind']=='cove' and ((abs(x-9)<5 and abs(y-2)<5) or (abs(x)<2.5 and y<5)):return False
    if d['kind']=='gravel':return x<-13 and x>-31 and y>1 and y<9
    return True

def scatter(d):
    rng=random.Random(d['seed']);pts=[]
    for attempt in range(90000):
        if len(pts)==d['trees']:break
        x=rng.uniform(-d['rx'],d['rx']);y=rng.uniform(-d['ry'],d['ry'])
        if not plantable(d,x,y):continue
        if any((x-p[0])**2+(y-p[1])**2<d['spacing']**2 for p in pts):continue
        pts.append((x,y,ground(d,x,y),rng.uniform(.85,1.18),rng.uniform(0,math.tau)))
    assert len(pts)==d['trees'],(d['code'],len(pts))
    return pts

def coverage(d):
    total=covered=0
    crowns=[]
    for (x,y,z,sc,rot),code in zip(d['plants'],d['species']):
        ox,oy,r=VEG[code]['crown'];co,si=math.cos(rot),math.sin(rot)
        crowns.append((x+sc*(ox*co-oy*si),y+sc*(ox*si+oy*co),r*sc))
    for ix in range(-int(d['rx']*1.4),int(d['rx']*1.4)+1):
        for iy in range(-int(d['ry']*1.4),int(d['ry']*1.4)+1):
            if polar(d,ix,iy)[1]>1:continue
            total+=1
            if any((ix-x)**2+(iy-y)**2<r*r for x,y,r in crowns):covered+=1
    return round(covered/max(total,1)*100)

for d in ISLES:
    d['plants']=scatter(d);d['species']=assign_species(d,polar);d['mix']=MIX[d['kind']];d['mesh']=terrain(d);d['cover']=coverage(d)
    d['understory_counts']={'U01':54 if d['kind']=='forest' else 36 if d['kind']=='cove' else 4 if d['kind']=='gravel' else 0,'U02':18 if d['kind']=='forest' else 12 if d['kind']=='cove' else 1 if d['kind']=='gravel' else 0}
    v,f=d['mesh'];d['width']=max(x for x,y,z in v)-min(x for x,y,z in v);d['depth']=max(y for x,y,z in v)-min(y for x,y,z in v);d['peak']=max(z for x,y,z in v)

def terrain_draw(s,d,view,cx,cy,k,trees=True,edges=False):
    v,f=d['mesh'];projected=[]
    for ix,col in f:
        pts=[v[i] for i in ix]
        dep=sum(p[2] for p in pts)/3 if view=='top' else sum(p[0]+p[1]+p[2] for p in pts)/3
        projected.append((dep,pts,col))
    for _,pts,col in sorted(projected,key=lambda a:a[0]):
        s.poly([(cx+project(p,view)[0]*k,cy+project(p,view)[1]*k) for p in pts],col,INK if edges or d['kind']=='rock' else col,.20)
    rng=random.Random(d['seed']+77)
    # Sparse gravel marks make the material legible without adding rocks to every island.
    for i in range(140 if d['kind']=='gravel' else 0):
        x=rng.uniform(-d['rx'],d['rx']);y=rng.uniform(-d['ry'],d['ry']);z=ground(d,x,y)
        if polar(d,x,y)[1]<.9 and surface(d,x,y,z)==GRAVEL:
            px,py=project((x,y,z),view);s.poly([(cx+px*k,cy+py*k),(cx+px*k+1.4,cy+py*k-.7),(cx+px*k+2,cy+py*k+1)],'#777F78',None)
    if trees:
        under_rng=random.Random(d['seed']+801);placements=[]
        for code,count in d['understory_counts'].items():
            added=0
            for attempt in range(9000):
                if added==count:break
                x=under_rng.uniform(-d['rx'],d['rx']);y=under_rng.uniform(-d['ry'],d['ry'])
                if plantable(d,x,y):
                    placements.append((code,(x,y,ground(d,x,y)),under_rng.uniform(.8,1.1),under_rng.uniform(0,math.tau)));added+=1
            assert added==count
        placements.extend((code,(x,y,z),sc,rot) for (x,y,z,sc,rot),code in zip(d['plants'],d['species']))
        for code,pos,sc,rot in sorted(placements,key=lambda p:p[1][2]+VEG[p[0]]['height']*p[2] if view=='top' else p[1][0]+p[1][1]):
            instance(s,code,pos,sc,rot,view,cx,cy,k)
    if d['kind']=='cove' and not d.get('mainid'):
        pts=[(5,0),(11,1),(10,5),(8,3),(5,4)]
        s.poly([(cx+project((x,y,ground(d,x,y)+2),view)[0]*k,cy+project((x,y,ground(d,x,y)+2),view)[1]*k) for x,y in pts],'#C2B591',INK,.4)
    if d['kind']=='gravel':
        for x,y in [(6,-4),(19,-3),(27,-2)]:
            a=project((x,y,ground(d,x,y)+.3),view);b=project((x+3,y+1,ground(d,x,y)+.3),view)
            s.line(cx+a[0]*k,cy+a[1]*k,cx+b[0]*k,cy+b[1]*k,WOOD,1.5)

def section_draw(s,d,cx,cy,k,axis='x'):
    vals=[];rad=d['rx'] if axis=='x' else d['ry']
    for i in range(161):
        t=(i/160*2-1)*rad*1.25;x,y=(t,0) if axis=='x' else (0,t)
        if polar(d,x,y)[1]<=1.15:vals.append((t,ground(d,x,y)))
    pts=[(cx+x*k,cy-z*k) for x,z in vals]
    s.poly(pts+[(pts[-1][0],cy+3*k),(pts[0][0],cy+3*k)],GREY if d['kind']=='rock' else SAND if d['kind']=='gravel' else SOIL,INK,.6)
    s.line(cx-rad*1.25*k,cy,cx+rad*1.25*k,cy,SEA,.7,[4,3]);s.text(cx-rad*1.20*k,cy-4,'해수면 0 m',8,SEA)
    s.text(cx+rad*.5*k,cy-35,f"최고점 약 {d['peak']:.1f} m",9)

# 01: show the differences before specifications.
s=Sheet('ENV-04','지형과 나무가 다른 무인도','v004 / 야자수 단일 식생을 혼합 숲으로 개정 / 서로 다른 줄기·가지·수관 + 지형별 군락')
for d,(x,y) in zip(ISLES,[(48,138),(605,138),(48,442),(605,442)]):
    s.panel(x,y,537,285,d['code']+' / '+d['title'])
    terrain_draw(s,d,'iso',x+213,y+122,2.65)
    s.text(x+18,y+221,d['geology'],12,KRB=True)
    s.text(x+18,y+247,f"나무 {d['trees']}그루 / 수관 투영 면적 약 {d['cover']}% / 최고점 {d['peak']:.1f} m",10)
    s.text(x+18,y+270,d['canopy'],10,MUTED)
s.save()

# Six pages: catalog, four mature tree families, and understory.
species_sheets()

# 04-07: individual terrain plates, projections generated from their own geometry.
for d in ISLES:
    s=Sheet('ISLET-'+d['code'],d['code']+' / '+d['title'],d['geology']+' / 새 지형·식생 설계 제안 / 기존 섬 위치를 기준으로 후속 검토')
    s.panel(48,138,605,598,'평면 / 1:600 / 수관과 지표를 함께 표시')
    k=2834.645669/600;cx,cy=342,429
    terrain_draw(s,d,'top',cx,cy,k)
    # Access points follow the geometry: shelf for rock, beach for other types.
    if d['kind']=='rock':p1=(-38,0);p2=(-21,0)
    elif d['kind']=='gravel':p1=(13,-22);p2=(13,-8)
    elif d['kind']=='cove':p1=(0,-36);p2=(0,-9)
    else:p1=(0,-42);p2=(0,-20)
    x1,y1=cx+p1[0]*k,cy-p1[1]*k;x2,y2=cx+p2[0]*k,cy-p2[1]*k
    s.line(x1,y1,x2,y2,SEA,1.5);s.circle(x2,y2,3,SEA,SEA)
    s.text(x1+9,y1,'접근',9,SEA)
    s.text(69,182,'+Y / 북쪽',10)
    s.text(69,653,f"전체 모델 외곽 약 {d['width']:.1f} × {d['depth']:.1f} m (수중 받침 포함)",10)
    s.text(69,679,f"표시한 나무 {d['trees']}그루 / 수관 평면 피복 약 {d['cover']}%",11,KRB=True)
    s.text(69,705,'축척 치수는 새 설계값 / 접근 수역과 보행성은 후속 검증',9,MUTED);s.scale(487,700,20,600)
    s.panel(674,138,466,267,'입체 형상 / 참고 투시')
    terrain_draw(s,d,'iso',909,293,2.65)
    s.panel(674,421,466,131,'중앙 단면 / X-Z / 1:700')
    section_draw(s,d,901,515,2834.645669/700)
    s.panel(674,568,466,168,'지형과 식생 기준')
    s.lines(693,612,d['notes'],10.5,25)
    s.text(693,709,'나무와 관목의 밀도는 지형·토양 조건에 따라 구분',9,MUTED)
    s.save()

# 08: the former-settlement islands also receive distinct terrain silhouettes.
MAINS=[
 ('I01','출발섬','forest',28,42,'평탄한 해안 + 뒤쪽 숲','폐활주로 한 곳 / 이동 구간 확보',0,0),
 ('I02','정비섬','rock',34,24,'암반 곶 + 흙이 쌓인 골짜기','정비소 잔해 / 골짜기에 나무 군락',0,2100),
 ('I03','표류섬','gravel',43,18,'길쭉한 모래·자갈 퇴적 해안','난파선 / 안쪽 흙 지대에 식생',-1800,1400),
 ('I04','등대섬','rock',22,35,'높은 암벽과 바위 능선','버려진 등대 / 바람받이 능선은 성김',900,4400),
 ('I05','산호섬','cove',40,24,'얕은 산호 만 + 모래 사주','옛 부두 / 흙이 있는 안쪽에 군락',1700,1100),
 ('I06','풍차섬','forest',35,27,'완만한 구릉 + 옛 경작지','풍차 흔적 / 풀밭과 숲이 교차',-1200,3300),
 ('I07','채석섬','rock',38,27,'계단형 채석 절벽 + 돌무더기','작업터 잔해 / 바위 비중이 가장 큼',-3200,2700),
 ('I08','관측섬','rock',27,38,'중앙 고지 + 비대칭 암반 해안','폐관측소 / 낮은 사면에 숲',2600,3000),
 ('I09','온실섬','forest',37,34,'습한 저지대 + 숲 언덕','온실 잔해 / 주요 섬 중 식생 조밀',-1600,5000)]
s=Sheet('MAIN-09','주요 섬 9곳 / 지형과 과거 흔적','같은 섬에 건물만 교체하지 않음 / 각 카드의 윤곽은 비율 참고 / 정확한 주요 섬 지형은 다음 상세 도면에서 확정')
for idx,(id,title,kind,rx,ry,geo,trace,wx,wy) in enumerate(MAINS):
    x=48+(idx%3)*370;y=138+(idx//3)*200
    s.panel(x,y,351,187,id+' / '+title)
    base=next(d for d in ISLES if d['kind']==kind)
    d=dict(base);d.update(rx=rx,ry=ry,kind=kind,mainid=id);d['mesh']=terrain(d)
    # Regional silhouettes vary in aspect and geology; no gameplay scale claimed here.
    terrain_draw(s,d,'top',x+173,y+82,1.08,False)
    if id in ['I01','I02','I03','I04','I05','I06','I08','I09']:
        rr=random.Random(idx*37)
        for j in range(65):
            px=rr.uniform(-rx,rx);py=rr.uniform(-ry,ry);zz=ground(d,px,py)
            if polar(d,px,py)[1]<.78 and surface(d,px,py,zz) in [SOIL,GREEN,'#63896D']:
                if id=='I01' and abs(px)<5:continue
                code='P01' if py<-ry*.3 and j%2==0 else 'W01' if polar(d,px,py)[1]>.65 else 'B02' if j%3==0 else 'B01'
                instance(s,code,(px,py,0),.85,rr.uniform(0,math.tau),'top',x+173,y+82,1.08)
    if id=='I01':s.rect(x+170,y+55,6,67,'#667369',INK,.4)
    s.text(x+14,y+145,geo,10.5,KRB=True);s.text(x+14,y+170,trace,9.5)
s.save()

# 09: density logic and access: no circular planting or single material strip.
s=Sheet('LAYOUT-04','숲의 밀도 · 지형별 접근 기준','나무 개수는 작은 섬 대표 도면의 제안값 / 실제 배치에서는 지형과 보행 동선을 함께 조정')
s.panel(48,138,537,285,'식생 배치 / 군락 안은 조밀하게')
forest=ISLES[0];terrain_draw(s,forest,'top',222,290,2.8)
s.lines(378,199,['안쪽: 키 큰 활엽수','숲 가장자리: 둥근 활엽','해안: 야자 + 휜 해안수','아래: 관목 + 어린나무','숲 사이 길 3-5 m','해안 진입부만 넓게'],10.5,31)
s.panel(603,138,537,285,'지형별 식생 / 무인도라고 모두 숲은 아님')
s.lines(625,190,['흙이 있고 바람을 덜 받는 곳: 조밀한 숲','암반·절벽·물에 잠기는 여울: 나무 0그루 가능','모래·자갈 사주: 흙이 쌓인 일부 구역만 식생','야영 빈터: 작은 공간만 비우고 주변은 다시 숲','보급품과 유적도 군락 사이에서 부분적으로 드러남'],12,40)
s.panel(48,441,537,295,'접근 / 섬마다 다른 자연 지형 이용')
s.lines(69,490,['숲섬: 작은 모래 만 → 좁은 숲길','암반섬: 잔잔한 수역 → 낮은 바위 선반','모래·자갈섬: 넓은 해변 → 낮은 퇴적 지형','만의 야영섬: 만 안쪽 수역 → 해변 빈터','공통: 착수·정차 수역과 해안 진입로에 장애물 배제','수심·경사·충돌·수상 이륙은 후속 적용 시 검증'],11.5,36)
s.panel(603,441,537,295,'유지되는 세계관과 제작 범위')
s.lines(625,490,['주요 섬에는 과거 거주 흔적, 현재 거주자는 없음','출발섬 I01에만 폐활주로를 유지','보급은 난파선·표류 화물·버려진 야영 흔적','청록 바다·따뜻한 오후·로우폴리 색감 유지','게임 소스·씬·프리팹을 수정하지 않음','v004 도면과 설정을 다음 모델링의 기준으로 사용'],11.5,36)
s.save()

# 10: model handoff and precise differentiation.
s=Sheet('BUILD-04','모델링 제작 기준 / v004','나무 4계열의 구조적 차이와 혼합 비율을 모델에 반영 / v003의 지형 차이와 식생 밀도 방향 유지')
s.panel(48,138,1092,280,'대표 작은 섬 비교 / 도면 제안값')
for x,tx in [(70,'유형'),(287,'나무'),(390,'수관 피복'),(527,'높이'),(650,'주재질'),(892,'해안선')]:s.text(x,191,tx,12,KRB=True)
materials=['흙·풀·일부 암반','암반·절리·돌','모래·자갈','흙·풀·암벽·모래']
shapes=['여러 곶 + 작은 만','각진 암반 해안','낮고 긴 사주','깊은 만 + 양쪽 곶']
for i,d in enumerate(ISLES):
    y=235+i*42;s.line(69,y+14,1119,y+14,LINE,.5)
    for x,tx in [(70,d['title']),(287,str(d['trees'])+'그루'),(390,str(d['cover'])+'%'),(527,f"{d['peak']:.1f} m"),(650,materials[i]),(892,shapes[i])]:s.text(x,y,tx,11)
s.panel(48,436,537,300,'실제 모델에서 확인할 점')
s.lines(69,481,['1. 위에서 본 해안선뿐 아니라 옆 실루엣도 다르게','2. 바위섬은 지형 전체를 암반으로 제작','3. 모래·자갈·흙·암반 경계는 불규칙한 패치로','4. 나무는 같은 반경의 원형 줄로 세우지 않기','5. 관목 U01·어린나무 U02로 아래층 구성','6. 고지와 절벽에 모든 나무를 균일하게 뿌리지 않기','7. 숲 그림자와 먼 거리 실루엣을 함께 확인','8. 충돌 지형과 보행 경로는 별도 검토'],11,29)
s.panel(603,436,537,300,'치수·피복률 해석과 산출물')
s.lines(625,481,['섬 고도와 외곽 크기는 새 모델링 설계값','주요 섬의 카드 윤곽은 상세 지형 확정 전 비율안','수관 피복은 1 m 격자와 근사 수관 원을 사용한 추정','잎 자체의 면적이 아닌 수관 범위의 평면 피복률','대표 나무 수: 72 / 0 / 5 / 48그루','PDF 14장 + SVG 14장 + PNG + 좌표·규격 JSON','기존 주요 섬 이름·중심 좌표·무인도 설정 유지','이번 작업은 도면 단계 / 게임 적용과 Play 없음'],11,29)
s.save()

pdf=OUT/'MAYDAY_Trees_Islands_Blueprints_v004.pdf'
cv=canvas.Canvas(str(pdf),pagesize=(W,H));cv.setTitle('MAYDAY 무인도 지형·식생 도면 v004')
for p in PAGES:
    renderPDF.draw(p.d,cv,0,0);cv.showPage();renderSVG.drawToFile(p.d,str(OUT/'SVG'/f'{p.code}.svg'))
cv.save()
spec={'version':'v004','status':'design only; not applied to game','unit':'m','runway_islands':['I01'],'terrain_is_new_proposal':True,'vegetation':{code:{k:v for k,v in data.items() if k!='mesh'} for code,data in VEG.items()},'tree_family_note':'Four mature tree form families, not taxonomic species. U02 is a juvenile B01.','islets':[{k:v for k,v in d.items() if k!='mesh'} for d in ISLES],'major_islands':MAINS,'notes':['tree_count applies only to representative small island','canopy area estimated from sampled crown discs','major island thumbnails indicate planned proportions; not exact terrain reconstruction']}
(OUT/'modeling_specs.json').write_text(json.dumps(spec,ensure_ascii=False,indent=2),encoding='utf-8')
concept='''MAYDAY 환경 설정 / v004 / 2026-10-07
이 버전은 v003의 야자수 중심 식생을 서로 다른 나무 4계열과 하층 식생으로 개정한다.
v003의 섬별 지형 차이와 울창한 숲 방향은 유지한다.
현재 단계는 설정·도면 수정이다. 게임 소스, 씬, 프리팹에 적용하지 않았다.

유지할 세계관
현재 거주자는 없고, 주요 섬 9곳에는 과거 사람들의 생활과 활동 흔적이 남는다.
작은 섬은 자연 지형을 중심으로 하고 일부에만 표류 화물이나 버려진 야영 흔적이 있다.
출발섬 I01에만 폐활주로를 남긴다. 다른 섬은 수상 착수·정차 후 자연 해안으로 접근한다.
청록 바다, 따뜻한 모래, 올리브 식생, 큰 면이 읽히는 로우폴리 스타일을 유지한다.

이번 수정의 핵심
무인도라는 이유만으로 모든 섬에 같은 수의 나무를 배치하지 않는다.
흙과 식생이 있는 섬은 수관이 이어질 만큼 조밀한 숲을 둔다.
암반과 바위만으로 이루어진 섬에는 모래·잔디 띠나 나무를 억지로 넣지 않는다.
같은 둥근 평탄 지형에 소품만 바꾸는 방식은 사용하지 않는다.
해안선, 섬의 가로세로 비율, 고도, 지질, 식생 밀도를 함께 다르게 설계한다.

대표 작은 섬 도면
'''
for d in ISLES:concept+=f"{d['code']} {d['title']}: {d['geology']}. 나무 {d['trees']}그루, 추정 수관 피복 {d['cover']}%, 최고점 약 {d['peak']:.1f}m.\n"+' / '.join(d['notes'])+'\n혼합: '+str(d['mix'])+' / 하층: '+str(d['understory_counts'])+'\n'
concept+='''
숲 배치 기준
P01 해안 야자수: 가는 단일 줄기와 7방향 긴 잎. 열린 해안에 제한적으로 배치.
B01 둥근 활엽수: 낮게 갈라지는 가지와 넓은 수관. 숲 볼륨의 중심.
B02 키 큰 숲 활엽수: 굵은 주간과 높은 분기, 층진 수관. 안쪽 숲의 상층.
W01 바람에 휜 해안수: 기운 줄기와 납작한 비대칭 활엽 수관. 흙이 남은 노출 해안.
U01 낮은 관목 군락, U02 활엽수 어린나무: 군락 아래와 숲 틈. U02는 B01의 어린 성장 단계다.
위 이름은 게임용 수형 계열이며 실제 식물학적 종을 확정한 이름이 아니다.
이전 T01/T02/T03은 모두 P01 야자 계열의 변형이며 서로 다른 수종으로 세지 않는다.
도면의 섬 배치에도 네 계열과 하층 식생을 함께 표시했다. 관목·어린나무는 큰 나무 수와 별도 집계한다.
3-5m 숲길과 해안 진입부만 열고, 섬 전체를 공원처럼 비워 두지 않는다.
암반 능선, 절벽, 물에 잠기는 여울은 식생이 없거나 성긴 구역으로 둔다.
모래·자갈섬에서는 흙이 쌓인 작은 지대에만 나무를 배치한다.

주요 섬의 지형
'''
for id,title,kind,rx,ry,geo,trace,wx,wy in MAINS:concept+=f'{id} {title}: {geo}. {trace}. 기존 중심 ({wx}, {wy}) 유지.\n'
concept+='''
접근과 보급
숲섬은 작은 만과 숲길, 암반섬은 낮은 바위 선반, 모래·자갈섬은 넓은 퇴적 해안으로 접근한다.
야영섬은 깊은 만의 안쪽에서 접근하고 빈터 한 곳에만 과거 야영 흔적을 둔다.
보급품은 난파선, 떠밀려온 화물, 남겨진 짐, 주요 섬의 버려진 시설 잔해에서 발견한다.
모든 섬에 모래 만과 인공 계단을 똑같이 추가하지 않는다.

도면과 구현의 구분
제시한 나무 수와 높이는 대표 소형 섬의 새 설계값이며 게임의 기존 배치 수가 아니다.
수관 피복은 지표 1m 격자와 근사 수관 원을 사용한 평면 면적 추정이다.
주요 섬 카드의 해안선은 비율 제안이다. 정확한 고도와 시설 배치는 후속 상세 도면 대상이다.
지형 크기·높이 변화에 따른 주변 섬 간격, 수심, 기체 정차 폭, 경사, 충돌, 이동성은 후속 적용 전에 확인한다.
게임의 보급량, 아이템 ID, 제작법, 수리, 저장, 진행 조건은 이번 작업에서 바꾸지 않는다.
v001·v002·v003은 이전 기록이며, 이후 환경 모델링의 최신 기준은 v004이다.
'''
(OUT/'CONCEPT_KO.txt').write_text(concept,encoding='utf-8')
(OUT/'README_KO.txt').write_text('MAYDAY 환경 도면 v004\n최신 설정: CONCEPT_KO.txt\nPDF 14장과 SVG 14장. Preview는 PDF 렌더 이미지.\nSource/build_blueprints.py 재실행에는 drawing_base.py와 vegetation.py가 함께 필요합니다.\n필요 라이브러리: reportlab. Windows 맑은 고딕 글꼴 사용.\n야자·둥근 활엽·키 큰 활엽·휜 해안수 4계열과 관목·어린나무 도면을 추가하고 섬마다 혼합 배치했습니다. 게임 미적용.\n',encoding='utf-8')
print(json.dumps({'pdf':str(pdf),'pages':len(PAGES),'islets':[(d['code'],len(d['plants']),d['cover'],round(d['peak'],1)) for d in ISLES]},ensure_ascii=False))
