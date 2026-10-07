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
    w=480;h=450;rows=math.ceil(len(entries)/cols)
    im=Image.new('RGB',(w*cols+40,h*rows+125),'#EDF1E7');draw=ImageDraw.Draw(im)
    draw.text((24,18),title,font=heading,fill='#173E3C');draw.text((24,68),'MAYDAY · 모델 v002 · 게임 미적용 · 각 모델은 개별 확대 표시',font=small,fill='#536B61')
    for idx,e in enumerate(entries):
        x=20+idx%cols*w;y=110+idx//cols*h
        pic=Image.open(ROOT/'Preview'/f"{e['code']}.png").convert('RGBA');pic.thumbnail((460,368))
        im.paste(pic,(x+(460-pic.width)//2,y),pic)
        draw.text((x+10,y+371),e['code']+'  '+e['title'],font=font,fill='#173E3C')
        dims=e['dimensions_m'];draw.text((x+10,y+403),f"전체 외곽 {dims[0]:.1f} × {dims[1]:.1f} × {dims[2]:.1f} m",font=small,fill='#536B61')
    im.save(ROOT/'Preview'/f'{name}_Overview.png')
    if name!='Vegetation':
        top=Image.new('RGB',(w*cols+40,h*rows+125),'#EDF1E7');td=ImageDraw.Draw(top)
        td.text((24,18),title+' / 평면 비교',font=heading,fill='#173E3C')
        td.text((24,68),'서로 다른 해안선과 육지 구조 · 각 모델 개별 확대 · 게임 미적용',font=small,fill='#536B61')
        for idx,e in enumerate(entries):
            x=20+idx%cols*w;y=110+idx//cols*h
            pic=Image.open(ROOT/'Preview'/f"{e['code']}_Top.png").convert('RGB');pic.thumbnail((460,368));top.paste(pic,(x,y))
            td.text((x+10,y+371),e['code']+'  '+e['title'],font=font,fill='#173E3C')
        top.save(ROOT/'Preview'/f'{name}_Top_Overview.png')

readme=(ROOT/'Source'/'delivery_notes.txt').read_text(encoding='utf-8')
(ROOT/'README_KO.txt').write_text(readme,encoding='utf-8')
with ZipFile(ROOT.parent/'MAYDAY_Environment_Models_v002.zip','w',ZIP_DEFLATED) as z:
    for p in sorted(ROOT.rglob('*')):
        if p.is_file() and p.suffix not in ['.blend1','.log'] and '__pycache__' not in p.parts:z.write(p,p.relative_to(ROOT.parent))
print('PACKAGE_COMPLETE',len(report))
