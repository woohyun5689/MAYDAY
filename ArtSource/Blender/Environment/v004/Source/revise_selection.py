from pathlib import Path
import sys,json,copy
sys.path.insert(0,str(Path(__file__).resolve().parent))
import terrain_defs as t
R=Path(__file__).resolve().parents[1]
old=json.loads((R.parent/'v003/Source/geometry.json').read_text(encoding='utf-8'))
REMOVED={'S22':('S20','낮은 호 모양 해안과 식생 배치가 겹침'),'S27':('S01','두 숲 덩어리를 가는 목으로 잇는 구성이 겹침'),'S28':('S26','굽은 연결부와 양끝 숲 덩어리가 겹침'),'S31':('S02','세 개의 분리된 암주 구성이 겹침'),'S47':('S46','깊고 좁은 U자 만과 양쪽 곶 구성이 겹침')}
changes={
 'S09':('갈래잎 숲섬',[[(-37,-21),(-29,-32),(-9,-30),(3,-19),(29,-28),(35,-20),(11,-9),(39,-1),(38,8),(10,5),(25,27),(15,34),(-5,13),(-26,19),(-39,6)]],'대칭 별 모양을 한쪽으로 갈라진 잎형 해안으로 변경'),
 'S14':('부채꼬리 사주',[[(-40,-25),(-25,-28),(-5,-17),(11,-12),(36,-22),(43,-14),(20,-3),(44,6),(38,15),(14,7),(14,30),(5,34),(-1,9),(-21,-2),(-40,-12)]],'가늘고 긴 사선을 넓은 퇴적부와 세 갈래 사주 끝단으로 변경'),
 'S20':('낮은 돌출곶 만섬',[[(-42,-16),(-41,5),(-25,25),(-1,31),(16,22),(35,27),(44,16),(26,11),(14,7),(4,18),(-12,17),(-24,4),(-23,-16),(-31,-23)]],'균일한 초승달 폭을 없애고 안쪽 곶과 낮은 서쪽 해변으로 구분'),
 'S23':('엇갈린 두 만섬',[t.arc(-15,6,26,25,12,242,11,52),[(3,-13),(15,-18),(30,-9),(41,6),(34,15),(22,5),(9,-1)]],'큰 활과 작은 타원 조합을 서로 엇갈린 두 해안과 좁은 수로로 변경'),
 'S24':('쐐기곶 석호섬',[[(-39,-25),(-43,-2),(-31,27),(-6,35),(23,29),(38,11),(25,1),(10,18),(-11,21),(-25,4),(-20,-12),(-10,-22),(-17,-28)],t.oval(29,-26,8,6,8,.5),t.oval(44,-12,4,5,7,1)],'대칭 고리를 비대칭 쐐기 곶과 바깥쪽 두 위성 섬으로 변경'),
 'S33':('갈라진 암벽 군도',[[(-40,-17),(-29,-22),(-21,9),(-27,19),(-35,7)],[(-17,-12),(-9,-15),(-3,19),(-11,29),(-17,12)],[(2,-27),(11,-31),(18,1),(11,13),(5,0)],[(22,-13),(32,-16),(39,11),(30,20),(25,7)],[(32,27),(41,21),(47,27),(44,35),(36,36)]],'비슷한 원기둥 다섯 개를 길쭉한 절리 암벽 네 줄과 낮은 암초로 변경'),
 'S38':('굽은 횡단 물길섬',None,'직선으로 갈라진 지형을 굽은 물길과 넓은 서쪽 습지로 변경'),
 'S40':('깎인 돌판 여울',[[(-43,-12),(-36,-22),(-14,-26),(-6,-17),(9,-20),(17,-7),(9,2),(18,15),(6,23),(-5,13),(-21,20),(-39,12),(-31,-1)],t.oval(33,-15,8,5,8,1)],'세 개의 비슷한 돌판을 홈이 파인 큰 여울과 작은 곁여울로 변경'),
 'S44':('빗살 산호 여울',[[(-42,-20),(-19,-22),(-7,-13),(11,-20),(34,-13),(40,-1),(25,2),(19,-7),(5,-5),(6,17),(-3,23),(-8,2),(-21,3),(-25,20),(-37,15),(-30,-3),(-42,-7)]],'낮은 C자 고리를 세 개의 돌출부가 있는 빗살 산호대 형태로 변경')
}
original_height=t.height
def revised_height(d,x,y,p,part):
    c=d['code'];edge=t.dist(x,y,p)
    if c=='S33':
        z=[24,31,18,26,5][part]+.6*t.math.sin(y*.19+part)
        return -.18+(z+.18)*min(1,edge/1.3)
    if c=='S38':
        z=2.7+6*t.g(x,y,-23,17,24,13)
        creek=abs(y-(-3+7*t.math.sin(x*.10)+.10*x))
        z=min(z,-.85+max(0,creek-1.9)*1.65)
        return -.18+(z+.18)*min(1,edge/7)
    if c=='S40':
        z=.8+.4*t.math.cos(x*.08)+.18*t.math.sin(y*.2)
        if part==0:z=min(z,-.3+abs(y-.35*x-1)*.42)
        return -.18+(z+.18)*min(1,edge/3)
    return original_height(d,x,y,p,part)
t.height=revised_height
assets=[]
for src in old['islands']:
    code=src['code']
    if code in REMOVED:continue
    d=copy.deepcopy(src)
    if code in changes:
        name,polys,reason=changes[code];d['title']=name
        if polys:d['polys']=polys
        t.make_mesh(d);t.populate(d);d['revision_note']=reason;d['source']='v004 refined geometry'
        print('REFINED',code,name,flush=True)
    else:d['source']='v003 file preserved'
    assets.append(d)
assert len(assets)==49
data={**old,'version':'v004','scope':'49 small islands: remove 5 overlaps, refine 9; game not integrated','islands':assets,'removed':REMOVED,'refined':list(changes)}
(R/'Source/geometry.json').write_text(json.dumps(data,ensure_ascii=False),encoding='utf-8')
(R/'Review').mkdir(exist_ok=True)
change_report={'previous_total':54,'current_total':49,'removed':[{'code':code,'similar_to':pair[0],'reason':pair[1]} for code,pair in REMOVED.items()],'refined':[{'code':code,'name':v[0],'change':v[2]} for code,v in changes.items()],'preserved':40,'historical_versions_retained':True}
(R/'Review/selection_changes.json').write_text(json.dumps(change_report,ensure_ascii=False,indent=2),encoding='utf-8')
print('SELECTION_COMPLETE',len(assets),flush=True)
