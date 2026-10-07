"""Author Unity material/texture source files without entering or reviewing the game."""
from pathlib import Path
from datetime import datetime,timezone
import re,json,shutil,uuid

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Assets/MaydayIslands/Art'
MAPS=ART/'PainterSurfaces'
OUTPUT=ROOT/'Artifacts/PainterSurfaces-20261007'
OUTPUT.mkdir(parents=True,exist_ok=True)

def guid(path):
    return re.search(r'^guid: ([a-f0-9]{32})$',Path(str(path)+'.meta').read_text(encoding='utf-8-sig'),re.M).group(1)

template=(MAPS/'Bark_BaseColor.png.meta').read_text(encoding='utf-8-sig')
for image in MAPS.glob('*.png'):
    meta=Path(str(image)+'.meta')
    text=meta.read_text(encoding='utf-8-sig') if meta.exists() else re.sub(r'^guid: .*$', 'guid: '+uuid.uuid4().hex,template,flags=re.M)
    settings={'sRGBTexture':1 if image.name.endswith('_BaseColor.png') else 0,
              'textureType':1 if image.name.endswith('_Normal.png') else 0,
              'convertToNormalMap':0,'flipGreenChannel':0,'enableMipMap':1,
              'filterMode':2,'aniso':8,'wrapU':0,'wrapV':0,'wrapW':0,
              'isReadable':0,'maxTextureSize':2048,'alphaIsTransparency':0}
    for key,value in settings.items():
        text=re.sub(r'(?m)^(\s*'+key+r': )[^\r\n]*$',lambda m:m.group(1)+str(value),text)
    # Use inherited high-quality compression; retain existing GUIDs and platform overrides.
    text=re.sub(r'(buildTarget: DefaultTexturePlatform[\s\S]*?textureCompression: )\d+',r'\g<1>2',text,count=1)
    meta.write_text(text,encoding='utf-8')

shader_guids={guid(ART/(name+'.shader')):name for name in ['ModeledSurface','TreeLeafSurface','EnvironmentVertexColor']}

def set_texture(text,key,image):
    block=('    - '+key+':\n        m_Texture: {fileID: 2800000, guid: '+guid(MAPS/(image+'.png'))+', type: 3}\n'
           '        m_Scale: {x: 1, y: 1}\n        m_Offset: {x: 0, y: 0}\n')
    start=text.index('    m_TexEnvs:');end=text.index('    m_Ints:',start)
    section=text[start:end]
    pattern=r'(?m)^    - '+re.escape(key)+r':\n(?:^        .*\n)*'
    if re.search(pattern,section):section=re.sub(pattern,lambda _:block,section,count=1)
    elif 'm_TexEnvs: []' in section:section=section.replace('m_TexEnvs: []','m_TexEnvs:',1)+block
    else:section+=block
    return text[:start]+section+text[end:]

def set_float(text,key,value):
    pattern=r'(?m)^    - '+re.escape(key)+r': [^\n]*'
    if re.search(pattern,text):return re.sub(pattern,'    - '+key+': '+str(value),text,count=1)
    if '    m_Floats: []' in text:return text.replace('    m_Floats: []','    m_Floats:\n    - '+key+': '+str(value),1)
    return text.replace('    m_Floats:\n','    m_Floats:\n    - '+key+': '+str(value)+'\n',1)

def category(text):
    name=re.search(r'^  m_Name: (.*)$',text,re.M).group(1).lower()
    match=re.search(r'^    - _SurfaceKind: ([\d.]+)',text,re.M)
    kind=round(float(match.group(1))) if match else 0
    result=['Paint','Metal','Wood','Fabric','Rubber','Concrete','Skin','Rock'][min(kind,7)]
    for token,material in [('leather','Leather'),('paper','Paper'),('map','Paper'),('ration','Paper'),('asphalt','Asphalt'),('sand','WetSand' if 'wet' in name else 'Sand'),('grass','Grass'),('turf','Grass'),('stone','Rock'),('gravel','Rock')]:
        if token in name:return material
    return result

records=[]
for folder in [ROOT/'Assets/MAYDAY',ROOT/'Assets/MaydayIslands']:
    for path in folder.rglob('*.mat'):
        text=path.read_text(encoding='utf-8-sig')
        match=re.search(r'^  m_Shader: \{fileID: \d+, guid: ([a-f0-9]{32}), type: \d+\}',text,re.M)
        if not match or match.group(1) not in shader_guids:continue
        shader=shader_guids[match.group(1)]
        backup=OUTPUT/'Before'/path.relative_to(ROOT)
        if not backup.exists():backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,backup)
        if shader=='ModeledSurface':
            material=category(text)
            bindings={'_PainterColorMap':material+'_BaseColor','_PainterSurfaceMap':material+'_Surface','_PainterNormalMap':material+'_Normal'}
        elif shader=='TreeLeafSurface':
            material='Bark + Leaf'
            bindings={'_BarkMap':'Bark_Runtime','_LeafMap':'Leaf_Runtime','_PainterBarkColor':'Bark_BaseColor','_PainterLeafColor':'Leaf_BaseColor'}
        else:
            material='Sand + Rock + Grass + Bark'
            bindings={'_SurfacePatterns':'Terrain_Height','_PainterRoughnessMap':'Terrain_Roughness'}
        for key,image in bindings.items():text=set_texture(text,key,image)
        text=set_float(text,'_PainterMapWeight',1)
        path.write_text(text,encoding='utf-8')
        records.append({'material':str(path.relative_to(ROOT)).replace('\\','/'),'painterSurface':material})

(OUTPUT/'saved.json').write_text(json.dumps({'saved':True,'sourceApplication':'Adobe Substance 3D Painter',
    'saveMethod':'Unity material and texture importer source authoring',
    'surfaceMasters':16,'materialsAuthored':len(records),'bindings':records,
    'editorImportCompletionConfirmed':False,'testsExecuted':False,'previewsRendered':False,
    'visualReviewPerformed':False,'playModeEntered':False,'completedUtc':datetime.now(timezone.utc).isoformat()
},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'materialFilesSaved':len(records),'surfaceMasters':16,'editorImportCompletionConfirmed':False}))
