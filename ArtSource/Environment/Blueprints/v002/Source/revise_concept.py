from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
dest=ROOT/'v002'
src=(ROOT/'v001/Source/build_blueprints.py').read_text(encoding='utf-8-sig')
replacements={
 'v001':'v002',
 '현재 컨셉을 유지하는 환경 아트 설계 / 정밀 치수 도면과 모델링 변형안':'주요 섬: 과거 거주 흔적 / 작은 섬: 자연 해안 / 출발섬만 폐활주로 / 설정 개정본',
 '01 / 현재 게임에서 확인한 형태':'01 / 기존 게임 색감 참고 / 아래 설정으로 개정',
 '02 / 유지할 디자인 기준':'02 / 확정한 섬 설정',
 '낮고 넓은 섬, 큰 면이 읽히는 로우폴리':'주요 섬: 사람이 떠난 시설과 생활 흔적',
 '야자수의 가는 줄기와 7방향 잎 실루엣':'작은 섬: 자연 해변·야자·바위·표류물',
 '따뜻한 오후 조명과 단순한 재질':'출발섬에만 폐활주로 / 나머지는 수상 접근',
 '활주로섬 9개 + 주변 45개 + 경유 18개':'주요 섬 9개 + 주변 45개 + 경유 18개',
 '치수 변형과 제작 규격은 후속 모델링 제안':'보급: 난파선·표류 화물·버려진 야영 흔적',
 '섬 위치·게임 진행·보급 흐름은 현재 기준':'평화로운 무인도 / 로우폴리 색감 유지',
 'I01-I09 활주로섬 공통 규격과 현재 좌표 / 제작 체크리스트':'I01 폐활주로 / I02-I09 거주 흔적 / 착수·해안 접근 / 제작 기준',
 '실측 기준: 최신 mayday_unity 코드와 ArchipelagoReview 이미지. 기술 도면의 명목 치수와 변형안은 명확히 구분합니다.':'치수와 색상은 기존 게임 참고. 이번 설정이 이전 도면의 공통 활주로·정돈된 보급고 설정을 대체합니다.',
 "'title':'쉼터섬'":"'title':'버려진 야영섬'",
 '기존 돛천 쉼터와 낮은 벤치 유지':'처진 돛천·기운 기둥·낡은 상자 흔적',
 '기존 보급 위치와 남쪽 접근 공간을 확보':'만에 착수 후 해변을 따라 야영 흔적으로 이동',
 '기존 야자 군락 유형의 실루엣을 유지':'자연 군락 / 건물과 인공 포장 없음',
 '낮은 해안과 모래 띠가 이어지는 외형':'낮은 만과 완만한 해변으로 수상 접근',
 '바위는 둥근 덩어리와 큰 면으로 표현':'진입 만의 중앙을 비워 바위를 뒤쪽에 배치',
 '표류목은 해변 앞쪽, 보행 면을 가리지 않음':'표류목·화물은 접근 동선 옆 해변에 배치',
 '기준 반경과 고도는 현재 코드값 / 소품 배치는 도면 제안':'규모는 기존 코드 참고 / 만·소품·접근은 설정 제안',
 '불규칙 해안으로 실제 외곽은 명목 치수와 다름':'만을 파낸 해안 형상 제안 / 실제 치수는 후속 확정',
 '기존 유형 {d[\'family\']} / 치수 기준':'유형 {d[\'family\']} / 규모 참고',
 '9개 활주로섬 / 현재 구성 유지':'주요 섬 9개 / 과거 거주 흔적',
 '현재 이름·중심 좌표·랜드마크를 모델링 기준으로 정리 / 지도 1:35000 / 배치 변경 없음':'이름과 중심 좌표는 유지 / I01만 폐활주로 / I02-I09는 수상 접근과 버려진 시설 / 지도 1:35000',
 '현재 섬별 제작 기준':'섬별 과거 흔적 / 설정 개정',
 '9개 활주로섬 + 주변 45개 + 경유 18개 = 72개':'주요 섬 9개 + 주변 45개 + 경유 18개 = 72개',
 '소형 섬 모델 4종은 기존 63개 섬을 위한 유형 도면':'선형 표식: I01 폐활주로 / 원형 표식: 수상 접근',
 '48분할 × 5높이 띠 / 기존 윤곽 함수 기준':'48분할 × 5높이 띠 / 전면에 자연 만 제안',
 '63개 섬의 ID·좌표·반경·회전값을 개별 보존':'63개 섬의 ID·좌표와 기존 규모를 설계 기준으로 사용',
 '활주로섬은 72분할과 현재 평탄면을 유지':'I01 폐활주로만 유지 / 나머지는 자연 지형과 유적',
 '4. 전면 접근 해안과 쉼터 보급 공간을 확보':'4. 착수 수역과 해안 이동 길에서 장애물 배제',
 '7. 기존 섬 위치·랜드마크·활주로 크기 재확인':'7. 주요 섬의 거주 흔적과 작은 섬의 자연성 구분',
 '8. 추후 적용 전 별도 검토 장면에서 먼저 확인':'8. 난파선·표류 화물·버려진 야영지의 보급 표현',
 'README_MAYDAY.md / 현재 게임 플레이 컨셉':'CONCEPT_KO.txt / 이번 사용자 지정 설정 우선',
 '현재 컨셉의 색과 실루엣을 유지한 도면 요약 / 입체 이해를 돕는 참고 투시 / 게임 미적용':'자연 해안·수상 접근·버려진 야영 흔적 / 주요 섬에는 과거 거주 흔적 / 게임 미적용',
 'S04 쉼터':'S04 버려진 야영',
}
for old,new in replacements.items():src=src.replace(old,new)

# Proposed bays use the previous nominal size, but carve a shallow southern inlet.
src=src.replace('def contour(rx,ry,mul=1,phase=0,irr=.085,exponent=2.25):','def contour(rx,ry,mul=1,phase=0,irr=.085,exponent=2.25,bay=False):')
src=src.replace('power=lambda v:math.copysign(abs(v)**(2/exponent),v)', '''if bay and mul>.66:
            delta=math.atan2(math.sin(a+math.pi/2),math.cos(a+math.pi/2))
            depth=.12 if mul<1 else .22
            var*=1-depth*math.exp(-(delta/.42)**2)
        power=lambda v:math.copysign(abs(v)**(2/exponent),v)''')
src=src.replace('contour(r,r*.86,mul,phase,irr)','contour(r,r*.86,mul,phase,irr,bay=True)')
src=src.replace('contour(r,r*.86,mul,phase,ir)','contour(r,r*.86,mul,phase,ir,bay=True)')
src=src.replace('s.line(cx-r*1.3*k,cy,cx+r*1.3*k,cy,LINE,.5,[4,4]);', '''s.line(cx,cy+r*1.06*k,cx,cy+r*.50*k,SEA,1.5)
    s.poly([(cx,cy+r*.50*k),(cx-5,cy+r*.50*k+10),(cx+5,cy+r*.50*k+10)],SEA,None)
    s.text(cx+10,cy+r*.74*k,'해안 진입',9,SEA)
    s.line(cx-r*1.3*k,cy,cx+r*1.3*k,cy,LINE,.5,[4,4]);''')
src=src.replace("'A-A / 정면 중앙 지형 단면 / 1:700'","'A-A / 중앙 지형 단면 / 1:700'")
src=src.replace("'B-B / 측면 중앙 지형 단면 / 1:700'","'B-B / 만을 지나는 단면 / 1:700'")
src=src.replace('profiles[sign]=[(cx+sign*r*x*(1+ir*(.65*math.sin(3*a+phase)+.35*math.cos(5*a-phase)))*k,cy-y*k) for x,y,ir in zip(xs,ys,irr)]', '''profiles[sign]=[]
        for x,y,ir in zip(xs,ys,irr):
            delta=math.atan2(math.sin(a+math.pi/2),math.cos(a+math.pi/2))
            depth=.12 if x<1 else .22
            inlet=1-depth*math.exp(-(delta/.42)**2) if x>.66 else 1
            profiles[sign].append((cx+sign*r*x*(1+ir*(.65*math.sin(3*a+phase)+.35*math.cos(5*a-phase)))*inlet*k,cy-y*k))''')
src=src.replace("s.rect(cx-1.95*k,cy-(r*.23+1.65)*k,3.9*k,2.5*k,'#E0CC9C',INK,.5)","s.poly([(cx-1.95*k,cy-(r*.23+1.65)*k),(cx+1.95*k,cy-(r*.23+1.45)*k),(cx+.3*k,cy-(r*.23+.5)*k),(cx+1.2*k,cy-(r*.23-.85)*k),(cx-1.95*k,cy-(r*.23-.85)*k)],'#BAAF8A',INK,.5)")
src=src.replace("s.rect(cx-1.225*k,cy-(r*.23+1.325)*k,2.45*k,.45*k,WOOD,INK,.5)","s.rect(cx-1.8*k,cy-r*.14*k,1.2*k,.8*k,WOOD,INK,.5)")
src=src.replace("s.rect(cx-r*.20*k,cy+r*.06*k,r*.40*k,r*.25*k,None,ACCENT,.9)","s.rect(cx-r*.20*k,cy+r*.06*k,r*.40*k,r*.25*k,None,ACCENT,.9)\n            s.text(cx+r*.22*k,cy+r*.15*k,'야영 보급 흔적',8,ACCENT)")

start=src.index('# 08: main airfield preservation')
end=src.index('# 09: nine islands reference catalog',start)
src=src[:start]+'''# 08: the only retained airstrip, and the new access/supply language.
s=Sheet('MAIN-I01','I01 폐활주로 / 군도 접근·보급 설정','출발섬에만 오래된 활주로 유지 / 다른 주요 섬과 작은 섬은 만에 착수 후 해안 접근 / 게임 미적용')
s.panel(48,138,520,598,'I01 / 버려진 비행장 / 평면 1:3000')
cx,cy,k=290,434,2834.645669/3000
for rx,ry,ir,col in [(158,251,.020,BED),(146,237,.018,WET),(142,232,.014,SAND),(130,219,.008,EDGE),(120,207,0,GREEN)]:
    pts=contour(rx,ry,1,0,ir,3.2);s.poly([(cx+x*k,cy-y*k) for x,y in pts],col,INK,.65)
s.rect(cx-12*k,cy-190*k,24*k,380*k,'#657069',INK)
for j in [-7,-4,0,3,6]:s.rect(cx-.4*k,cy-(j*20+4.5)*k,.8*k,6*k,'#C6C8AE',None)
for j in range(-8,9,2):
    yy=cy+j*20*k;s.line(cx-12*k,yy,cx-2*k,yy+7,INK,.6);s.line(cx-2*k,yy+7,cx+8*k,yy+2,INK,.6)
    for side in [-1,1]:s.poly([(cx+side*12*k,yy),(cx+side*8*k,yy+4),(cx+side*12*k,yy+10)],GREEN,None)
# Collapsed hangar remnants, no maintained apron or warehouse.
s.poly([(cx-82*k,cy+76*k),(cx-64*k,cy+76*k),(cx-70*k,cy+85*k),(cx-81*k,cy+93*k)],'#857B65',INK)
s.line(cx-82*k,cy+76*k,cx-82*k,cy+96*k,WOOD,2)
for x,y in [(-86,70),(-80,150),(86,-25),(95,-145)]:
    for i in range(4):tiny_palm(s,cx+(x+math.cos(i*2.4)*8)*k,cy-(y+math.sin(i*2.4)*8)*k,4)
s.dimv(cy-190*k,cy+190*k,cx+160*k,'380 m')
s.text(70,686,'기존 24 × 380 m를 초기 기준으로 사용',10)
s.text(70,710,'희미한 표식·균열·가장자리 풀 / 이륙 구간은 확보',10,ACCENT)
s.panel(589,138,551,265,'접근 흐름 / 주요 섬 I02-I09 + 작은 섬')
for x,t in [(620,'잔잔한 만'),(800,'착수·정차'),(980,'해안 이동')]:
    s.rect(x,194,132,47,'#E2EEE7',INK,.7);s.text(x+66,223,t,12,anchor='middle',KRB=True)
for x in [760,940]:
    s.line(x,217,x+31,217,SEA,1.4);s.poly([(x+31,217),(x+23,212),(x+23,222)],SEA,None)
s.lines(611,281,['바위 여울과 산호는 진입 수역 옆으로 배치','물가에서 낮은 모래 경사를 따라 섬 안쪽으로 이동','야자 군락은 진입 길과 비행기 정차 수역을 가리지 않음','정확한 수심·정차 폭·접근 경사는 후속 게임 적용 시 검증'],11,27)
s.panel(589,420,551,316,'보급품의 출처 / 관리된 창고 대신 발견하는 흔적')
s.lines(611,466,['난파선: 파손된 선체 주변에 남은 화물','표류 화물: 해변 가장자리의 낡은 상자와 용기','버려진 야영지: 처진 천막·꺼진 화덕·남겨진 짐','주요 섬: 오래된 시설 잔해 속에서 발견하는 물자','작은 섬: 일부 해변과 야영 흔적에 드물게 남은 물자'],12,33)
s.lines(611,656,['사람·작동 중인 시설·정돈된 보급고 표현 제외','기존 아이템 종류를 기준으로 시각적 출처를 변경','실제 보급량·상호작용·착수 규칙은 이번에 변경하지 않음'],10,23)
s.save()

'''+src[end:]
for old,new in [('0,0,\'관제탑\'','0,0,\'폐비행장\''),('0,2100,\'관제탑\'','0,2100,\'정비소 잔해\''),('900,4400,\'등대\'','900,4400,\'버려진 등대\''),('1700,1100,\'관제탑\'','1700,1100,\'옛 부두 흔적\''),('-1200,3300,\'풍차\'','-1200,3300,\'낡은 풍차\''),('-3200,2700,\'관제탑\'','-3200,2700,\'채석장 흔적\''),('2600,3000,\'관측탑\'','2600,3000,\'폐관측소\''),('-1600,5000,\'온실\'','-1600,5000,\'무너진 온실\'')]:src=src.replace(old,new)
src=src.replace("s.line(sx,sy-190*k,sx,sy+190*k,INK,1.4);s.text(sx+18,sy-2,id+' '+name,10,KRB=True)","if idx==0:s.line(sx,sy-190*k,sx,sy+190*k,INK,1.4)\n    else:s.circle(sx,sy+8,3,None,SEA,1)\n    s.text(sx+18,sy-2,id+' '+name,10,KRB=True)")
src=src.replace("'current_game_shore.png'","'current_game_shore.png'")
src=src.replace("'islet_representatives':ISLETS", "'concept':{'major_islands':'uninhabited with former settlement remnants','small_islands':'natural coast, palms, rocks, driftwood; occasional abandoned camp','runway_islands':['I01'],'access':'sheltered water landing then shore traversal','supplies':['wrecks','washed-up cargo','abandoned camps'],'status':'design only; not applied to game'},'geometry_status':'nominal size from existing game; proposed inlet modification','islet_representatives':ISLETS")
readme_start=src.index("(OUT/'README_KO.txt').write_text(")
src=src[:readme_start]+'''(OUT/'README_KO.txt').write_text("MAYDAY 환경 도면 v002 - 설정 개정\\n\\n이 버전은 v001의 공통 활주로·정돈된 보급고 기준을 대체합니다.\\n확정 설정은 CONCEPT_KO.txt를 참고하세요.\\n게임 미적용. PDF 10장, SVG 11장, 나무 3종·작은 섬 4종 도면과 주요 섬별 설정을 포함합니다.\\n기존 게임의 색상·규모·좌표는 참고하고 만의 윤곽과 폐시설·보급 표현은 새 설계로 구분했습니다.\\n나무 도면은 v001 기준을 유지합니다. 정확한 수심과 접근 가능성은 후속 게임 적용 시 검증합니다.\\n",encoding='utf-8')
print(json.dumps({'pdf':str(pdf),'pages':len(PAGES),'svg':11},ensure_ascii=False))
'''
(dest/'Source/build_blueprints.py').write_text(src,encoding='utf-8')
concept='''MAYDAY 섬 설정 / v002 / 2026-10-07
상태: 사용자 지정 설정 반영. 도면과 모델링 기준만 수정. 게임 미적용.
이 설정은 v001의 모든 주요 섬에 활주로와 정돈된 보급고를 유지한다는 기준을 대체한다.

세계관
현재 섬에는 거주자가 없다. 주요 섬은 과거 사람들의 생활과 활동 흔적을 담는다.
작은 섬은 자연 해변, 야자 군락, 바위, 표류물을 중심으로 한다.
작은 섬 전체에 건물이나 야영장을 반복하지 않는다. 일부에만 떠밀려온 화물과 임시 야영 흔적을 둔다.
밝은 청록 바다, 따뜻한 모래, 올리브 녹색, 로우폴리 형태, 따뜻한 오후 분위기를 유지한다.
폐허는 세월의 흔적을 보여 주되 공포나 폐허 도시 분위기로 확대하지 않는다.

접근과 활주로
출발섬 I01 한 곳에만 과거 비행장의 폐활주로를 남긴다.
희미한 표식, 균열, 가장자리 풀, 무너진 격납고 흔적으로 표현한다.
초기 도면은 기존 24 × 380m 규모를 참고한다. 이륙을 위한 중심 구간과 진입 공간은 확보한다.
I02-I09와 모든 작은 섬은 잔잔한 만에 착수·정차한 뒤 해안으로 이동하는 방향이다.
바위와 산호는 진입 수역 옆에, 야자 군락은 해안 보행 길 바깥에 배치한다.
정확한 수심, 기체 정차 폭, 경사, 충돌, 수상 이륙 가능성은 후속 적용 단계에서 검증한다.

주요 섬 9개
I01 출발섬: 폐비행장, 낡은 활주로, 격납고 골조와 남겨진 짐.
I02 정비섬: 정비소 바닥과 벽 잔해, 녹슨 설비, 작업 흔적. 활주로 없음.
I03 표류섬: 난파선, 선체 잔해, 해안에 흩어진 화물. 활주로 없음.
I04 등대섬: 버려진 등대와 무너진 관리 시설. 활주로 없음.
I05 산호섬: 자연 산호 해안과 옛 부두의 말뚝·생활 흔적. 활주로 없음.
I06 풍차섬: 낡은 풍차와 경작지 흔적. 활주로 없음.
I07 채석섬: 채석 절단면, 옛 작업터와 장비 잔해. 활주로 없음.
I08 관측섬: 폐관측소, 녹슨 안테나와 장비 흔적. 활주로 없음.
I09 온실섬: 무너진 온실 틀과 식물에 덮인 재배 흔적. 활주로 없음.
이름과 중심 좌표는 기존 군도를 기준으로 유지한다. 새 주민이나 운영 시설을 추가하지 않는다.

작은 섬 4가지 유형
S01 야자 군락섬: 자연 해변과 야자 군락. 건물 없음.
S02 바위 여울섬: 해안 바위가 특징. 만의 중앙 진입 공간은 비운다.
S03 표류 해변섬: 표류목, 해변에 밀려온 화물, 난파 잔해의 흔적.
S04 버려진 야영섬: 일부 작은 섬에만 임시 야영의 흔적. 처진 돛천, 기운 기둥, 꺼진 화덕, 남겨진 짐.
작은 섬에는 활주로, 관제탑, 정비소, 정돈된 보급고를 두지 않는다.
주변 45개와 경유 18개의 기존 규모와 위치를 기준으로 모델링 유형을 적용할 계획이다.
평면의 남쪽 만과 진입 화살표는 설계 제안이다. 현재 게임에 구현된 접근 가능성의 검증 결과가 아니다.

보급 표현
난파선 내부·주변 화물, 해변 표류 상자, 버려진 야영지의 남겨진 짐에서 물자를 발견한다.
주요 섬에서는 오래된 시설 잔해도 물자의 출처가 된다.
해변 모든 곳에 물자를 규칙적으로 배치하지 않는다. 자연 공간과 발견 지점을 구분한다.
기존 아이템 종류를 기준으로 외형과 발견 맥락을 정리한다.
이번에는 게임의 보급량, 아이템 ID, 제작법, 수리, 저장, 진행 조건을 변경하지 않는다.

파일
MAYDAY_Trees_Islands_Blueprints_v002.pdf: A3 가로 도면 10장.
SVG/: 편집용 도면 10장과 참고 투시 1장.
Preview/: 도면 PNG와 입체 요약 PNG.
modeling_specs.json: 설계 상태, 규모 참고값, 섬 목록과 나무 치수.
Source/build_blueprints.py: 재생성 소스.
v001은 이전 도면 기록으로 보관한다. 이후 환경 제작의 최신 기준은 v002다.
'''
(dest/'CONCEPT_KO.txt').write_text(concept,encoding='utf-8')
print(dest)
