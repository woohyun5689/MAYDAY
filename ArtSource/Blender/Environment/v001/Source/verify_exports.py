from pathlib import Path
import bpy,json,math
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
report=json.loads((ROOT/'Review'/'model_report.json').read_text(encoding='utf-8'))
result=[]
for entry in report:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(ROOT/entry['glb']))
    objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(objs)==entry['mesh_objects'],entry['code']
    assert not any('Preview_ocean' in o.name for o in objs)
    assert not any(o.type in ['CAMERA','LIGHT'] for o in bpy.context.scene.objects)
    bpy.context.view_layer.update()
    points=[o.matrix_world@Vector(v) for o in objs for v in o.bound_box]
    dims=[max(v[i] for v in points)-min(v[i] for v in points) for i in range(3)]
    assert all(abs(a-b)<.01 for a,b in zip(dims,entry['dimensions_m'])),(entry['code'],dims,entry['dimensions_m'])
    result.append({'code':entry['code'],'glb_reimport':'pass','mesh_count':len(objs),'bounds_match_within_m':.01,'preview_stage_excluded':True})
(ROOT/'Review'/'export_verification.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('ROUNDTRIP_PASS',len(result),flush=True)

# Editable collection library: 3 scenes make the 19 assets easy to locate.
bpy.ops.wm.read_factory_settings(use_empty=True)
default=bpy.context.scene
groups=[('01_Vegetation',[e for e in report if e['code'][0] not in 'SI'],18,3),('02_SmallIslands',[e for e in report if e['code'][0]=='S'],125,2),('03_MajorIslands',[e for e in report if e['code'][0]=='I'],125,3)]
for name,entries,step,columns in groups:
    scene=bpy.data.scenes.new(name);scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    for idx,entry in enumerate(entries):
        with bpy.data.libraries.load(str(ROOT/entry['blend']),link=False) as (src,dst):dst.collections=['ASSET_'+entry['code']]
        col=dst.collections[0];scene.collection.children.link(col)
        roots=[o for o in col.objects if o.parent is None]
        assert len(roots)==1
        roots[0].location=((idx%columns)*step,-(idx//columns)*step,0)
    scene.world=bpy.data.worlds.new(name+'_World');scene.world.color=(.15,.18,.17)
bpy.context.window.scene=bpy.data.scenes['01_Vegetation'];bpy.data.scenes.remove(default)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'MAYDAY_Environment_v001.blend'))
print('LIBRARY_COMPLETE',flush=True)
