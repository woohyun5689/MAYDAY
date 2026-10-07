from pathlib import Path
import math, json, hashlib, shutil
from reportlab.graphics.shapes import Drawing, Rect, Line, Polygon, Circle, String
from reportlab.graphics import renderPDF, renderSVG
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor, Color

OUT = Path(__file__).resolve().parents[1]
GAME = Path('C:/Users/admin/Desktop/mayday_unity')
for name in ['SVG', 'Preview', 'Review', 'References']:
    (OUT/name).mkdir(parents=True, exist_ok=True)
pdfmetrics.registerFont(TTFont('KR', 'C:/Windows/Fonts/malgun.ttf'))
pdfmetrics.registerFont(TTFont('KRB', 'C:/Windows/Fonts/malgunbd.ttf'))
W,H = 1190.55,841.89 # A3 landscape points, printed at 100%
INK='#153C40'; MUTED='#607879'; LINE='#AFC6C3'; PAPER='#F7F8F1'
GREEN='#66A359'; EDGE='#A8B866'; SAND='#E0C487'; WET='#A6A36B'; BED='#6EA88C'
WOOD='#7D4721'; LEAF='#306E3B'; ROCK='#7A877A'; ACCENT='#C85835'; SEA='#0D7A94'
PAGES=[]; SPECS=[]

def c(h): return HexColor(h)
class Sheet:
    def __init__(self, code, title, sub):
        self.d=Drawing(W,H); self.code=code
        self.rect(0,0,W,H,PAPER,None)
        for x in range(30,1161,20): self.line(x,111,x,748,'#E5ECE6',.25)
        for y in range(111,749,20): self.line(30,y,1160,y,'#E5ECE6',.25)
        self.rect(28,26,W-56,H-52,None,INK,.8)
        self.text(48,48,'MAYDAY / ENVIRONMENT DESIGN',12,KRB=True)
        self.text(48,79,title,27,KRB=True)
        self.text(48,103,sub,10,MUTED)
        self.text(W-48,48,code,14,INK,anchor='end',KRB=True)
        self.line(28,120,W-28,120,INK,.8)
        self.line(28,756,W-28,756,INK,.8)
        self.text(48,781,'도면 검토용 v001  |  2026-10-07  |  단위 m  |  게임 미적용',10,INK,KRB=True)
        self.text(48,803,'Blender +Z 위 / +Y 전방   ·   Unity +Y 위 / +Z 전방   ·   1 unit = 1 m',9,MUTED)
        self.text(W-48,781,'A3 / 100% 출력 기준',10,anchor='end')
        self.text(W-48,803,f'{len(PAGES)+1:02d} / 10',10,anchor='end')
    def rect(self,x,y,w,h,fill=None,stroke=LINE,sw=.6):
        self.d.add(Rect(x,H-y-h,w,h,fillColor=c(fill) if fill else None,strokeColor=c(stroke) if stroke else None,strokeWidth=sw))
    def line(self,x,y,x2,y2,col=INK,sw=.7,dash=None):
        obj=Line(x,H-y,x2,H-y2,strokeColor=c(col),strokeWidth=sw)
        if dash: obj.strokeDashArray=dash
        self.d.add(obj)
    def poly(self,pts,fill=None,stroke=INK,sw=.65):
        self.d.add(Polygon([q for x,y in pts for q in (x,H-y)],fillColor=c(fill) if fill else None,strokeColor=c(stroke) if stroke else None,strokeWidth=sw))
    def circle(self,x,y,r,fill=None,stroke=INK,sw=.6):
        self.d.add(Circle(x,H-y,r,fillColor=c(fill) if fill else None,strokeColor=c(stroke) if stroke else None,strokeWidth=sw))
    def text(self,x,y,t,size=10,col=INK,anchor='start',KRB=False):
        self.d.add(String(x,H-y,t,fontName='KRB' if KRB else 'KR',fontSize=size,fillColor=c(col),textAnchor=anchor))
    def lines(self,x,y,rows,size=10,leading=19):
        for i,row in enumerate(rows): self.text(x,y+i*leading,row,size)
    def panel(self,x,y,w,h,title):
        self.rect(x,y,w,h,'#FEFEF9',LINE,.7); self.text(x+16,y+25,title,12,KRB=True)
    def dimh(self,x1,x2,y,label,exty=None):
        if exty is not None:
            self.line(x1,exty,x1,y+6,LINE,.5); self.line(x2,exty,x2,y+6,LINE,.5)
        self.line(x1,y,x2,y,MUTED,.65)
        for x in [x1,x2]: self.line(x-3,y+3,x+3,y-3,MUTED,.8)
        self.rect((x1+x2)/2-40,y-15,80,14,'#FEFEF9',None)
        self.text((x1+x2)/2,y-4,label,9,MUTED,anchor='middle')
    def dimv(self,y1,y2,x,label,extx=None):
        if extx is not None:
            self.line(extx,y1,x+6,y1,LINE,.5); self.line(extx,y2,x+6,y2,LINE,.5)
        self.line(x,y1,x,y2,MUTED,.65)
        for y in [y1,y2]: self.line(x-3,y+3,x+3,y-3,MUTED,.8)
        self.text(x+8,(y1+y2)/2,label,9,MUTED)
    def scale(self,x,y,meters,ratio):
        length=meters*2834.645669/ratio
        self.rect(x,y,length/2,5,INK,INK);self.rect(x+length/2,y,length/2,5,'#FFFFFF',INK)
        self.text(x,y+20,'0',8);self.text(x+length,y+20,f'{meters:g} m',8,anchor='end')
        self.text(x+length/2,y-7,f'1:{ratio}',9,anchor='middle')
    def save(self): PAGES.append(self)

def project(v,view):
    x,y,z=v # modeling coordinates: x right, y forward, z up
    if view=='top': return x,-y
    if view=='front': return x,-z
    if view=='side': return y,-z
    return .8660254*(x-y), .5*(x+y)-z

def draw_mesh(sheet,verts,faces,view,cx,cy,scale):
    polys=[]
    for indices,color in faces:
        points=[verts[i] for i in indices]
        if view=='top': depth=sum(p[2] for p in points)/len(points)
        elif view=='front': depth=sum(p[1] for p in points)/len(points)
        elif view=='side': depth=-sum(p[0] for p in points)/len(points)
        else: depth=-sum(p[0]+p[1] for p in points)/len(points)
        polys.append((depth,points,color))
    for _,pts,color in sorted(polys,key=lambda p:p[0]):
        sheet.poly([(cx+project(p,view)[0]*scale,cy+project(p,view)[1]*scale) for p in pts],color,INK,.38)

def tree(kind):
    # Proposed production geometry, dimensioned consistently in every projection.
    params={'T01':(5.5,3.5,.6,7,.47),'T02':(4.4,2.8,.40,7,.40),'T03':(5.8,3.5,1.2,7,.49)}
    height,radius,bend,n,diam=params[kind];verts=[];faces=[]
    rings=7;sides=8
    for ring in range(rings):
        t=ring/(rings-1);centerx=-bend*t**1.4
        rad=diam*.5*(1-.36*t)
        for i in range(sides):
            a=i*math.tau/sides;verts.append((centerx+rad*math.cos(a),rad*math.sin(a),height*t))
    for r in range(rings-1):
        for i in range(sides):
            j=r*sides+i;k=r*sides+(i+1)%sides
            faces.append(([j,k,k+sides,j+sides],WOOD if i%2 else '#956039'))
    for leaf in range(n):
        a=leaf*math.tau/n
        base=len(verts)
        for i in range(5):
            t=i/4; length=radius*t
            wid=.43*math.sin(math.pi*t)**.65*(radius/3.5)
            z=height+.35*math.sin(math.pi*t)-.60*t*t
            for side in [-1,0,1]:
                verts.append((-bend+length*math.cos(a)-side*wid*math.sin(a),length*math.sin(a)+side*wid*math.cos(a),z+(.08 if side==0 else 0)))
        for i in range(4):
            for j in range(2):
                q=base+i*3+j;faces.append(([q,q+1,q+4,q+3],LEAF if j else '#487D46'))
    bounds={v:(min(project(p,v)[0] for p in verts),max(project(p,v)[0] for p in verts),min(project(p,v)[1] for p in verts),max(project(p,v)[1] for p in verts)) for v in ['top','front','side']}
    return verts,faces,bounds,params[kind]

def tree_view(s,kind,view,cx,cy,ratio=25,dimension=True):
    v,f,b,p=tree(kind);scale=2834.645669/ratio;draw_mesh(s,v,f,view,cx,cy,scale)
    lo,hi,up,down=b[view]
    if dimension:
        s.dimh(cx+lo*scale,cx+hi*scale,cy+down*scale+26,f'{hi-lo:.2f} m',cy+down*scale)
        if view!='top':s.dimv(cy+up*scale,cy, cx+hi*scale+20,f'{-up:.2f} m',cx+hi*scale)

def tiny_palm(s,x,y,r=7):
    s.circle(x,y,1.2,WOOD,None)
    for i in range(7):
        a=math.tau*i/7
        s.poly([(x,y),(x+r*.6*math.cos(a+.23),y+r*.6*math.sin(a+.23)),(x+r*math.cos(a),y+r*math.sin(a))],LEAF,None)

def contour(rx,ry,mul=1,phase=0,irr=.085,exponent=2.25):
    arr=[]
    for n in range(48):
        a=n*math.tau/48;var=1+irr*(.65*math.sin(3*a+phase)+.35*math.cos(5*a-phase))
        power=lambda v:math.copysign(abs(v)**(2/exponent),v)
        arr.append((power(math.cos(a))*rx*mul*var,power(math.sin(a))*ry*mul*var))
    return arr

ISLETS=[
 {'code':'S01','title':'야자 군락섬','id':'C01-04','r':36,'h':2.3,'rot':201,'palms':9,'rocks':3,'family':'Grove','note':['야자수 9그루 / 군락 안에 빈 공간 확보','기존 야자 군락 유형의 실루엣을 유지','낮은 해안과 모래 띠가 이어지는 외형']},
 {'code':'S02','title':'바위 여울섬','id':'C01-02','r':33,'h':2.95,'rot':67,'palms':5,'rocks':5,'family':'Stone','note':['바위 5개 / 뒤쪽 해안에 무리를 형성','야자수 5그루로 열대 군도 분위기 유지','바위는 둥근 덩어리와 큰 면으로 표현']},
 {'code':'S03','title':'표류 해변섬','id':'C01-03','r':25,'h':3.6,'rot':134,'palms':7,'rocks':3,'family':'Driftwood','note':['표류목 4개 / 기존 길이 2.2-4.0 m','야자수 7그루 / 바위 3개','표류목은 해변 앞쪽, 보행 면을 가리지 않음']},
 {'code':'S04','title':'쉼터섬','id':'P01-01','r':38,'h':2.6,'rot':0,'palms':5,'rocks':3,'family':'Rest','note':['기존 돛천 쉼터와 낮은 벤치 유지','야자수 5그루 / 바위 3개','기존 보급 위치와 남쪽 접근 공간을 확보']},
]

def isle_top(s,d,cx,cy,ratio=400,decor=True):
    k=2834.645669/ratio;r=d['r'];phase=math.radians(d['rot'])
    for mul,irr,col in [(1.17,.085,BED),(1,.085,WET),(.82,.075,SAND),(.66,.055,EDGE),(.5,.035,GREEN)]:
        points=contour(r,r*.86,mul,phase,irr)
        s.poly([(cx+x*k,cy-y*k) for x,y in points],col,INK,.65)
    s.line(cx-r*1.3*k,cy,cx+r*1.3*k,cy,LINE,.5,[4,4]);s.line(cx,cy-r*1.15*k,cx,cy+r*1.15*k,LINE,.5,[4,4])
    if decor:
        for i in range(d['palms']):
            a=i*math.tau/d['palms']+.17;x=math.cos(a)*r*.35;y=math.sin(a)*r*.28
            if d['family']=='Rest' and abs(x)<r*.26: x=math.copysign(r*.32,x)
            tiny_palm(s,cx+x*k,cy-y*k,3.5*k)
        for i in range(d['rocks']):
            a=(.17+.69*(i+.5)/d['rocks'])*math.pi;x=math.cos(a)*r*.59;y=math.sin(a)*r*.49
            s.poly([(cx+x*k+math.cos(j*math.tau/7)*(9 if d['family']=='Stone' else 6),cy-y*k+math.sin(j*math.tau/7)*5) for j in range(7)],ROCK,INK,.4)
        if d['family']=='Driftwood':
            for i in range(4):s.rect(cx+(-r*.34+i*2.4)*k,cy-(-r*.45+i*.6)*k,3*k,.46*k,'#946E45',INK,.4)
        if d['family']=='Rest':
            s.rect(cx-1.95*k,cy-(r*.23+1.65)*k,3.9*k,2.5*k,'#E0CC9C',INK,.5)
            s.rect(cx-1.225*k,cy-(r*.23+1.325)*k,2.45*k,.45*k,WOOD,INK,.5)
            s.rect(cx-r*.20*k,cy+r*.06*k,r*.40*k,r*.25*k,None,ACCENT,.9)
    return k

def section(s,d,cx,cy,view,ratio):
    k=2834.645669/ratio;r=d['r']*(.86 if view=='side' else 1);h=d['h']
    xs=[0,.5,.66,.82,1,1.17];ys=[h,h,h*.64,.5,-.12,-2.7]
    phase=math.radians(d['rot']);irr=[0,.035,.055,.075,.085,.085]
    angles=[math.pi,0] if view=='front' else [-math.pi/2,math.pi/2]
    profiles={}
    for sign,a in zip([-1,1],angles):
        profiles[sign]=[(cx+sign*r*x*(1+ir*(.65*math.sin(3*a+phase)+.35*math.cos(5*a-phase)))*k,cy-y*k) for x,y,ir in zip(xs,ys,irr)]
    points=list(reversed(profiles[-1]))+profiles[1][1:]
    s.poly(points+[(profiles[1][-1][0],cy+3.5*k),(profiles[-1][-1][0],cy+3.5*k)],SAND,INK,.7)
    for i,col in enumerate([GREEN,EDGE,SAND,WET,BED]):
        for sign in [-1,1]:
            s.line(*profiles[sign][i],*profiles[sign][i+1],col,3)
    s.line(cx-r*1.35*k,cy,cx+r*1.35*k,cy,SEA,1,[6,3]);s.text(cx-r*1.32*k,cy-5,'해수면 0.00',8,SEA)
    s.dimv(cy-h*k,cy,cx+12,'+'+str(h)+' m',cx)
    s.dimh(cx-r*k,cx+r*k,cy+3.5*k+24,f'명목 {2*r:.2f} m',cy+3.5*k)

# 01: visual and dimensional brief
s=Sheet('ENV-00','나무와 섬 모델링 도면','현재 컨셉을 유지하는 환경 아트 설계 / 정밀 치수 도면과 모델링 변형안')
s.panel(48,138,640,359,'01 / 현재 게임에서 확인한 형태')
# Actual screenshots are added to PDF separately; SVG links to the same local references.
from reportlab.graphics.shapes import Image
ref=OUT/'References'/'current_game_shore.png'
shutil.copy2(GAME/'Assets/MaydayIslands/Art/ArchipelagoReview/passage-shore.png',ref)
s.d.add(Image(128,H-474,480,300,str(ref)))
s.panel(708,138,432,359,'02 / 유지할 디자인 기준')
s.lines(730,200,['청록 바다 + 따뜻한 모래 + 올리브 녹색','낮고 넓은 섬, 큰 면이 읽히는 로우폴리','야자수의 가는 줄기와 7방향 잎 실루엣','따뜻한 오후 조명과 단순한 재질','활주로섬 9개 + 주변 45개 + 경유 18개'],13,37)
s.text(730,421,'이번 결과물: 도면만 제작',13,ACCENT,KRB=True)
s.lines(730,449,['치수 변형과 제작 규격은 후속 모델링 제안','섬 위치·게임 진행·보급 흐름은 현재 기준'],10,20)
s.panel(48,516,1092,220,'03 / 도면 구성과 색상')
s.lines(68,560,['T01 기본 야자수 / T02 작은 야자수 / T03 굽은 야자수','S01 야자 군락 / S02 바위 여울 / S03 표류 해변 / S04 쉼터','I01-I09 활주로섬 공통 규격과 현재 좌표 / 제작 체크리스트'],12,28)
for i,(name,col) in enumerate([('잎',LEAF),('줄기',WOOD),('풀',GREEN),('모래',SAND),('젖은 모래',WET),('바위',ROCK)]):
    x=73+i*173;s.rect(x,659,42,28,col,INK);s.text(x+52,677,name,10)
s.text(68,719,'실측 기준: 최신 mayday_unity 코드와 ArchipelagoReview 이미지. 기술 도면의 명목 치수와 변형안은 명확히 구분합니다.',10,MUTED)
s.save()

# 02: standard tree full orthographic sheet
s=Sheet('TREE-T01','T01 / 기본 야자수','기존 7방향 야자 잎과 가는 줄기를 유지한 제작 제안 / 정면·측면·평면 1:80')
s.panel(48,138,415,471,'정면 / X-Z / 1:80')
tree_view(s,'T01','front',284,535,80);s.line(92,535,423,535,MUTED,.6);s.text(94,553,'지면 / 피벗 Z=0',9)
s.panel(480,138,342,471,'측면 / Y-Z / 1:80')
tree_view(s,'T01','side',622,535,80);s.line(506,535,790,535,MUTED,.6)
s.panel(839,138,301,294,'평면 / X-Y / 1:80')
tree_view(s,'T01','top',990,286,80)
s.panel(839,451,301,158,'조립과 원점')
s.lines(859,491,['루트: 지면의 줄기 중심 (0,0,0)','줄기: 8각 단면 / 높이 5.50 m','밑동 Ø0.47 / 상단 Ø0.30 m','잎: 7장 / 방사 길이 3.50 m','잎 폭 최대 0.86 m / 중앙 접힘'],10,21)
s.panel(48,625,1092,111,'제작 메모')
s.lines(68,660,['치수는 새 모델 제작 제안. 기존 야자수의 줄기 5.4 m, 잎 시작 높이 5.5 m, 잎 길이 3.5 m를 기준으로 정리했습니다.','줄기 1개 + 개별 잎 7개로 편집. 잎은 접힌 면과 두께를 가진 메시로 만들고, 그림자에서 잎이 사라지지 않도록 확인합니다.','기본 배치 크기 0.80-1.30배를 우선 사용. 밑동이 실제 지형에 닿게 두고 충돌체는 줄기에만 설정하는 후속 제작 기준입니다.'],10,23)
s.save()

# 03: tree variants
s=Sheet('TREE-T02-03','T02 · T03 / 야자수 변형 도면','수종과 색은 동일 / 작은 군락용과 바람에 굽은 형태 / 정면·측면 1:100, 평면 1:120')
for kind,x,title in [('T02',48,'작은 야자수 / 군락 가장자리'),('T03',602,'굽은 야자수 / 해안 강조')]:
    s.panel(x,138,538,598,kind+' / '+title)
    s.text(x+30,196,'정면',11,KRB=True);tree_view(s,kind,'front',x+145,459,100)
    s.text(x+300,196,'측면',11,KRB=True);tree_view(s,kind,'side',x+380,459,100)
    s.text(x+28,516,'평면 / 1:120',10);tree_view(s,kind,'top',x+123,611,120,False)
    _,_,b,p=tree(kind);h,r,bend,n,diam=p
    s.lines(x+252,552,[f'줄기 높이 {h:.2f} m',f'잎 길이 {r:.2f} m / 7장',f'밑동 Ø{diam:.2f} m',f'줄기 상단 X 이동 -{bend:.2f} m','T01과 같은 재질 사용','실루엣 변형안 / 게임 미적용'],11,26)
    s.text(x+26,709,'각 투영은 같은 3D 좌표에서 생성 / 치수는 모델 제안값',9,MUTED)
s.save()

# 04-07: representative islet sheets
for d in ISLETS:
    s=Sheet('ISLET-'+d['code'],d['code']+' / '+d['title'],f"기존 유형 {d['family']} / 치수 기준 {d['id']} / 로컬 정면 -Y / 1:500 평면, 1:700 단면")
    s.panel(48,138,617,598,'평면 / X-Y / 1:500')
    k=isle_top(s,d,355,420,500);r=d['r']
    s.dimh(355-r*k,355+r*k,420+r*.86*1.17*k+37,f"명목 해안 폭 {r*2:.2f} m",420+r*.86*1.17*k)
    s.dimv(420-r*.86*k,420+r*.86*k,355+r*1.17*k+22,f'{r*1.72:.2f} m')
    s.text(70,182,'+Y / 섬 뒤쪽',10);s.line(174,183,174,159,INK,.8)
    s.text(355-r*1.3*k-3,410,'A',9);s.text(355+r*1.3*k+2,410,'A',9)
    s.text(362,420-r*.86*1.17*k-12,'B',9);s.text(362,420+r*.86*1.17*k+12,'B',9)
    s.text(70,682,'-Y / 전면 해안',10);s.scale(410,699,20,500)
    s.text(70,711,'기준 반경과 고도는 현재 코드값 / 소품 배치는 도면 제안',9,MUTED)
    s.panel(683,138,457,170,'A-A / 정면 중앙 지형 단면 / 1:700')
    section(s,d,909,228,'front',700)
    s.panel(683,324,457,170,'B-B / 측면 중앙 지형 단면 / 1:700')
    section(s,d,909,414,'side',700)
    s.panel(683,510,457,226,'표면과 배치 기준')
    s.lines(703,551,d['note'],11,25)
    s.lines(703,636,[f"해안 반경 R={r} / 깊이 반경 0.86R",f"지형 정상 +{d['h']:.2f} / 외곽 수중 -2.70 m",'평면: 48분할 / 5개의 높이 띠','불규칙 해안으로 실제 외곽은 명목 치수와 다름'],10,23)
    s.save();SPECS.append(d)

# 08: main airfield preservation
s=Sheet('MAIN-I00','I01-I09 / 활주로섬 공통 도면','현재 활주로·보급고 위치를 기준으로 지형을 모델링 / 현재 게임 치수 유지 / 평면 1:1000')
s.panel(48,138,630,598,'기준 I01 / 평면 / 1:1000')
cx,cy,k=365,440,2834.645669/3000
for rx,ry,ir,col in [(158,251,.020,BED),(146,237,.018,WET),(142,232,.014,SAND),(130,219,.008,EDGE),(120,207,0,GREEN)]:
    pts=contour(rx,ry,1,0,ir,3.2);s.poly([(cx+x*k,cy-y*k) for x,y in pts],col,INK,.65)
s.rect(cx-12*k,cy-190*k,24*k,380*k,'#263B3D',INK)
for j in range(-8,9):s.rect(cx-.275*k,cy-(j*20+4.5)*k,.55*k,9*k,'#F4F0D0',None)
s.rect(cx-61*k,cy+71*k,50*k,72*k,'#263B3D',INK)
s.rect(cx-82.5*k,cy+73*k,19*k,20*k,ACCENT,INK)
for x,y in [(-86,70),(-80,150),(86,-25),(95,-145)]:
    for i in range(4):tiny_palm(s,cx+(x+math.cos(i*2.4)*8)*k,cy-(y+math.sin(i*2.4)*8)*k,4)
s.rect(cx-75*k,cy-300*k,150*k,63*k,None,ACCENT,.8)
s.rect(cx-75*k,cy+237*k,150*k,63*k,None,ACCENT,.8)
s.text(70,183,'평面 1:3000 / +Y 북쪽',10);s.text(70,680,'주황 영역: 남북 접근 공간 일부 / |Z| < 540 m까지 확보',9,ACCENT)
s.dimh(cx-12*k,cx+12*k,cy+190*k+30,'24.00 m',cy+190*k)
s.dimv(cy-190*k,cy+190*k,cx+170*k,'380.00 m')
s.scale(73,704,100,3000)
s.panel(697,138,443,340,'보존할 좌표와 공통 크기 / Unity 로컬')
s.lines(717,183,['활주로: X=0 / Z=0 / 24 × 380 m','활주로 중심 높이: Y=12.13 m','상부 지형: Y=12.00 m','계류장: (-36, 12.12, -107)','계류장 크기: 50 × 72 m','보급고 기준: (-73, 12, -83)','보급고 바닥: 19 × 20 m','기본 상부 반경: X=120 / Z=207 m','섬별 상부: X=120-126 / Z=207-210 m','해안 반경: 상부 + (26, 30) m'],11,26)
s.panel(697,495,443,241,'해안 높이 띠 / 제작 기준')
for i,(a,b,col) in enumerate([('상부 잔디','+12.00 m',GREEN),('잔디 경사','+8.30 m',EDGE),('건조 모래','+1.15 m',SAND),('젖은 해안','-0.15 m',WET),('수중 바닥','-4.00 m',BED)]):
    s.rect(717,538+i*28,24,14,col,INK);s.text(753,550+i*28,a,11);s.text(1119,550+i*28,b,11,anchor='end')
s.text(717,710,'기존 평탄 활주로와 접근로를 먼저 고정해 제작',10,ACCENT)
s.save()

# 09: nine islands reference catalog + scaled chart
MAIN=[('I01','출발섬','SUNRISE AIRFIELD',0,0,'관제탑'),('I02','정비섬','COPPER WORKS',0,2100,'관제탑'),('I03','표류섬','DRIFTWOOD BAY',-1800,1400,'난파선'),('I04','등대섬','THE LAST LIGHT',900,4400,'등대'),('I05','산호섬','CORAL REST',1700,1100,'관제탑'),('I06','풍차섬','WINDWARD',-1200,3300,'풍차'),('I07','채석섬','QUARRY',-3200,2700,'관제탑'),('I08','관측섬','SKYWATCH',2600,3000,'관측탑'),('I09','온실섬','GREENHOUSE',-1600,5000,'온실')]
s=Sheet('ARCH-09','9개 활주로섬 / 현재 구성 유지','현재 이름·중심 좌표·랜드마크를 모델링 기준으로 정리 / 지도 1:35000 / 배치 변경 없음')
s.panel(48,138,600,598,'현재 주요 섬 위치 / Unity X-Z / 1:35000')
cx,cy,k=346,649,2834.645669/35000
for i in range(-3,4):s.line(cx+i*1000*k,210,cx+i*1000*k,690,LINE,.5)
for i in range(6):s.line(73,cy-i*1000*k,623,cy-i*1000*k,LINE,.5)
for idx,(id,name,en,x,z,landmark) in enumerate(MAIN):
    sx,sy=cx+x*k,cy-z*k;s.poly([(sx+a*k,sy-b*k) for a,b in contour(146,237,1,0,0,3.2)],SAND,INK,.8)
    s.line(sx,sy-190*k,sx,sy+190*k,INK,1.4);s.text(sx+18,sy-2,id+' '+name,10,KRB=True)
s.scale(73,706,1000,35000)
s.text(70,186,'+Z / 북쪽   ·   +X / 동쪽',10)
s.panel(668,138,472,598,'현재 섬별 제작 기준')
s.text(687,189,'ID / 이름',11,KRB=True);s.text(851,189,'중심 (X, Z)',11,KRB=True);s.text(1022,189,'랜드마크',11,KRB=True)
for i,(id,name,en,x,z,lm) in enumerate(MAIN):
    yy=223+i*48;s.line(686,yy+23,1122,yy+23,LINE,.6)
    s.text(687,yy,id+' '+name,11,KRB=True);s.text(851,yy,f'({x}, {z})',10);s.text(1022,yy,lm,11)
    s.text(687,yy+17,en,8,MUTED)
s.lines(687,685,['9개 활주로섬 + 주변 45개 + 경유 18개 = 72개','소형 섬 모델 4종은 기존 63개 섬을 위한 유형 도면'],10,23)
s.save()

# 10: production contract
s=Sheet('BUILD-01','모델링 제작 기준','도면 이후 제작에 사용할 규격 / 이번 작업의 납품은 PDF·SVG·PNG / 게임 미적용')
s.panel(48,138,538,280,'01 / 나무 모델 구조')
s.lines(69,186,['TreeRoot (바닥 중심)','  Trunk / 8각 단면 / 높이 방향 6구간','  Frond_01-07 / 개별 편집 가능한 잎','줄기·잎의 따뜻한 갈색과 짙은 녹색 유지','잎은 두께 또는 닫힌 면으로 제작','T01·T02·T03의 잎 구조와 공용 재질 통일','벌목 파츠와 채집 효과는 후속 기능 검토 대상','현재 환경 모델의 역할을 유지'],12,28)
s.panel(602,138,538,280,'02 / 섬 모델 구조')
s.lines(623,186,['IslandRoot (해수면 기준 중심 / Z=0)','  Terrain_Grass / GrassEdge / DrySand','  Terrain_WetSand / Seabed','  Scenery_Palms / Rocks / Driftwood / Shelter','48분할 × 5높이 띠 / 기존 윤곽 함수 기준','63개 섬의 ID·좌표·반경·회전값을 개별 보존','모델 외형과 저폴리 지형 충돌체를 함께 검토','활주로섬은 72분할과 현재 평탄면을 유지'],12,28)
s.panel(48,434,538,302,'03 / 후속 모델링 검토 항목')
s.lines(69,482,['1. 도면의 앞·옆·위 실루엣과 모델 치수 비교','2. 줄기 밑동이 지형 삼각면에 실제로 닿는지 확인','3. 바다 높이와 젖은 모래의 접합부 확인','4. 전면 접근 해안과 쉼터 보급 공간을 확보','5. 하드한 면과 부드러운 큰 형태의 균형 확인','6. 멀리서도 4가지 섬 유형이 구별되는지 확인','7. 기존 섬 위치·랜드마크·활주로 크기 재확인','8. 추후 적용 전 별도 검토 장면에서 먼저 확인'],12,29)
s.panel(602,434,538,302,'04 / 근거와 이번 제작 범위')
s.lines(623,482,['최신 게임 프로젝트: Desktop/mayday_unity','MaydayModels.cs / Palm 형태와 공용 색상','MaydayArchipelago.cs / 군도 크기와 섬 구성','MaydayArchipelagoGeometry.cs / 지형·유형','MaydayWorldBuilder.cs / 활주로와 시설 좌표','MaydayData.cs / I01-I09 이름과 중심 좌표','README_MAYDAY.md / 현재 게임 플레이 컨셉','형태·치수 변형안은 이 도면 폴더에서만 관리'],11,27)
s.text(623,716,'게임 소스·씬·프리팹·재질을 수정하지 않음',11,ACCENT,KRB=True)
s.save()

# Correct plan captions after final scale choice.
for obj in PAGES[7].d.contents:
    if isinstance(obj,String):obj.text=obj.text.replace('평면 1:1000','평면 1:3000').replace('기준 I01 / 평면 / 1:1000','기준 I01 / 평면 / 1:3000')

pdf=OUT/'MAYDAY_Trees_Islands_Blueprints_v001.pdf'
cv=canvas.Canvas(str(pdf),pagesize=(W,H));cv.setTitle('MAYDAY 나무·섬 모델링 도면 v001');cv.setAuthor('MAYDAY ArtSource')
for p in PAGES:
    renderPDF.draw(p.d,cv,0,0);cv.showPage()
    renderSVG.drawToFile(p.d,str(OUT/'SVG'/f'{p.code}.svg'))
cv.save()
spec={'version':'v001','date':'2026-10-07','purpose':'Blueprint only; not integrated into game','unit':'metre','page_size':'A3 landscape','islet_representatives':ISLETS,'main_islands':MAIN,'tree_variants':{}}
for kind in ['T01','T02','T03']:
    v,f,b,p=tree(kind);spec['tree_variants'][kind]={'status':'proposed geometry','trunk_height':p[0],'leaf_length':p[1],'bend_x':-p[2],'leaf_count':p[3],'base_diameter':p[4],'bounds':b}
(OUT/'modeling_specs.json').write_text(json.dumps(spec,ensure_ascii=False,indent=2),encoding='utf-8')

# Standalone isometric review board; illustrative, no printed dimensional scale.
board=Sheet('OVERVIEW','나무 3종 · 작은 섬 4종','현재 컨셉의 색과 실루엣을 유지한 도면 요약 / 입체 이해를 돕는 참고 투시 / 게임 미적용')
for obj in board.d.contents:
    if isinstance(obj,String) and obj.text=='11 / 10':obj.text='OVERVIEW'
for kind,cx in [('T01',235),('T02',590),('T03',950)]:
    v,f,b,p=tree(kind);draw_mesh(board,v,f,'iso',cx,419,35)
    board.text(cx,464,kind+' / '+{'T01':'기본 야자수','T02':'작은 야자수','T03':'굽은 야자수'}[kind],13,anchor='middle',KRB=True)
    board.text(cx,487,f'줄기 {p[0]:.2f} m / 7방향 잎',10,anchor='middle')
board.line(48,513,1140,513,LINE,.7)
for d,cx in zip(ISLETS,[188,463,738,1013]):
    vs=[(0,0,d['h'])];fs=[];r=d['r'];phase=math.radians(d['rot'])
    for mul,ir,z in [(.5,.035,d['h']),(.66,.055,d['h']*.64),(.82,.075,.5),(1,.085,-.12),(1.17,.085,-2.7)]:
        vs.extend([(x,y,z) for x,y in contour(r,r*.86,mul,phase,ir)])
    for ring,col in enumerate([GREEN,EDGE,SAND,WET,BED]):
        for n in range(48):
            nxt=(n+1)%48
            if ring==0:ids=[0,1+n,1+nxt]
            else:ids=[1+(ring-1)*48+n,1+(ring-1)*48+nxt,1+ring*48+nxt,1+ring*48+n]
            fs.append((ids,col))
    draw_mesh(board,vs,fs,'iso',cx,607,2.25)
    for i in range(d['palms']):
        a=i*math.tau/d['palms']+.17;tx=math.cos(a)*r*.35;ty=math.sin(a)*r*.28
        if d['family']=='Rest' and abs(tx)<r*.26:tx=math.copysign(r*.32,tx)
        v,f,_,_=tree('T01');v=[(x+tx,y+ty,z+d['h']) for x,y,z in v];draw_mesh(board,v,f,'iso',cx,607,2.25)
    for i in range(d['rocks']):
        a=(.17+.69*(i+.5)/d['rocks'])*math.pi;tx=math.cos(a)*r*.59;ty=math.sin(a)*r*.49
        x,y=project((tx,ty,d['h']*.7),'iso');board.poly([(cx+x*2.25+math.cos(j*math.tau/7)*4,607+y*2.25+math.sin(j*math.tau/7)*3) for j in range(7)],ROCK,INK,.3)
    if d['family']=='Driftwood':
        for i in range(4):
            x,y=project((-r*.34+i*2.4,-r*.45+i*.6,1),'iso');board.line(cx+x*2.25,607+y*2.25,cx+x*2.25+7,607+y*2.25+4,WOOD,2)
    if d['family']=='Rest':
        x,y=project((0,r*.23,d['h']),'iso');board.line(cx+x*2.25-3,607+y*2.25,cx+x*2.25-3,607+y*2.25-6,WOOD,1)
        board.poly([(cx+x*2.25-5,607+y*2.25-6),(cx+x*2.25+2,607+y*2.25-8),(cx+x*2.25+7,607+y*2.25-5),(cx+x*2.25,607+y*2.25-3)],'#E0CC9C',INK,.3)
    board.text(cx,708,d['code']+' / '+d['title'],12,anchor='middle',KRB=True)
    board.text(cx,729,f"기준 R={r} m / 높이 {d['h']:.2f} m",9,anchor='middle')
renderSVG.drawToFile(board.d,str(OUT/'SVG'/'OVERVIEW.svg'))
cv=canvas.Canvas(str(OUT/'Review'/'overview_render.pdf'),pagesize=(W,H));renderPDF.draw(board.d,cv,0,0);cv.save()
sources=['README_MAYDAY.md','Assets/MaydayIslands/Runtime/MaydayModels.cs','Assets/MaydayIslands/Runtime/MaydayArchipelago.cs','Assets/MaydayIslands/Runtime/MaydayArchipelagoGeometry.cs','Assets/MaydayIslands/Runtime/MaydayWorldBuilder.cs','Assets/MaydayIslands/Runtime/MaydayData.cs']
(OUT/'Review'/'source_reference_manifest.json').write_text(json.dumps({'purpose':'Read-only reference hashes at blueprint creation; not a pre/post game-change audit','files':{p:hashlib.sha256((GAME/p).read_bytes()).hexdigest() for p in sources}},indent=2),encoding='utf-8')
(OUT/'README_KO.txt').write_text('''MAYDAY 나무·섬 모델링 도면 v001 / 2026-10-07

게임 적용 전 도면 제작만 수행했습니다.
기존 청록 바다, 따뜻한 모래, 로우폴리 야자수와 자유 비행 군도 컨셉을 유지합니다.
Unity 소스, 씬, 프리팹, 재질, 실행 파일은 변경하지 않았습니다. 게임 Play나 빌드를 실행하지 않았습니다.
이번 납품은 모델링 기준 도면입니다. .blend / FBX 모델은 후속 제작 대상입니다.

파일
MAYDAY_Trees_Islands_Blueprints_v001.pdf: A3 가로 10장, 100% 출력 시 표기 축척
Preview/MAYDAY_Environment_Overview.png: 나무 3종과 작은 섬 4종의 참고 투시
Preview/sheet-01~10.png: 모든 PDF 페이지의 미리보기
SVG/: 편집 가능한 벡터 도면 10장과 입체 요약 1장
modeling_specs.json: 단위, 나무 변형 치수, 대표 소형 섬과 9개 주요 섬의 기준값
References/current_game_shore.png: 현재 게임 해안의 원본 참고 이미지 사본
Source/build_blueprints.py: PDF와 SVG 재생성용 Python 소스
Review/source_reference_manifest.json: 읽기 전용 기준 소스의 SHA-256

도면 구성
01 현재 컨셉과 색상
02 T01 기본 야자수: 정면, 측면, 평면
03 T02 작은 야자수, T03 굽은 야자수: 정면, 측면, 평면
04 S01 야자 군락섬 / 현재 C01-04 기준
05 S02 바위 여울섬 / 현재 C01-02 기준
06 S03 표류 해변섬 / 현재 C01-03 기준
07 S04 쉼터섬 / 현재 P01-01 기준
08 활주로섬 공통 치수와 기존 시설 위치
09 현재 I01-I09 좌표와 랜드마크
10 모델 구조와 후속 제작 검토 기준

도면 해석
1 Blender unit = 1 metre. Blender +Z 위, +Y 전방. Unity +Y 위, +Z 전방.
야자수 치수와 잎 형태는 기존 모델을 바탕으로 한 제작 제안입니다.
소형 섬의 반경, 높이, 회전 기반 윤곽은 현재 코드값에서 가져왔습니다.
나무·바위·표류목의 도면 배치는 유형 설명용 제안이며 현재 게임의 난수 배치를 복제한 것이 아닙니다.
명목 해안 치수는 2R과 1.72R입니다. 불규칙한 실제 외곽 치수는 달라질 수 있습니다.
중앙 지형 단면에는 회전 기반 윤곽 함수를 반영했으며 명목 치수를 별도로 표기합니다.
소형 섬 4종은 현재 63개 소형 섬을 위한 모델 유형 기준입니다. 신규 섬을 맵에 추가하지 않았습니다.
벌목·채광·새 자원·제작 시설은 이번 도면 범위에 추가하지 않았습니다.
기존 작은 섬 ID/좌표/보급 위치와 활주로섬의 크기/접근로를 후속 모델링에서도 보존합니다.

재생성
Windows 맑은 고딕 글꼴과 reportlab이 있는 Python에서 Source/build_blueprints.py를 실행합니다.
PNG는 PDF를 Poppler pdftoppm으로 렌더한 파일입니다. 모든 치수는 벡터 좌표 기준입니다.
''',encoding='utf-8')
print(json.dumps({'pdf':str(pdf),'pages':len(PAGES),'svg':len(PAGES)},ensure_ascii=False))

