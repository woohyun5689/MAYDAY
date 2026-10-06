"""Render authored material/repair-kit models as transparent inventory icons."""
from pathlib import Path
import bpy
base=Path(__file__).resolve().parents[1]
out=Path('C:/Users/admin/Desktop/mayday_unity/Assets/MAYDAY/GameplayProps/Icons')
out.mkdir(parents=True,exist_ok=True)
names=['MetalParts','ElectronicsParts','Sealant','EngineKit','FuelKit','ElectricalKit','NavigationKit','HullKit']
for name in names:
    bpy.ops.wm.open_mainfile(filepath=str(base/'Models'/('MAYDAY_'+name+'.blend')))
    scene=bpy.context.scene
    for o in scene.objects:
        if o.name=='Studio_Floor': o.hide_render=True
    scene.render.film_transparent=True
    scene.render.resolution_x=256; scene.render.resolution_y=256
    scene.render.image_settings.file_format='PNG'; scene.render.image_settings.color_mode='RGBA'
    scene.camera.data.ortho_scale*=.89
    scene.cycles.samples=32
    scene.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
    print('ICON_COMPLETE '+name,flush=True)
