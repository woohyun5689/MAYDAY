"""Pack channels exported by Painter for MAYDAY's existing surface shaders."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
FOLDER=ROOT/'Assets/MaydayIslands/Art/PainterSurfaces'
NAMES=['Bark','Leaf','Sand','WetSand','Rock','Grass','Wood','Paint','Metal','Fabric','Rubber','Leather','Skin','Concrete','Asphalt','Paper']

def channel(name,suffix):
    with Image.open(FOLDER/f'{name}_{suffix}.png') as image:
        values=np.asarray(image)
        if values.ndim==3:values=values[:,:,0]
        if values.dtype.itemsize>1:values=(values.astype(np.uint32)>>8).astype(np.uint8)
        return values.astype(np.uint8)

def save(name,values):
    Image.fromarray(values.astype(np.uint8),'RGBA').save(FOLDER/(name+'.png'))

for name in NAMES:
    metallic=channel(name,'Metallic');roughness=channel(name,'Roughness');height=channel(name,'Height')
    save(name+'_Surface',np.stack([metallic,roughness,height,np.full_like(height,255)],axis=-1))

for suffix in ['Height','Roughness']:
    save('Terrain_'+suffix,np.stack([channel(n,suffix) for n in ['Sand','Rock','Grass','Bark']],axis=-1))

for name in ['Bark','Leaf']:
    height=channel(name,'Height');rough=channel(name,'Roughness')
    with Image.open(FOLDER/f'{name}_BaseColor.png') as image:
        rgb=np.asarray(image.convert('RGB'),dtype=np.float32)/255
    pigment=rgb[:,:,0]*.21+rgb[:,:,1]*.72+rgb[:,:,2]*.07
    if name=='Bark':
        ridge=np.clip(.3+.6*height.astype(np.float32)/255,0,1)*255
        values=np.stack([height,ridge,pigment*255,rough],axis=-1)
    else:
        # Preserve each blade's veins and thinner margins while using Painter's actual height/roughness.
        h,w=height.shape;u=(np.arange(w,dtype=np.float32)+.5)/w;v=(np.arange(h,dtype=np.float32)+.5)/h
        across=np.abs(u-.5)*2;rib=np.clip(1-np.abs(u-.5)/.027,0,1)
        phase=v[:,None]*9-across[None,:]*1.8
        vein=np.clip(1-np.abs(phase-np.round(phase))/.085,0,1)*np.sin(np.pi*v[:,None])*(1-rib[None,:])
        detailheight=np.clip(height*.65+(rib[None,:]*.28+vein*.09)*255,0,255)
        transmission=np.clip(.65-rib[None,:]*.30-vein*.09+np.clip((across[None,:]-.76)/.24,0,1)*.12,0,1)*255
        values=np.stack([np.clip(.48+(pigment-pigment.mean())*.35,0,1)*255,detailheight,rough,transmission],axis=-1)
    save(name+'_Runtime',values)

(ROOT/'ArtSource/SubstancePainter/runtime-packing.json').write_text(json.dumps({
    'source':'Native Adobe Substance 3D Painter exports',
    'surfaceChannels':['Metallic','Roughness','Height','Opaque'],
    'terrainChannels':['Sand','Rock','Grass','Bark'],
    'barkChannels':['Height','Ridge response from height','Base color luminance','Roughness'],
    'leafChannels':['Pigment variation','Painter height plus blade veins','Roughness','Blade transmission'],
    'sourceHeightBitDepth':16,'runtimePackedBitDepth':8,
    'testsExecuted':False,'previewsRendered':False,'visualReviewPerformed':False
},ensure_ascii=False,indent=2),encoding='utf-8')
