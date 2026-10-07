"""Save lighting source settings. No launch, render, test, or visual review."""
from pathlib import Path
from datetime import datetime,timezone
import re,json,shutil

ROOT=Path(__file__).resolve().parents[2]
OUTPUT=ROOT/'Artifacts/NaturalLighting-20261007'
OUTPUT.mkdir(parents=True,exist_ok=True)

def backup(path):
    destination=OUTPUT/'Before'/path.relative_to(ROOT)
    if not destination.exists():destination.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,destination)

def scalar(text,key,value):
    return re.sub(r'(?m)^(  '+re.escape(key)+r': )[^\n]*$',lambda m:m.group(1)+str(value),text,count=1)

scene=ROOT/'Assets/MaydayIslands/Scenes/MaydayIslands.unity'
backup(scene)
text=scene.read_text(encoding='utf-8-sig')
documents=re.split(r'(?m)(?=^--- !u!)',text)
names={}
for document in documents:
    if not document.startswith('--- !u!1 '):continue
    identifier=re.search(r'^--- !u!1 &(\d+)',document).group(1)
    name=re.search(r'^  m_Name: (.*)$',document,re.M)
    if name:names[identifier]=name.group(1)

sun_objects=set();lights=0
for index,document in enumerate(documents):
    if not document.startswith('--- !u!108 '):continue
    obj=re.search(r'^  m_GameObject: \{fileID: (\d+)\}',document,re.M).group(1)
    light_type=int(re.search(r'^  m_Type: (\d+)',document,re.M).group(1))
    if light_type==1 and names.get(obj)=='Golden afternoon sun':
        sun_objects.add(obj);document=scalar(document,'m_Intensity',1.3)
        document=re.sub(r'(  m_Shadows:\n    m_Type: )\d+',r'\g<1>2',document,count=1)
        document=re.sub(r'(  m_Shadows:[\s\S]*?    m_Strength: )[^\n]+',r'\g<1>0.9',document,count=1);lights+=1
    elif light_type==2 and names.get(obj,'').startswith('Cabin warm light'):
        document=scalar(document,'m_Intensity',.75);document=scalar(document,'m_Range',3.8)
        for key,value in [('m_Type',2),('m_Strength',.8),('m_Bias',.04),('m_NormalBias',.2)]:
            document=re.sub(r'(  m_Shadows:[\s\S]*?    '+key+r': )[^\n]+',lambda m:m.group(1)+str(value),document,count=1)
        lights+=1
    documents[index]=document

for index,document in enumerate(documents):
    if not document.startswith('--- !u!4 '):continue
    match=re.search(r'^  m_GameObject: \{fileID: (\d+)\}',document,re.M)
    if not match or match.group(1) not in sun_objects:continue
    document=re.sub(r'(  m_LocalPosition: \{x: [^,]+, y: )([^,]+)(, z: [^}]+\})',
        lambda m:m.group(1)+format(max(float(m.group(2)),500),'g')+m.group(3),document,count=1)
    documents[index]=document
scene.write_text(''.join(documents),encoding='utf-8')

profile=ROOT/'Assets/MaydayIslands/Art/Generated-20261006-095843/0078-Mayday_atmosphere.asset'
backup(profile)
parts=re.split(r'(?m)(?=^--- !u!)',profile.read_text(encoding='utf-8-sig'))
for index,part in enumerate(parts):
    name=re.search(r'^  m_Name: (.*)$',part,re.M)
    if not name:continue
    settings={'Bloom':{'threshold':1.8,'intensity':.015,'scatter':.28,'clamp':3},
              'ColorAdjustments':{'postExposure':0,'contrast':1,'saturation':-3},
              'Tonemapping':{'mode':2}}.get(name.group(1),{})
    for key,value in settings.items():
        pattern=r'(?m)^(  '+key+r':\n    m_OverrideState: )\d+(\n    m_Value: )[^\n]+'
        part=re.sub(pattern,lambda m:m.group(1)+'1'+m.group(2)+str(value),part,count=1)
    parts[index]=part
profile.write_text(''.join(parts),encoding='utf-8')

foliage=0
for folder in [ROOT/'Assets/MaydayIslands',ROOT/'Assets/MAYDAY']:
    for material in folder.rglob('*.mat'):
        contents=material.read_text(encoding='utf-8-sig')
        if 'guid: 66adcbef8e8d7854abfb158cca3434ba,' not in contents:continue
        backup(material)
        for key,value in [('_Transmission',.35),('_LeafSmoothness',.2),('_BarkSmoothness',.08)]:
            contents=re.sub(r'(?m)^(    - '+key+r': )[^\n]+',lambda m:m.group(1)+str(value),contents,count=1)
        material.write_text(contents,encoding='utf-8');foliage+=1

record={'saved':True,'saveMethod':'Unity lighting source authoring','lightsAuthored':lights,
        'foliageMaterialsAuthored':foliage,'sunHeight':500,'sunIntensity':1.3,
        'bloomIntensity':.015,'bloomThreshold':1.8,'tonemapping':'ACES',
        'testsExecuted':False,'previewsRendered':False,'visualReviewPerformed':False,
        'playModeEntered':False,'completedUtc':datetime.now(timezone.utc).isoformat()}
(OUTPUT/'source-saved.json').write_text(json.dumps(record,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'lightingSourceSaved':True,'lightsAuthored':lights,'foliageMaterialsAuthored':foliage}))
