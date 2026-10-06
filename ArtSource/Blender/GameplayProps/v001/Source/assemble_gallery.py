"""Make an editable overview .blend after build_props.py completes."""
import sys, json, math
from pathlib import Path
import bpy
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
import props_common as p
base=p.BASE
order=['MetalParts','ElectronicsParts','Sealant','FuelCan','Extinguisher',
       'Ration','WaterBottle','FlareLauncher','RepairHammer',
       'EngineKit','FuelKit','ElectricalKit','NavigationKit','HullKit']
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
for c in list(bpy.data.collections): bpy.data.collections.remove(c)
scene=bpy.context.scene; scene.unit_settings.system='METRIC'; scene.unit_settings.scale_length=1
stage=bpy.data.collections.new('Review_Stage'); scene.collection.children.link(stage)
reports=[]
for i,name in enumerate(order):
    report=json.loads((base/'Models'/('MAYDAY_'+name+'.json')).read_text(encoding='utf8')); reports.append(report)
    with bpy.data.libraries.load(str(base/'Models'/('MAYDAY_'+name+'.blend')),link=False) as (src,dst):
        dst.collections=['ASSET_'+name]
    col=dst.collections[0]; scene.collection.children.link(col)
    root=next(o for o in col.objects if o.type=='EMPTY' and not o.parent)
    # Columns face the reviewer; separate rows leave enough space for inspection.
    x=(2-i%5)*1.05; y=(1-i//5)*1.17
    root.location=(x,y,.07-report['blenderBoundsMin'][2])
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,y,.028))
    plate=bpy.context.object; plate.name='Display_'+name; plate.dimensions=(.89,.83,.052)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    plate.data.materials.append(p.material('Navy'))
    p.bevel_object(plate,.04,3)
    for c in list(plate.users_collection): c.objects.unlink(plate)
    stage.objects.link(plate)
    f=bpy.data.curves.new('Title_'+name,'FONT'); f.body=name; f.size=.06; f.align_x='CENTER'
    label=bpy.data.objects.new('Title_'+name,f); stage.objects.link(label)
    label.location=(x,y+.36,.072); label.rotation_euler=(0,0,math.pi)
    f.materials.append(p.material('Cream'))
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.004))
floor=bpy.context.object; floor.name='StudioFloor'; floor.data.materials.append(p.material('Paper'))
bpy.ops.object.camera_add(location=(-4.1,7.2,7.0))
cam=bpy.context.object; cam.rotation_euler=(Vector((0,0,.1))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'; cam.data.ortho_scale=7.5; scene.camera=cam
for name,pos,power,size in [('Key',(-4,4,7),1700,5),('Fill',(5,2,5),900,4),('Rim',(1,-4,6),1200,4)]:
    d=bpy.data.lights.new(name,'AREA'); d.energy=power; d.size=size
    o=bpy.data.objects.new(name,d); stage.objects.link(o); o.location=pos
    o.rotation_euler=(Vector((0,0,0))-o.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='CYCLES'; scene.cycles.samples=32; scene.cycles.use_denoising=True
scene.render.resolution_x=1800; scene.render.resolution_y=1200; scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'; scene.world.color=(.25,.25,.25)
scene.render.image_settings.file_format='PNG'
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_distance=8
            a.spaces.active.region_3d.view_location=(0,0,.1)
            a.spaces.active.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
            a.spaces.active.shading.type='MATERIAL'
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(base/'MAYDAY_GameplayProps_v001.blend'))
scene.render.filepath=str(base/'Preview/Gallery_3D.png'); bpy.ops.render.render(write_still=True)
(base/'asset-manifest.json').write_text(json.dumps({'version':'v001','assets':reports},ensure_ascii=False,indent=2),encoding='utf8')
print('MAYDAY_GALLERY_COMPLETE',flush=True)
