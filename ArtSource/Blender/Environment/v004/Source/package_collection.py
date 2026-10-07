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
    draw.text((20,60),'MAYDAY 작은 섬 v004 · 위: 입체 / 아래: 평면 · 각 모델 개별 확대 · 게임 미적용',font=small,fill='#536B61')
    for j,e in enumerate(entries):
        x=20+j*w
        for y,suffix in [(98,''),(365,'_Top')]:
            pic=Image.open(R/'Preview'/f"{e['code']}{suffix}.png").convert('RGB');pic.thumbnail((310,248));im.paste(pic,(x,y))
        draw.text((x+3,624),e['code']+' '+e['title'],font=font,fill='#173E3C')
        draw.text((x+3,651),f"교목 {e['mature_trees']} · 모델 폭 {e['dimensions_m'][0]:.1f} m",font=small,fill='#536B61')
    im.save(R/'Preview'/f'Family_{index:02d}_{family}.png')

for suffix,filename,title in [('', 'All_49_Islands.png','작은 섬 49종 / 유사 5종 제외 · 9종 수정'),('_Top','All_49_Top.png','작은 섬 49종 / 해안선 비교')]:
    cols=7;w=300;h=279;rows=7
    im=Image.new('RGB',(cols*w+40,rows*h+115),'#EDF1E7');draw=ImageDraw.Draw(im)
    draw.text((22,16),title,font=head,fill='#173E3C');draw.text((22,62),'MAYDAY v004 · 10가지 지형 계열 · 1종당 Blender + GLB · 게임 미적용',font=font,fill='#536B61')
    for i,e in enumerate(report):
        x=20+i%cols*w;y=104+i//cols*h
        pic=Image.open(R/'Preview'/f"{e['code']}{suffix}.png").convert('RGB');pic.thumbnail((290,232));im.paste(pic,(x,y))
        draw.text((x+2,y+236),e['code']+' '+e['title'],font=small,fill='#173E3C')
    im.save(R/'Preview'/filename)

with (R/'SmallIslands_Catalog.csv').open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.writer(f);w.writerow(['코드','이름','지형 계열','교목 수','육지 조각 수','전체 폭 m','전체 깊이 m','전체 높이 m (수중 받침 포함)','삼각형 수 (배치 포함)','Blender','GLB'])
    for e in report:w.writerow([e['code'],e['title'],names[e['family']],e['mature_trees'],e['land_pieces'],*e['dimensions_m'],e['triangles_instanced'],e['blend'],e['glb']])
changes=json.loads((R/'Review/selection_changes.json').read_text(encoding='utf-8'))
old=R.parent/'v003'
board=Image.new('RGB',(1960,1100),'#EDF1E7');bd=ImageDraw.Draw(board)
bd.text((20,14),'9종 수정 비교 / 왼쪽: 이전 · 오른쪽: 수정',font=head,fill='#173E3C')
for i,e in enumerate(changes['refined']):
    x=20+i%3*645;y=68+i//3*340
    bd.text((x,y),e['code']+' '+e['name'],font=font,fill='#173E3C')
    for j,path in enumerate([old/'Preview'/f"{e['code']}_Top.png",R/'Preview'/f"{e['code']}_Top.png"]):
        pic=Image.open(path).convert('RGB');pic.thumbnail((305,244));board.paste(pic,(x+j*315,y+30))
    txt=e['change'];bd.text((x,y+285),txt[:33],font=small,fill='#536B61')
    if len(txt)>33:bd.text((x,y+309),txt[33:],font=small,fill='#536B61')
board.save(R/'Preview/Revisions_Before_After.png')
removed=Image.new('RGB',(1080,1570),'#EDF1E7');rd=ImageDraw.Draw(removed)
rd.text((20,16),'제외한 5종 / 이전 기록에서 형태 비교',font=head,fill='#173E3C')
for i,e in enumerate(changes['removed']):
    y=70+i*295
    for j,code in enumerate([e['code'],e['similar_to']]):
        pic=Image.open(old/'Preview'/f'{code}_Top.png').convert('RGB');pic.thumbnail((310,248));removed.paste(pic,(20+j*325,y))
        rd.text((20+j*325,y+251),code+(' 제외' if j==0 else ' 유지·수정 대상'),font=font,fill='#173E3C')
    txt=e['reason'];rd.text((680,y+72),txt[:19],font=font,fill='#536B61');rd.text((680,y+103),txt[19:],font=font,fill='#536B61')
removed.save(R/'Preview/Removed_5_Comparison.png')
readme=(R/'Source/delivery_notes.txt').read_text(encoding='utf-8')
(R/'README_KO.txt').write_text(readme,encoding='utf-8')
if '--preview-only' not in sys.argv:
    with ZipFile(R.parent/'MAYDAY_SmallIslands_49_v004.zip','w',ZIP_DEFLATED) as z:
        for p in sorted(R.rglob('*')):
            if p.is_file() and p.suffix not in ['.blend1','.log'] and '__pycache__' not in p.parts:z.write(p,p.relative_to(R.parent))
print('COLLECTION_PACKAGED' if '--preview-only' not in sys.argv else 'PREVIEWS_READY',len(report))
