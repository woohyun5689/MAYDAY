"""Author native Painter surface masters. No preview, test or quality inspection."""
import json, traceback
from pathlib import Path
import substance_painter as sp
from substance_painter.colormanagement import Color

ROOT=Path('C:/Users/admin/Desktop/mayday_unity')
SOURCE=ROOT/'ArtSource/SubstancePainter'
EXPORT=ROOT/'Assets/MaydayIslands/Art/PainterSurfaces'
SOURCE.mkdir(parents=True,exist_ok=True);EXPORT.mkdir(parents=True,exist_ok=True)
RECIPES=[
    ('Bark','Wood Bark',(.29,.24,.17),.86,0,'Grunge Wood Hard',.12),
    ('Leaf','Autumn Leaf',(.24,.39,.11),.61,0,'Grunge Dirt Scratched',.035),
    ('Sand','Ground Sand',(.66,.61,.49),.89,0,'Grunge Sand Dry',.065),
    ('WetSand','Ground Sand',(.36,.34,.28),.66,0,'Grunge Sand Dry',.055),
    ('Rock','Rock Face',(.39,.40,.36),.88,0,'Grunge Rock',.10),
    ('Grass','Stylized Natural Ground',(.27,.33,.18),.91,0,'Grunge Dirt Scratched',.07),
    ('Wood','Wood Rough',(.43,.33,.21),.83,0,'Grunge Wood Soft',.12),
    ('Paint','Paint Spray',(.68,.68,.64),.60,0,'Grunge Paint Scratched',.065),
    ('Metal','Metal Brushed',(.57,.58,.56),.43,.90,'Grunge Dirt Scratched',.05),
    ('Fabric','Fabric Cotton Jersey',(.48,.48,.43),.91,0,'Grunge Dirt Scratched',.03),
    ('Rubber','Rubber Raw',(.14,.15,.14),.79,0,'Grunge Dirt Scratched',.025),
    ('Leather','Leather Grain',(.32,.23,.17),.76,0,'Grunge Leather',.07),
    ('Skin','Skin Human Flat',(.64,.46,.34),.62,0,'Grunge Dirt Scratched',.012),
    ('Concrete','Concrete Coarse',(.48,.48,.44),.90,0,'Grunge Concrete Dusty',.09),
    ('Asphalt','Concrete Asphalt',(.22,.23,.21),.92,0,'Grunge Concrete Old',.07),
    ('Paper','Paper Grainy',(.72,.70,.61),.91,0,'Grunge Dirt Scratched',.025),
]

def write_mesh():
    lines=['mtllib MAYDAY_SurfaceMasters.mtl'];mtl=[]
    for index,(name,*_) in enumerate(RECIPES):
        x=(index%4)*1.3;y=(index//4)*1.3;start=index*4+1
        lines.extend([f'o {name}',f'usemtl {name}',f'v {x} {y} 0',f'v {x+1} {y} 0',f'v {x+1} {y+1} 0',f'v {x} {y+1} 0',
                      'vt 0 0','vt 1 0','vt 1 1','vt 0 1',f'f {start}/{start} {start+1}/{start+1} {start+2}/{start+2}',f'f {start}/{start} {start+2}/{start+2} {start+3}/{start+3}'])
        mtl.extend([f'newmtl {name}','Kd 0.5 0.5 0.5','d 1'])
    (SOURCE/'MAYDAY_SurfaceMasters.obj').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    (SOURCE/'MAYDAY_SurfaceMasters.mtl').write_text('\n'.join(mtl)+'\n',encoding='utf-8')

def export_config():
    maps=[]
    definitions=[('BaseColor','documentMap','baseColor','RGB','8'),
                 ('Normal','virtualMap','Normal_OpenGL','RGB','16'),
                 ('Roughness','documentMap','roughness','L','8'),
                 ('Metallic','documentMap','metallic','L','8'),
                 ('Height','documentMap','height','L','16')]
    for suffix,kind,channel,format_,bits in definitions:
        channels=[{'destChannel':c,'srcChannel':c if format_=='RGB' else 'L','srcMapType':kind,'srcMapName':channel} for c in ('RGB' if format_=='RGB' else 'R')]
        maps.append({'fileName':'$textureSet_'+suffix,'channels':channels,'parameters':{'fileFormat':'png','bitDepth':bits,'dithering':False}})
    return {'exportShaderParams':False,'exportPath':str(EXPORT),'defaultExportPreset':'MAYDAY Painter PBR',
            'exportPresets':[{'name':'MAYDAY Painter PBR','maps':maps}],
            'exportList':[{'rootPath':name} for name,*_ in RECIPES],
            'exportParameters':[{'parameters':{'sizeLog2':11,'paddingAlgorithm':'infinite'}}]}

def author():
    try:
        C=sp.textureset.ChannelType
        resources={r.gui_name():r for r in sp.resource.search('s:starterassets')}
        records=[]
        for texture_set in sp.textureset.all_texture_sets():
            recipe=next(r for r in RECIPES if r[0]==texture_set.name())
            name,material,tint,roughness,metallic,grunge,wear=recipe
            stack=texture_set.get_stack()
            with sp.layerstack.ScopedModification('MAYDAY '+name+' layered surface'):
                substrate=sp.layerstack.insert_fill(sp.layerstack.InsertPosition.from_textureset_stack(stack))
                substrate.set_name('01 '+material+' / Substance foundation')
                substrate.set_material_source(resources[material].identifier())
                substrate.active_channels={C.BaseColor,C.Roughness,C.Metallic,C.Height,C.Normal}
                tone=sp.layerstack.insert_fill(sp.layerstack.InsertPosition.above_node(substrate))
                tone.set_name('02 MAYDAY palette and physical response')
                tone.active_channels={C.BaseColor,C.Roughness,C.Metallic}
                tone.set_source(C.BaseColor,Color(*tint));tone.set_source(C.Roughness,Color(roughness,roughness,roughness));tone.set_source(C.Metallic,Color(metallic,metallic,metallic))
                tone.set_opacity(.92 if name=='Leaf' else .65,C.BaseColor)
                tone.set_opacity(.48,C.Roughness)
                tone.set_opacity(1,C.Metallic)
                exposure=sp.layerstack.insert_fill(sp.layerstack.InsertPosition.above_node(tone))
                exposure.set_name('03 Sun fading and subtle surface wear')
                exposure.active_channels={C.BaseColor,C.Roughness}
                exposure.set_source(C.BaseColor,Color(*[min(.9,c*1.18+.035) for c in tint]))
                exposure.set_source(C.Roughness,Color(.94,.94,.94));exposure.set_opacity(wear,C.BaseColor);exposure.set_opacity(wear,C.Roughness)
                exposure.add_mask(sp.layerstack.MaskBackground.Black)
                mask=sp.layerstack.insert_fill(sp.layerstack.InsertPosition.inside_node(exposure,sp.layerstack.NodeStack.Mask))
                mask.set_name('Irregular '+grunge);mask.set_source(None,resources[grunge].identifier())
            records.append({'name':name,'foundation':material,'roughness':roughness,'metallic':metallic,'wear':wear})
        sp.project.save_as(str(SOURCE/'MAYDAY_SurfaceMasters.spp'))
        result=sp.export.export_project_textures(export_config())
        files=[p for paths in result.textures.values() for p in paths]
        (SOURCE/'painter-authoring.json').write_text(json.dumps({'application':'Adobe Substance 3D Painter','project':'MAYDAY_SurfaceMasters.spp','materials':records,'textures':files,'testsExecuted':False,'previewsRendered':False,'visualReviewPerformed':False},ensure_ascii=False,indent=2),encoding='utf-8')
    except Exception:
        (SOURCE/'authoring-error.txt').write_text(traceback.format_exc(),encoding='utf-8')
        raise

write_mesh()
if sp.project.is_open():
    if Path(sp.project.last_imported_mesh_path())!=SOURCE/'MAYDAY_SurfaceMasters.obj':
        raise RuntimeError('Another Painter project is already open. Preserve it rather than closing unsaved work.')
    for texture_set in sp.textureset.all_texture_sets():
        for node in sp.layerstack.get_root_layer_nodes(texture_set.get_stack()):sp.layerstack.delete_node(node)
else:
    sp.project.create(str(SOURCE/'MAYDAY_SurfaceMasters.obj'),settings=sp.project.Settings(default_texture_resolution=1024,normal_map_format=sp.project.NormalMapFormat.OpenGL,mesh_unit_scale=100))
sp.project.execute_when_not_busy(author)
