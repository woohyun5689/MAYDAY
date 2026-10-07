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
        self.text(48,781,'도면 검토용 v003  |  2026-10-07  |  단위 m  |  게임 미적용',10,INK,KRB=True)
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

def contour(rx,ry,mul=1,phase=0,irr=.085,exponent=2.25,bay=False):
    arr=[]
    for n in range(48):
        a=n*math.tau/48;var=1+irr*(.65*math.sin(3*a+phase)+.35*math.cos(5*a-phase))
        if bay and mul>.66:
            delta=math.atan2(math.sin(a+math.pi/2),math.cos(a+math.pi/2))
            depth=.12 if mul<1 else .22
            var*=1-depth*math.exp(-(delta/.42)**2)
        power=lambda v:math.copysign(abs(v)**(2/exponent),v)
        arr.append((power(math.cos(a))*rx*mul*var,power(math.sin(a))*ry*mul*var))
    return arr

