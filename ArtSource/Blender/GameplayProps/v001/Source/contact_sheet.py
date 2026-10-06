"""Layout the original Blender renders as a labelled review sheet."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import json
base=Path(__file__).resolve().parents[1]
groups=[('01   MATERIALS / 자재', ['MetalParts','ElectronicsParts','Sealant']),
        ('02   SUPPLIES & TOOLS / 보급품 · 도구',['FuelCan','Extinguisher','Ration','WaterBottle','FlareLauncher','RepairHammer']),
        ('03   REPAIR KITS / 계통별 수리 키트',['EngineKit','FuelKit','ElectricalKit','NavigationKit','HullKit'])]
fontpath='C:/Windows/Fonts/malgun.ttf'
boldpath='C:/Windows/Fonts/malgunbd.ttf'
font=lambda n:ImageFont.truetype(fontpath,n)
bold=lambda n:ImageFont.truetype(boldpath,n)
w=1800; margin=54; colw=282
sheet=Image.new('RGB',(w,1450),'#eef1ed'); d=ImageDraw.Draw(sheet)
d.text((margin,28),'MAYDAY  /  GAMEPLAY PROPS',font=bold(40),fill='#243951')
d.text((margin,88),'v001   ·   부품·자재 모델링 초안   ·   14 models   ·   Blender → Unity',font=font(22),fill='#53646a')
y=147
for heading,names in groups:
    d.line((margin,y,w-margin,y),fill='#bac6c5',width=2)
    d.text((margin,y+15),heading,font=bold(22),fill='#243951')
    for i,name in enumerate(names):
        x=margin+i*colw
        im=Image.open(base/'Preview'/(name+'.png')).convert('RGB').resize((262,262),Image.Resampling.LANCZOS)
        sheet.paste(im,(x,y+61))
        report=json.loads((base/'Models'/('MAYDAY_'+name+'.json')).read_text(encoding='utf8'))
        d.text((x+4,y+334),report['title'],font=bold(22),fill='#243951')
        d.text((x+4,y+366),name+'  ·  '+format(report['triangles'],',')+' tris',font=font(15),fill='#53646a')
    y+=413
d.text((margin,1398),'실제 모델 렌더 · 1 Unity unit = 1 m · 자재/보급품 바닥 피벗 · 망치 손잡이 피벗',font=font(19),fill='#53646a')
sheet.save(base/'Preview/MAYDAY_GameplayProps_ContactSheet.png')
print(base/'Preview/MAYDAY_GameplayProps_ContactSheet.png')
