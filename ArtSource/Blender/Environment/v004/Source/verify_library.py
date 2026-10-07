from pathlib import Path
import bpy,json,hashlib,math
from mathutils import Vector,Euler
R=Path(__file__).resolve().parents[1]
report=json.loads((R/'Review/model_report.json').read_text(encoding='utf-8'))
assert len(report)==49
results=[];digests=[]
for e in report:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    path=R/e['glb'];digests.append(hashlib.sha256(path.read_bytes()).hexdigest())
    bpy.ops.import_scene.gltf(filepath=str(path));bpy.context.view_layer.update()
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(meshes)==e['mesh_objects'],e['code']
    assert not any(o.type in ['CAMERA','LIGHT'] or 'Preview_ocean' in o.name for o in bpy.context.scene.objects)
    points=[o.matrix_world@Vector(v) for o in meshes for v in o.bound_box]
    dims=[max(v[i] for v in points)-min(v[i] for v in points) for i in range(3)]
    assert all(abs(a-b)<.01 for a,b in zip(dims,e['dimensions_m'])),e['code']
    results.append({'code':e['code'],'roundtrip':'pass','meshes':len(meshes),'dimension_tolerance_m':.01,'preview_stage_excluded':True})
assert len(set(digests))==49
(R/'Review/export_verification.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
print('ROUNDTRIP_PASS',len(results),flush=True)

bpy.ops.wm.read_factory_settings(use_empty=True);default=bpy.context.scene
families=list(dict.fromkeys(e['family'] for e in report))
for index,family in enumerate(families):
    scene=bpy.data.scenes.new(f'{index:02d}_{family}');scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    entries=[e for e in report if e['family']==family]
    for idx,e in enumerate(entries):
        with bpy.data.libraries.load(str(R/e['blend']),link=False) as (src,dst):dst.collections=['ASSET_'+e['code']]
        col=dst.collections[0];scene.collection.children.link(col);roots=[o for o in col.objects if o.parent is None];assert len(roots)==1
        roots[0].location=((idx%3)*125,-(idx//3)*125,0)
    scene.world=bpy.data.worlds.new(family+'_World');scene.world.color=(.15,.18,.17)
bpy.context.window.scene=bpy.data.scenes['01_forest'];bpy.data.scenes.remove(default)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active;space.clip_end=5000;space.region_3d.view_location=(125,-62,0);space.region_3d.view_distance=320
            space.region_3d.view_rotation=Euler((math.radians(62),0,math.radians(38)),'XYZ').to_quaternion()
            space.shading.color_type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(R/'MAYDAY_SmallIslands_49_v004.blend'))
print('LIBRARY_COMPLETE',len(bpy.data.scenes),'scenes',flush=True)
