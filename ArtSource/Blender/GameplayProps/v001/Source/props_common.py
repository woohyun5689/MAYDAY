"""MAYDAY gameplay props. Blender 5.1, metres, +Z up / +Y forward.

The editable source retains named components; Unity exports flatten modifiers.
Only this v001 output directory is written by this builder.
"""
from pathlib import Path
import bpy, math, json
from mathutils import Vector

BASE = Path(__file__).resolve().parents[1]
PALETTE = {
    'Cream':('#EDE2C9',0,.65), 'Navy':('#233952',0,.58),
    'Blue':('#527BAC',.08,.48), 'Teal':('#438D8C',.12,.48),
    'Olive':('#71754D',0,.64), 'Orange':('#E88A37',0,.48),
    'Yellow':('#E7B844',.05,.45), 'Red':('#CB5848',.05,.48),
    'Metal':('#ADB9BC',.65,.36), 'Dark':('#343A42',.05,.68),
    'Wood':('#967151',0,.7), 'Copper':('#CCA168',.55,.43),
    'Paper':('#D3C5A0',0,.8),
}
ASSET = None
ROOT = None
COL = None

def linear(v):
    return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4

def material(key):
    name='MGP_'+key
    if name in bpy.data.materials: return bpy.data.materials[name]
    color,metal,rough=PALETTE[key]
    rgba=tuple(linear(int(color[i:i+2],16)/255) for i in (1,3,5))+(1,)
    m=bpy.data.materials.new(name); m.diffuse_color=rgba; m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=rgba
    bs.inputs['Metallic'].default_value=metal
    bs.inputs['Roughness'].default_value=rough
    return m

def start(name,title,kind,purpose='pickup',system=-1):
    global ASSET, ROOT, COL
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    for c in list(bpy.data.collections): bpy.data.collections.remove(c)
    COL=bpy.data.collections.new('ASSET_'+name); bpy.context.scene.collection.children.link(COL)
    ROOT=bpy.data.objects.new('MAYDAY_'+name,None); COL.objects.link(ROOT)
    ROOT.empty_display_type='PLAIN_AXES'; ROOT.empty_display_size=.10
    ASSET={'name':name,'title':title,'kind':kind,'purpose':purpose,'system':system,
           'forward':'+Y Blender / +Z Unity','pivot':'grip' if purpose=='repair_tool' else 'ground',
           'unit':'metre'}
    ROOT['item_kind']=kind; ROOT['purpose']=purpose; ROOT['system_index']=system
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1.0

def adopt(obj,name,mat=None):
    obj.name=name
    for c in list(obj.users_collection): c.objects.unlink(obj)
    COL.objects.link(obj); obj.parent=ROOT
    if mat: obj.data.materials.append(material(mat))
    return obj

def bevel_object(obj,width,segments=2):
    if width<=0: return
    b=obj.modifiers.new('Soft machined edges','BEVEL'); b.width=width; b.segments=segments
    b.limit_method='ANGLE'
    n=obj.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL'); n.keep_sharp=True; n.weight=35

def box(name,loc,size,mat,bevel=.02,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    o=adopt(bpy.context.object,name,mat); o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    bevel_object(o,min(bevel,min(size)*.22))
    if rot: o.rotation_euler=rot
    return o

def cyl(name,loc,radius,depth,mat,axis='Z',vertices=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc)
    o=adopt(bpy.context.object,name,mat)
    for p in o.data.polygons: p.use_smooth=len(p.vertices)==4
    bevel_object(o,min(.006,radius*.12,depth*.15),segments=1)
    if axis=='Y': o.rotation_euler.x=math.pi/2
    elif axis=='X': o.rotation_euler.y=math.pi/2
    return o

def sphere(name,loc,scale,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=1,location=loc)
    o=adopt(bpy.context.object,name,mat); o.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for p in o.data.polygons: p.use_smooth=True
    return o

def rod(name,a,b,radius,mat):
    va,vb=Vector(a),Vector(b); d=vb-va
    o=cyl(name,(va+vb)/2,radius,d.length,mat,vertices=12)
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    return o

def tube(name,points,radius,mat):
    c=bpy.data.curves.new(name,'CURVE'); c.dimensions='3D'
    c.resolution_u=3 if len(points)>12 else 5
    c.bevel_depth=radius; c.bevel_resolution=1; c.use_fill_caps=True
    s=c.splines.new('BEZIER'); s.bezier_points.add(len(points)-1)
    for b,p in zip(s.bezier_points,points):
        b.co=p; b.handle_left_type='AUTO'; b.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,c); COL.objects.link(o); o.parent=ROOT
    o.data.materials.append(material(mat)); return o

def ring(name,loc,major,minor,mat,rot=None):
    bpy.ops.mesh.primitive_torus_add(major_segments=20,minor_segments=6,
        location=loc,major_radius=major,minor_radius=minor)
    o=adopt(bpy.context.object,name,mat)
    if rot: o.rotation_euler=rot
    for p in o.data.polygons: p.use_smooth=True
    return o

def text_label(name,text,loc,size,mat='Cream'):
    c=bpy.data.curves.new(name,'FONT'); c.body=text; c.align_x='CENTER'; c.align_y='CENTER'
    c.size=size; c.extrude=.0005; c.resolution_u=2
    o=bpy.data.objects.new(name,c); COL.objects.link(o); o.parent=ROOT
    o.location=loc; o.rotation_euler=(math.pi/2,0,math.pi)
    o.data.materials.append(material(mat)); return o

def marker(name,loc):
    o=bpy.data.objects.new(name,None); COL.objects.link(o); o.parent=ROOT; o.location=loc
    o.empty_display_type='PLAIN_AXES'; o.empty_display_size=.035; return o

def evaluated_report():
    graph=bpy.context.evaluated_depsgraph_get(); points=[]; tris=0; degenerate=0; objects=0
    for o in list(COL.objects):
        if o.type not in {'MESH','CURVE','FONT'}: continue
        e=o.evaluated_get(graph); mesh=e.to_mesh(); mesh.calc_loop_triangles()
        points.extend(e.matrix_world@v.co for v in mesh.vertices)
        tris+=len(mesh.loop_triangles); objects+=1
        for t in mesh.loop_triangles:
            a,b,c=(mesh.vertices[i].co for i in t.vertices)
            if (b-a).cross(c-a).length<1e-12: degenerate+=1
        e.to_mesh_clear()
    lo=[min(p[i] for p in points) for i in range(3)]
    hi=[max(p[i] for p in points) for i in range(3)]
    mats={m.name:m for o in COL.objects if hasattr(o.data,'materials') for m in o.data.materials}
    return {'triangles':tris,'componentCount':objects,'degenerateTriangles':degenerate,
        'blenderBoundsMin':lo,'blenderBoundsMax':hi,'unitySize':[hi[0]-lo[0],hi[2]-lo[2],hi[1]-lo[1]],
        'materials':[{'name':m.name,'color':list(m.diffuse_color),
                      'metallic':float(m.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value),
                      'roughness':float(m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value)} for m in mats.values()],
        'markers':[{'name':o.name,'blenderPosition':list(o.location)} for o in COL.objects if o.type=='EMPTY' and o!=ROOT]}

def add_studio(report):
    sc=bpy.context.scene
    studio=bpy.data.collections.new('PREVIEW_ONLY'); sc.collection.children.link(studio)
    def move(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        studio.objects.link(o)
    lo=Vector(report['blenderBoundsMin']); hi=Vector(report['blenderBoundsMax']); center=(lo+hi)/2
    span=max(hi-lo)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,lo.z-.008))
    floor=bpy.context.object; floor.name='Studio_Floor'; move(floor)
    m=bpy.data.materials.get('StudioMat') or bpy.data.materials.new('StudioMat'); m.use_nodes=True
    bs=m.node_tree.nodes['Principled BSDF']; bs.inputs['Base Color'].default_value=(.60,.67,.70,1); bs.inputs['Roughness'].default_value=.85
    floor.data.materials.append(m)
    bpy.ops.object.camera_add(location=center+Vector((-1.4,2.6,1.65))*span)
    cam=bpy.context.object; cam.name='Preview_Camera'; move(cam)
    cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO'; cam.data.ortho_scale=span*1.7; sc.camera=cam
    for name,pos,power,size in [('Key',(-3,4,5),380,3),('Fill',(4,2,3),200,3),('Rim',(1,-3,4),320,2.5)]:
        ld=bpy.data.lights.new(name,'AREA'); ld.energy=power; ld.shape='DISK'; ld.size=size
        o=bpy.data.objects.new(name,ld); studio.objects.link(o); o.location=center+Vector(pos)
        o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
    sc.world.color=(.25,.25,.25)
    sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.use_denoising=True
    sc.render.resolution_x=640; sc.render.resolution_y=640; sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG'
    sc.view_settings.view_transform='AgX'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_distance=span*2
                area.spaces.active.region_3d.view_location=center
                area.spaces.active.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
                area.spaces.active.shading.type='MATERIAL'
    return studio

def finish():
    name=ASSET['name']; bpy.context.view_layer.update(); report=dict(ASSET); report.update(evaluated_report())
    (BASE/'Models').mkdir(exist_ok=True); (BASE/'Preview').mkdir(exist_ok=True)
    (BASE/'Unity/Models').mkdir(parents=True,exist_ok=True)
    if report['degenerateTriangles']: raise RuntimeError(f'{name}: degenerate geometry {report["degenerateTriangles"]}')
    studio=add_studio(report)
    bpy.ops.object.select_all(action='DESELECT'); ROOT.select_set(True); bpy.context.view_layer.objects.active=ROOT
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Models'/('MAYDAY_'+name+'.blend')))
    # Export copies keep the source editable and bake bevel/text/curve geometry.
    export=bpy.data.collections.new('EXPORT_TEMP'); bpy.context.scene.collection.children.link(export)
    graph=bpy.context.evaluated_depsgraph_get(); copies=[]
    exportroot=ROOT.copy(); export.objects.link(exportroot); copies.append(exportroot)
    for o in list(COL.objects):
        if o==ROOT: continue
        if o.type=='EMPTY':
            n=o.copy(); export.objects.link(n); n.parent=exportroot; copies.append(n)
        elif o.type in {'MESH','CURVE','FONT'}:
            e=o.evaluated_get(graph); mesh=bpy.data.meshes.new_from_object(e,preserve_all_data_layers=True,depsgraph=graph)
            n=bpy.data.objects.new(o.name+'_Geometry',mesh); export.objects.link(n)
            n.matrix_world=o.matrix_world; n.parent=exportroot; copies.append(n)
    bpy.ops.object.select_all(action='DESELECT')
    meshes=[o for o in copies if o.type=='MESH']
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0]; bpy.ops.object.join()
    joined=bpy.context.object; joined.name='MAYDAY_'+name+'_Mesh'
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    # A simple UV layout supports later material painting without requiring images now.
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(island_margin=.02); bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    for o in list(export.objects): o.select_set(True)
    bpy.context.view_layer.objects.active=exportroot
    bpy.ops.export_scene.fbx(filepath=str(BASE/'Unity/Models'/('MAYDAY_'+name+'.fbx')),
        use_selection=True,object_types={'MESH','EMPTY'},global_scale=1,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='AUTO',
        use_custom_props=True,mesh_smooth_type='FACE')
    for o in list(export.objects): bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.collections.remove(export)
    report['fbx']='Models/MAYDAY_'+name+'.fbx'
    (BASE/'Models'/('MAYDAY_'+name+'.json')).write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    bpy.context.scene.render.filepath=str(BASE/'Preview'/(name+'.png'))
    bpy.ops.render.render(write_still=True)
    print('MAYDAY_PROP_DONE '+name+' '+str(report['triangles']),flush=True)

