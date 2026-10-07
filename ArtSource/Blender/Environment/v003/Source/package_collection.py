from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from zipfile import ZipFile,ZIP_DEFLATED
import json,csv,math,sys

R=Path(__file__).resolve().parents[1]
report=json.loads((R/'Review/model_report.json').read_text(encoding='utf-8'))
names={'approved':'확정 원본 4종','forest':'숲섬','sandbar':'모래·자갈 사주','cliff':'절벽·암반','lagoon':'석호·산호 만','linked':'좁은 목으로 연결된 섬','stacks':'분리된 암주 군도','wetland':'수로·습지','tidal':'낮은 여울','inlet':'깊은 만·곶','peaks':'봉우리·분화구'}
font=ImageFont.truetype('C:/Windows/Fonts/malgun.ttf',18);small=ImageFont.truetype('C:/Windows/Fonts/malgun.ttf',16);head=ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf',30)
for index,(family,title) in enumerate(names.items()):
    entries=[e for e in report if e['family']==family];w=320
    im=Image.new('RGB',(w*len(entries)+40,680),'#EDF1E7');draw=ImageDraw.Draw(im)
    draw.text((20,15),f'{index:02d} / {title} · {len(entries)}종',font=head,fill='#173E3C')
    draw.text((20,60),'MAYDAY 작은 섬 v003 · 위: 입체 / 아래: 평면 · 각 모델 개별 확대 · 게임 미적용',font=small,fill='#536B61')
    for j,e in enumerate(entries):
        x=20+j*w
        for y,suffix in [(98,''),(365,'_Top')]:
            pic=Image.open(R/'Preview'/f"{e['code']}{suffix}.png").convert('RGB');pic.thumbnail((310,248));im.paste(pic,(x,y))
        draw.text((x+3,624),e['code']+' '+e['title'],font=font,fill='#173E3C')
        draw.text((x+3,651),f"교목 {e['mature_trees']} · 모델 폭 {e['dimensions_m'][0]:.1f} m",font=small,fill='#536B61')
    im.save(R/'Preview'/f'Family_{index:02d}_{family}.png')

for suffix,filename,title in [('', 'All_54_Islands.png','작은 섬 54종 / 기존 4 + 신규 50'),('_Top','All_54_Top.png','작은 섬 54종 / 해안선 비교')]:
    cols=9;w=300;h=279;rows=6
    im=Image.new('RGB',(cols*w+40,rows*h+115),'#EDF1E7');draw=ImageDraw.Draw(im)
    draw.text((22,16),title,font=head,fill='#173E3C');draw.text((22,62),'MAYDAY v003 · 10가지 지형 계열 · 1종당 Blender + GLB · 게임 미적용',font=font,fill='#536B61')
    for i,e in enumerate(report):
        x=20+i%cols*w;y=104+i//cols*h
        pic=Image.open(R/'Preview'/f"{e['code']}{suffix}.png").convert('RGB');pic.thumbnail((290,232));im.paste(pic,(x,y))
        draw.text((x+2,y+236),e['code']+' '+e['title'],font=small,fill='#173E3C')
    im.save(R/'Preview'/filename)

with (R/'SmallIslands_Catalog.csv').open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.writer(f);w.writerow(['코드','이름','지형 계열','교목 수','육지 조각 수','전체 폭 m','전체 깊이 m','전체 높이 m (수중 받침 포함)','삼각형 수 (배치 포함)','Blender','GLB'])
    for e in report:w.writerow([e['code'],e['title'],names[e['family']],e['mature_trees'],e['land_pieces'],*e['dimensions_m'],e['triangles_instanced'],e['blend'],e['glb']])
readme='''MAYDAY 작은 섬 컬렉션 v003 / 2026-10-07
확정한 v002의 작은 섬 4종 + 신규 작은 섬 50종 = 총 54종.
큰 섬 9종과 식생 원본은 확정된 v002를 계속 사용합니다. 게임 미적용.

새로운 50종은 10계열 × 5종입니다.
S05-S09 숲섬 / S10-S14 모래·자갈 사주 / S15-S19 절벽·암반
S20-S24 석호·산호 만 / S25-S29 연결섬 / S30-S34 분리된 암주 군도
S35-S39 습지 수로 / S40-S44 낮은 여울 / S45-S49 깊은 만·곶 / S50-S54 봉우리·분화구
각 섬은 서로 다른 해안선·육지 조각 배치·고도·식생 배치를 갖습니다.
나무 개수와 재질 색상만 바꾼 복제 모델이 아닙니다.
S01-S04 Blender·GLB·원본 미리보기는 v002 파일 그대로 복사했습니다.

파일 사용
MAYDAY_SmallIslands_54_v003.blend: 54종 편집 라이브러리. 계열별 11개 장면에서 선택.
Models/: 개별 Blender 54개. Exports/: 개별 GLB 54개.
Preview/All_54_Islands.png: 54종 전체 입체 비교.
Preview/All_54_Top.png: 54종 전체 해안선 비교.
Preview/Family_*.png: 각 계열의 입체·평면 비교, 11장.
SmallIslands_Catalog.csv: 이름·분류·크기·식생 수·삼각형 수·파일 경로.
Review/: 닫힌 지형 메시와 GLB 재가져오기 검사, 확정 원본 보존 검사.
Source/: 생성 코드와 전체 좌표 geometry.json.

단위와 범위
Blender +Z 위 / GLB +Y 위 / 1 unit = 1 m.
섬은 해수면 중심 피벗. 전체 라이브러리의 격자 배치는 모델 검토용.
여러 암주로 구성된 한 섬 모델은 하나의 코드 안에 여러 닫힌 지형 조각을 포함합니다.
습지 물길은 해수면 아래로 파인 지형입니다. GLB에 물 셰이더를 포함하지 않습니다.
바다 미리보기 평면과 카메라는 GLB 내보내기에서 제외합니다.
재질은 로우폴리 색상 기반이며, 야자·활엽·해안수와 관목·어린나무를 지형에 맞춰 사용합니다.
작은 섬에는 활주로와 사람이 거주하는 시설을 추가하지 않았습니다.
LOD·충돌·수심·착수·보행·게임 성능 검증은 아직 하지 않았습니다.
게임 코드·씬·프리팹·진행 시스템에는 적용하지 않았습니다.

재생성
Blender 5.1: design_50.py → build_islets.py → verify_library.py.
Python(Pillow): package_collection.py.
최초 설계와 확정 4종 복사는 옆 v002 폴더를 사용합니다.
현재 geometry.json은 54종의 지형과 식생 좌표를 모두 포함합니다.
'''
(R/'README_KO.txt').write_text(readme,encoding='utf-8')
if '--preview-only' not in sys.argv:
    with ZipFile(R.parent/'MAYDAY_SmallIslands_54_v003.zip','w',ZIP_DEFLATED) as z:
        for p in sorted(R.rglob('*')):
            if p.is_file() and p.suffix not in ['.blend1','.log'] and '__pycache__' not in p.parts:z.write(p,p.relative_to(R.parent))
print('COLLECTION_PACKAGED' if '--preview-only' not in sys.argv else 'PREVIEWS_READY',len(report))
