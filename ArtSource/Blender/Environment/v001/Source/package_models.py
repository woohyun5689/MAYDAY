from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from zipfile import ZipFile,ZIP_DEFLATED
import json,math
ROOT=Path(__file__).resolve().parents[1]
report=json.loads((ROOT/'Review'/'model_report.json').read_text(encoding='utf-8'))
font=ImageFont.truetype('C:/Windows/Fonts/malgun.ttf',23)
heading=ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf',34)
small=ImageFont.truetype('C:/Windows/Fonts/malgun.ttf',19)
for name,title,entries,cols in [('Vegetation','나무 4계열 + 관목·어린나무',[e for e in report if e['code'][0] not in 'SI'],3),('SmallIslands','작은 섬 4종 / 지형과 혼합 식생',[e for e in report if e['code'][0]=='S'],2),('MajorIslands','주요 섬 9종 / 과거 거주 흔적',[e for e in report if e['code'][0]=='I'],3)]:
    w=480;h=425;rows=math.ceil(len(entries)/cols)
    im=Image.new('RGB',(w*cols+40,h*rows+125),'#EDF1E7');draw=ImageDraw.Draw(im)
    draw.text((24,18),title,font=heading,fill='#173E3C');draw.text((24,68),'MAYDAY · 모델 v001 · 게임 미적용 · 각 모델은 개별 확대 표시',font=small,fill='#536B61')
    for idx,e in enumerate(entries):
        x=20+idx%cols*w;y=110+idx//cols*h
        pic=Image.open(ROOT/'Preview'/f"{e['code']}.png").convert('RGBA');pic.thumbnail((460,368))
        im.paste(pic,(x+(460-pic.width)//2,y),pic)
        draw.text((x+10,y+371),e['code']+'  '+e['title'],font=font,fill='#173E3C')
        dims=e['dimensions_m'];draw.text((x+10,y+403),f"폭 {dims[0]:.1f} × 깊이 {dims[1]:.1f} × 높이 {dims[2]:.1f} m",font=small,fill='#536B61')
    im.save(ROOT/'Preview'/f'{name}_Overview.png')

readme='''MAYDAY 환경 모델 v001 / 2026-10-07
도면 v004 기준. 게임 프로젝트에는 적용하지 않았습니다.

구성
- 나무 4계열: P01 해안 야자수, B01 둥근 활엽수, B02 키 큰 활엽수, W01 휜 해안수
- 하층 2종: U01 관목 군락, U02 활엽수 어린나무
- 작은 섬 4종: S01 숲, S02 암반, S03 모래·자갈, S04 만과 야영 흔적
- 주요 섬 9종: I01-I09. 폐활주로는 I01에만 존재합니다.

열기
MAYDAY_Environment_v001.blend: 3개 장면으로 나눈 전체 편집 라이브러리.
01_Vegetation / 02_SmallIslands / 03_MajorIslands 장면을 선택하세요.
라이브러리의 격자 배치는 모델 비교용이며 게임 월드 좌표가 아닙니다.
Models/: 모델별 Blender 원본 19개. 각 파일에 미리보기 카메라가 있습니다.
Exports/: 모델별 GLB 19개. 미리보기 바다와 카메라는 제외했습니다.
Preview/: 실제 모델 렌더 19장과 종류별 모음 이미지 3장.
Review/: 메시 통계와 GLB 재가져오기 검사 결과.
Source/: 재생성 스크립트와 도면에서 추출한 geometry.json.

설정과 모델링
1 unit = 1 metre. Blender +Z 위, GLB +Y 위.
나무 피벗은 밑동, 섬 피벗은 해수면 기준 중심입니다.
지형과 나무는 개별 오브젝트이고, 반복 식생은 같은 메시 데이터를 공유합니다.
섬 지형은 밑면까지 닫혀 있습니다. 야자 잎과 천·폐포장은 양면 재질의 면입니다.
작은 섬 교목 수: S01 72, S02 0, S03 5, S04 48. 관목과 어린나무는 별도입니다.
주요 섬 모델은 도면의 비율안을 입체화한 1차 모델이며, 기존 게임 지형 복제본이 아닙니다.
주요 섬의 원래 중심 좌표는 Source/geometry.json에 참고값으로 보관했습니다.
폐활주로는 지형을 따라 갈라진 포장 흔적이며 사용 가능한 비행장으로 검증하지 않았습니다.
청록 바다, 올리브 계열 식생과 로우폴리 형태를 유지했습니다.

제작 단계
충돌 메시, LOD, 식생 흔들림, 실제 수심·비행·보행 경로 검증은 아직 하지 않았습니다.
게임 씬, 프리팹, 코드, 보급·진행 시스템은 수정하지 않았습니다.
외부 텍스처 없이 재질 색상으로 구성되어 GLB와 Blender 파일만으로 열 수 있습니다.

재생성
Blender 5.1에서 Source/build_models.py 실행.
그 후 Source/verify_exports.py 실행으로 GLB 검사 및 전체 라이브러리 생성.
Python(Pillow)에서 Source/package_models.py 실행으로 미리보기 모음과 ZIP 생성.
prepare_geometry.py는 원래 프로젝트의 도면 v004가 있을 때만 필요합니다.
'''
(ROOT/'README_KO.txt').write_text(readme,encoding='utf-8')
with ZipFile(ROOT.parent/'MAYDAY_Environment_Models_v001.zip','w',ZIP_DEFLATED) as z:
    for p in sorted(ROOT.rglob('*')):
        if p.is_file() and p.suffix not in ['.blend1','.log'] and '__pycache__' not in p.parts:z.write(p,p.relative_to(ROOT.parent))
print('PACKAGE_COMPLETE',len(report))
