"""Standalone MAYDAY environment assets. Never writes into the game project."""
from pathlib import Path
import bpy, bmesh, json, math, random
from mathutils import Vector
from collections import Counter

ROOT=Path(__file__).resolve().parents[1]
DATA=json.loads((ROOT/'Source'/'geometry.json').read_text(encoding='utf-8'))
for folder in ['Models','Exports','Preview','Review']:(ROOT/folder).mkdir(exist_ok=True)
MAT={};TEMPLATES={};REPORT=[]
COL=None;ROOTOBJ=None
PROP_ANCHOR=None

def material(h):
    if h in MAT:return MAT[h]
    rgb=[int(h[i:i+2],16)/255 for i in [1,3,5]]
    rgba=tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb)+(1,)
    m=bpy.data.materials.new('ENV_'+h[1:]);m.diffuse_color=rgba;m.use_nodes=True
    bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=rgba;bs.inputs['Roughness'].default_value=.88
    m.use_backface_culling=False;MAT[h]=m;return m

def meshdata(name,vertices,faces):
    m=bpy.data.meshes.new(name);m.from_pydata(vertices,[],[ix for ix,col in faces]);m.update()
    colors=list(dict.fromkeys(col for ix,col in faces))
    for col in colors:m.materials.append(material(col))
    for p,(_,col) in zip(m.polygons,faces):p.material_index=colors.index(col)
    bm=bmesh.new();bm.from_mesh(m)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(m);bm.free();m.update()
    return m

def adopt(o,name,col=COL):
    o.name=name
    for c in list(o.users_collection):c.objects.unlink(o)
    COL.objects.link(o);o.parent=ROOTOBJ;return o

def cube(name,pos,size,color,rotation=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=adopt(bpy.context.object,name)
    o.dimensions=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.rotation_euler.z=rotation;o.data.materials.append(material(color));return o

def rod(name,a,b,r,color,vertices=8):
    a,b=Vector(a),Vector(b);dv=b-a
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=r,depth=dv.length,location=(a+b)/2)
    o=adopt(bpy.context.object,name);o.rotation_euler=dv.to_track_quat('Z','Y').to_euler();o.data.materials.append(material(color));return o

def rock(name,pos,radius,seed=1):
    rng=random.Random(seed);bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=pos)
    o=adopt(bpy.context.object,name);o.scale=(radius,radius*.75,radius*.55)
    for v in o.data.vertices:v.co*=rng.uniform(.85,1.16)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(material('#858980'));return o

def ground(asset,x,y):
    # Barycentric elevation of the actual triangulated top surface.
    if PROP_ANCHOR is not None:x+=PROP_ANCHOR[0];y+=PROP_ANCHOR[1]
    vv=asset['vertices']
    for ix,col in asset['faces']:
        if len(ix)!=3:continue
        a,b,c=[vv[i] for i in ix];den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-9:continue
        u=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/den;v=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/den
        if u>=-1e-5 and v>=-1e-5 and u+v<=1.00001:return u*a[2]+v*b[2]+(1-u-v)*c[2]
    return 0

def ruins(d):
    code=d['code'];z=ground(d,0,0)
    wood='#806046';rust='#8E6148';stone='#949A8D'
    if code=='I01':
        # Broken pavement follows the terrain; no functional runway asserted.
        for j,y in enumerate(range(-30,31,5)):
            if j in [3,8]:continue
            vv=[(x,yy,ground(d,x,yy)+.08) for x,yy in [(-3,y-2.1),(3,y-2.1),(3,y+2.1),(-3,y+2.1)]]
            m=meshdata('Broken_pavement',vv,[([0,1,2,3],'#626B62')]);o=bpy.data.objects.new('I01_Abandoned_Runway_Slab',m);COL.objects.link(o);o.parent=ROOTOBJ
            cube('Faded_center_mark',(0,y,ground(d,0,y)+.12),(.19,1.25,.03),'#BCB998')
        for x in [-5,5]:rock('Runway_edge_rubble',(x,10,ground(d,x,10)+.2),.65,int(x+20))
    elif code in ['I02','I08']:
        cube('Ruined_foundation',(0,0,z+.2),(8,7,.6),stone)
        for x,y,height in [(-3,-2,3),(3,-2,1.3),(-3,2,2.1),(3,2,3.4)]:
            cube('Broken_wall_pier',(x,y,z+height/2),(.65,.65,height),stone)
        for y in [-2,2]:cube('Low_ruined_wall',(0,y,z+.7),(6,.4,1.4),stone)
        if code=='I02':
            cube('Rusted_workbench',(0,0,z+1.1),(2.8,1.3,.2),rust)
            for x in [-1,1]:rod('Bench_leg',(x,0,z),(x,0,z+1),.09,rust)
        else:
            rod('Broken_antenna',(0,0,z),(0,0,z+6),.12,rust)
            rod('Antenna_crossbar',(-2,0,z+5),(2,0,z+5),.06,rust)
    elif code=='I03':
        # Open ribs and a fragmented keel evoke a wreck without a warehouse.
        for j,y in enumerate(range(-5,6,2)):
            rod('Wreck_rib_left',(-3,y,z+1),(0,y,z+.2),.16,wood)
            rod('Wreck_rib_right',(0,y,z+.2),(2.5,y,z+1.3),.16,wood)
        rod('Broken_keel',(0,-6,z+.2),(0,6,z+.2),.23,wood)
        for x in [-2,2]:rod('Hull_plank',(x,-5,z+.6),(x,3,z+.7),.16,wood)
        for i in range(3):cube('Washed_cargo',(5+i*1.4,-4,z+.5),(1,.8,1),wood,i*.2)
    elif code=='I04':
        bpy.ops.mesh.primitive_cone_add(vertices=10,radius1=2.1,radius2=1.45,depth=8,location=(0,0,z+4))
        o=adopt(bpy.context.object,'Abandoned_lighthouse');o.data.materials.append(material('#D1C8AC'))
        for zz in [3,5.5]:
            bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=1.8 if zz==3 else 1.65,depth=.65,location=(0,0,z+zz));o=adopt(bpy.context.object,'Weathered_red_band');o.data.materials.append(material('#946B53'))
        for a in range(6):
            t=a*math.tau/6;rod('Empty_lantern_frame',(1.25*math.cos(t),1.25*math.sin(t),z+8),(1.25*math.cos(t),1.25*math.sin(t),z+9.4),.08,rust)
        bpy.ops.mesh.primitive_cone_add(vertices=10,radius1=1.8,radius2=.25,depth=1,location=(0,0,z+9.8));o=adopt(bpy.context.object,'Lantern_roof');o.data.materials.append(material(rust))
    elif code=='I05':
        for x in range(8,30,3):
            h=2.0
            if x!=20:cube('Broken_jetty_plank',(x,0,h),(2.1,4,.25),wood)
            for y in [-1.5,1.5]:rod('Old_pier_pile',(x,y,-2),(x,y,h+.7),.19,wood)
    elif code=='I06':
        for x in [-1.8,1.8]:
            for y in [-1.8,1.8]:rod('Windmill_support',(x,y,z),(x*.25,y*.25,z+7),.2,wood)
        rod('Rusted_windmill_hub',(0,-.5,z+7),(0,-1.3,z+7),.3,rust)
        for a in [0,math.pi/2,math.pi]:
            rod('Remaining_windmill_spar',(0,-1.2,z+7),(3*math.cos(a),-1.2,z+7+3*math.sin(a)),.14,wood)
    elif code=='I07':
        for i in range(4):cube('Quarry_cut_bench',(4-i*3,0,z+i*.8),(7,8,.9),'#7C8380')
        for i in range(12):rock('Quarry_spoil',(-7+i%4*1.5,-5+i//4*1.7,z+.3),1.1,i+401)
        for x in [-2,2]:rod('Abandoned_rail',(x,-8,z+.25),(x,8,z+.25),.07,rust)
    elif code=='I09':
        for y in [-5,-2,1,4]:
            for x in [-3,3]:
                rod('Greenhouse_frame',(x,y,z),(x,y,z+3.3),.08,rust)
                rod('Greenhouse_roof',(x,y,z+3.3),(0,y,z+4.7),.08,rust)
        for x in [-3,3]:rod('Greenhouse_side_rail',(x,-5,z+2),(x,4,z+2),.07,rust)
        rod('Greenhouse_ridge',(0,-5,z+4.7),(0,4,z+4.7),.08,rust)
        for i in range(7):
            o=bpy.data.objects.new('Overgrown_greenhouse_shrub',TEMPLATES['U01']);COL.objects.link(o);o.parent=ROOTOBJ;o.location=(-2+i%3*1.5,-3+i//3*2,z)
    elif code=='S04':
        x,y=0,0;zz=ground(d,x,y)
        rod('Abandoned_camp_pole',(x,y,zz),(x,y,zz+2),.06,wood)
        vv=[(x-2,y-2,zz+.5),(x,y,zz+2),(x+2,y-1,zz+.6),(x+1,y+2,zz+.4)]
        m=meshdata('Torn_camp_tarp',vv,[([0,1,2],'#B9AA7F'),([1,3,2],'#A29470')]);o=bpy.data.objects.new('Abandoned_camp_tarp',m);COL.objects.link(o);o.parent=ROOTOBJ

def start(code,title):
    global COL,ROOTOBJ
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    for c in list(bpy.data.collections):bpy.data.collections.remove(c)
    COL=bpy.data.collections.new('ASSET_'+code);bpy.context.scene.collection.children.link(COL)
    ROOTOBJ=bpy.data.objects.new('MAYDAY_'+code,None);COL.objects.link(ROOTOBJ)
    ROOTOBJ['title_ko']=title;ROOTOBJ['blueprint']='v004 vegetation / v002 revised island forms';ROOTOBJ['status']='Standalone model; not integrated into game'
    sc=bpy.context.scene;sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1

def stage(code,island):
    sc=bpy.context.scene;stagecol=bpy.data.collections.new('PREVIEW_ONLY_NOT_EXPORTED');sc.collection.children.link(stagecol)
    def move(o):
        for c in list(o.users_collection):c.objects.unlink(o)
        stagecol.objects.link(o)
    bounds=[o.matrix_world@Vector(c) for o in COL.objects if o.type=='MESH' for c in o.bound_box]
    mn=Vector(tuple(min(v[i] for v in bounds) for i in range(3)));mx=Vector(tuple(max(v[i] for v in bounds) for i in range(3)))
    span=max(mx.x-mn.x,mx.y-mn.y,(mx.z-mn.z)*1.25);target=Vector(((mn.x+mx.x)/2,(mn.y+mx.y)/2,max(0,(mn.z+mx.z)/2)))
    bpy.ops.object.camera_add(location=target+Vector((.95,-1.4,1.05))*span)
    camera=bpy.context.object;move(camera);camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=span*1.30;sc.camera=camera
    if island:
        bpy.ops.mesh.primitive_plane_add(size=span*200,location=(0,0,-.13));o=bpy.context.object;move(o);o.name='Preview_ocean_not_part_of_asset';o.data.materials.append(material('#4DAEB2'))
    sc.render.engine='BLENDER_WORKBENCH';sc.render.resolution_x=1000;sc.render.resolution_y=800;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG';sc.render.film_transparent=not island
    shading=sc.display.shading;shading.light='STUDIO';shading.studio_light='paint.sl';shading.color_type='MATERIAL';shading.show_shadows=True;shading.show_cavity=True;shading.cavity_type='BOTH';shading.curvature_ridge_factor=.45;shading.curvature_valley_factor=.65
    shading.background_type='WORLD';sc.world.color=(.8,.85,.8)
    sc.view_settings.view_transform='Standard'
    return mn,mx

def deliver(code,title,island=False):
    bpy.context.view_layer.update();mn,mx=stage(code,island)
    objects=[o for o in COL.objects if o.type=='MESH'];meshes=set(o.data for o in objects)
    stats={'code':code,'title':title,'mesh_objects':len(objects),'unique_meshes':len(meshes),'vertices_instanced':sum(len(o.data.vertices) for o in objects),'triangles_instanced':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects),'dimensions_m':[round(mx[i]-mn[i],3) for i in range(3)],'blend':f'Models/MAYDAY_{code}.blend','glb':f'Exports/MAYDAY_{code}.glb'}
    for m in meshes:
        assert all(math.isfinite(c) for v in m.vertices for c in v.co)
        assert all(p.area>1e-10 for p in m.polygons),(code,m.name,'degenerate face')
    if island:
        terrain=next(o for o in objects if o.name.endswith('_Terrain'))
        bm=bmesh.new();bm.from_mesh(terrain.data);assert all(e.is_manifold for e in bm.edges),(code,'open terrain');bm.free()
        stats['terrain_closed_manifold']=True
    bpy.ops.object.select_all(action='DESELECT')
    for o in COL.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=ROOTOBJ
    bpy.ops.export_scene.gltf(filepath=str(ROOT/'Exports'/f'MAYDAY_{code}.glb'),export_format='GLB',use_selection=True,export_yup=True,export_cameras=False,export_lights=False)
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Models'/f'MAYDAY_{code}.blend'))
    sc=bpy.context.scene;sc.render.filepath=str(ROOT/'Preview'/f'{code}.png');bpy.ops.render.render(write_still=True)
    if island:
        oldpos=sc.camera.location.copy();oldrot=sc.camera.rotation_euler.copy()
        sc.camera.location=((mn.x+mx.x)/2,(mn.y+mx.y)/2,mx.z+300);sc.camera.rotation_euler=(0,0,0)
        sc.render.filepath=str(ROOT/'Preview'/f'{code}_Top.png');bpy.ops.render.render(write_still=True)
        sc.camera.location=oldpos;sc.camera.rotation_euler=oldrot
    REPORT.append(stats);(ROOT/'Review'/'model_report.json').write_text(json.dumps(REPORT,ensure_ascii=False,indent=2),encoding='utf-8')
    print('ASSET_COMPLETE',code,flush=True)

bpy.ops.wm.read_factory_settings(use_empty=False)
for code,d in DATA['plants'].items():TEMPLATES[code]=meshdata('VEG_'+code,d['vertices'],d['faces'])
for code,d in DATA['plants'].items():
    start(code,d['title']);o=bpy.data.objects.new(code,TEMPLATES[code]);COL.objects.link(o);o.parent=ROOTOBJ;deliver(code,d['title'])
for d in DATA['islands']:
    code=d['code'];start(code,d['title'])
    m=meshdata(code+'_Terrain',d['vertices'],d['faces']);o=bpy.data.objects.new(code+'_Terrain',m);COL.objects.link(o);o.parent=ROOTOBJ
    for i,p in enumerate(d['instances']):
        o=bpy.data.objects.new(f"{p['code']}_{i:03d}",TEMPLATES[p['code']]);COL.objects.link(o);o.parent=ROOTOBJ
        x,y,z=p['pos'];o.location=(x,y,ground(d,x,y));o.scale=(p['scale'],)*3;o.rotation_euler.z=p['rotation'];o['vegetation_family']=p['code']
    if code in ['I02','I04','I07','I08']:
        rng=random.Random(sum(map(ord,code)))
        for i in range(15 if code=='S02' else 7):
            x=rng.uniform(-d['rx']*.65,d['rx']*.65);y=rng.uniform(-d['ry']*.65,d['ry']*.65)
            zz=ground(d,x,y)
            if zz>1 and max(abs(ground(d,x+dx,y+dy)-zz) for dx,dy in [(2,0),(-2,0),(0,2),(0,-2)])<1.4:rock('Fractured_outcrop',(x,y,zz+.1),rng.uniform(1.3,3.0),i+91)
    if d['kind']=='gravel':
        rng=random.Random(91)
        for i in range(48):
            x=rng.uniform(-d['rx']*.7,d['rx']*.7);y=rng.uniform(2,d['ry']*.5)
            zz=ground(d,x,y)
            if zz>.1:rock('Gravel',(x,y,zz+.05),rng.uniform(.12,.4),i)
        for x,y in [(6,-4),(19,-3),(27,-2)]:
            if ground(d,x,y)>.2 and ground(d,x+3,y+1)>.2:rod('Driftwood',(x,y,ground(d,x,y)+.15),(x+3,y+1,ground(d,x+3,y+1)+.15),.17,'#94754F')
    existing=set(COL.objects);PROP_ANCHOR=d['anchor'];ruins(d);PROP_ANCHOR=None
    for obj in set(COL.objects)-existing:obj.location.x+=d['anchor'][0];obj.location.y+=d['anchor'][1]
    ROOTOBJ['landform']=d['form'];ROOTOBJ['mature_trees']=d['mature_trees_actual']
    deliver(code,d['title'],True)
print('ALL_MODELS_COMPLETE',len(REPORT),flush=True)
