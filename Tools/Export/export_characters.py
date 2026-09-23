"""Bake evaluated MAYDAY IK rigs into portable FBX. Never saves source blends.
Run: blender -b -t 2 --python export_characters.py -- Pilot [source-root] [delivery-root]
"""
import bpy, json, sys, math, hashlib
from pathlib import Path
from mathutils import Matrix, Vector

ARGS=sys.argv[sys.argv.index('--')+1:]
ROLE=ARGS[0]
DELIVERY=Path(ARGS[2]) if len(ARGS)>2 else Path(__file__).resolve().parents[2]
SOURCE=Path(ARGS[1]) if len(ARGS)>1 else (DELIVERY if (DELIVERY/'ArtSource').exists() else DELIVERY.parent)/'ArtSource/Blender/Characters/Phase2_RigAnimation/v001'
SOURCE_FILE=SOURCE/ROLE/f'MAYDAY_{ROLE}_RigAnimation.blend'
OUT=DELIVERY/'Assets/MAYDAY/Models/Characters'/ROLE
OUT.mkdir(parents=True,exist_ok=True)
PROPOUT=DELIVERY/'Assets/MAYDAY/Models/Props'; PROPOUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(SOURCE_FILE))
scene=bpy.context.scene; scene.render.fps=30
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
assert max(abs(rig.matrix_world[i][j]-(1 if i==j else 0)) for i in range(4) for j in range(4))<1e-5
old_actions=[a for a in bpy.data.actions if a.name.startswith(ROLE+'_') and a.get('MAYDAY_metadata')]
mapping={'Root':'CTRL_root',**{b.name:b.name for b in rig.data.bones if b.name.startswith('DEF_')},'Prop':'CTRL_prop'}
samples={}; clipmeta=[]
for a in sorted(old_actions,key=lambda a:a.name):
    rig.animation_data.action=a
    if a.slots:rig.animation_data.action_slot=a.slots[0]
    meta=json.loads(a['MAYDAY_metadata']); frames=[]; modes=[]
    for f in range(meta['frame_start'],meta['frame_end']+1):
        scene.frame_set(f); bpy.context.view_layer.update()
        ev=rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
        frames.append((f,{dst:ev.pose.bones[src].matrix.copy() for dst,src in mapping.items()}))
        modes.append(int(round(rig.get('prop_mode',0))))
    assert len(set(modes))==1,(a.name,'animated prop modes need event support',set(modes))
    samples[a.name]=frames
    rootinfo=meta.get('root_motion','')
    rootinfo={'JumpStart':'vertical takeoff 0 to 0.26 m','Land':'vertical landing 0.26 to 0 m','JumpAir':'held airborne root height 0.26 m','Celebrate':'includes 0.04 m vertical hop'}.get(meta['name'],rootinfo)
    clipmeta.append(dict(name=a.name,motion=meta['name'],firstFrame=meta['frame_start'],lastFrame=meta['frame_end'],loop=meta['loop'],inPlace=meta.get('in_place',True),speed=meta.get('speed_m_s',0),propMode=modes[0],rootMotion=rootinfo,duration=(meta['frame_end']-meta['frame_start'])/30))
    print('SAMPLED',a.name,len(frames),flush=True)
rig.animation_data.action=None; rig.data.pose_position='REST'; bpy.context.view_layer.update()

def curves(a):
    for layer in a.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves

def select_only(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.hide_set(False);o.hide_viewport=False;o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]

def material_manifest(objects):
    mats={m.name:m for o in objects for m in o.data.materials if m}
    result=[]
    for name,m in sorted(mats.items()):
        bs=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.use_nodes else None
        color=list(bs.inputs['Base Color'].default_value if bs else m.diffuse_color)
        result.append(dict(name=name,color=color,roughness=float(bs.inputs['Roughness'].default_value if bs else m.roughness),metallic=float(bs.inputs['Metallic'].default_value if bs else m.metallic)))
    return result

def copy_mesh(o, transform=None):
    c=o.copy();c.data=o.data.copy();scene.collection.objects.link(c)
    c.animation_data_clear();c.hide_viewport=False;c.hide_render=False;c.hide_set(False)
    mat=o.matrix_world.copy() if transform is None else transform
    c.parent=None;c.matrix_world=mat
    select_only([c])
    for mod in list(c.modifiers):
        if mod.type=='ARMATURE':c.modifiers.remove(mod)
        else:bpy.ops.object.modifier_apply(modifier=mod.name)
    return c

def join_meshes(objects,name):
    select_only(objects);bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    return o

def export(path,objects,animation=False):
    select_only(objects)
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH','ARMATURE','EMPTY'},
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        use_space_transform=True,bake_space_transform=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',
        add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,
        armature_nodetype='NULL',bake_anim=animation,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=animation,bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0,
        path_mode='AUTO',embed_textures=False,use_custom_props=False)

# Props are separate static assets. Their scaled coordinates are local to Prop's HEAD.
props=[]; prop_objects=[o for o in bpy.data.objects if o.type=='MESH' and o.get('mayday_phase2_prop')]
all_materials=[]
for key in sorted(set(o['mayday_phase2_prop'] for o in prop_objects)):
    originals=[o for o in prop_objects if o['mayday_phase2_prop']==key]
    copies=[copy_mesh(o,Matrix.Diagonal((float(o.get('original_geometry_scale',1)),)*3+(1,))) for o in originals]
    obj=join_meshes(copies,ROLE+'_'+key)
    all_materials+=material_manifest([obj])
    file=PROPOUT/(ROLE+'_'+key+'.fbx');export(file,[obj])
    props.append(dict(key=key,mode=int(originals[0]['prop_mode_value']),model=file.relative_to(DELIVERY).as_posix()))
    bpy.data.objects.remove(obj,do_unlink=True)

# Flatten static non-skin modifiers, keep authored weights, combine material slots.
charcol=bpy.data.collections['CHARACTER']
copies=[copy_mesh(o) for o in list(charcol.all_objects) if o.type=='MESH']
mesh=join_meshes(copies,ROLE+'_Body')
all_materials+=material_manifest([mesh])

data=bpy.data.armatures.new(ROLE+'_GameSkeleton')
game=bpy.data.objects.new(ROLE+'_Skeleton',data);scene.collection.objects.link(game)
select_only([game]);bpy.ops.object.mode_set(mode='EDIT')
for dst,src in mapping.items():
    old=rig.data.bones[src];b=data.edit_bones.new(dst)
    # A newly created edit bone has zero length: setting its matrix first loses
    # the orientation. Establish length before copying the complete bind basis.
    b.length=old.length;b.matrix=old.matrix_local.copy();b.use_deform=True
for dst,src in mapping.items():
    if dst=='Root':continue
    parent=rig.data.bones[src].parent
    parentname=parent.name if parent and parent.name.startswith('DEF_') else 'Root'
    data.edit_bones[dst].parent=data.edit_bones[parentname]
bpy.ops.object.mode_set(mode='OBJECT')
resterr=max(abs(data.bones[dst].matrix_local[i][j]-rig.data.bones[src].matrix_local[i][j]) for dst,src in mapping.items() for i in range(4) for j in range(4))
assert resterr<2e-5,('Bind/rest skeleton mismatch',resterr)
mesh.parent=game
mod=mesh.modifiers.new('Game skin','ARMATURE');mod.object=game;mod.use_deform_preserve_volume=False
for b in game.pose.bones:b.rotation_mode='QUATERNION'
game.animation_data_create()
new_actions=[]; maxerr=0
for old in old_actions:old.name='SOURCE_'+old.name
for name,frames in samples.items():
    a=bpy.data.actions.new(name);a.use_fake_user=True;game.animation_data.action=a
    prev={}
    for f,world in frames:
        for b in game.pose.bones:
            parent=b.parent
            kwargs={} if parent is None else dict(parent_matrix=world[parent.name],parent_matrix_local=parent.bone.matrix_local)
            basis=b.bone.convert_local_to_pose(world[b.name],b.bone.matrix_local,invert=True,**kwargs)
            loc,quat,scale=basis.decompose()
            if b.name in prev:quat.make_compatible(prev[b.name])
            prev[b.name]=quat.copy();b.location=loc;b.rotation_quaternion=quat;b.scale=scale
            for p in ('location','rotation_quaternion','scale'):b.keyframe_insert(data_path=p,frame=f,group=b.name)
        scene.frame_set(f);bpy.context.view_layer.update()
        ev=game.evaluated_get(bpy.context.evaluated_depsgraph_get())
        for b in ev.pose.bones:
            err=max(abs(b.matrix[i][j]-world[b.name][i][j]) for i in range(4) for j in range(4));maxerr=max(maxerr,err)
    for fc in curves(a):
        for k in fc.keyframe_points:k.interpolation='LINEAR'
    new_actions.append(a);print('BAKED',name,'max matrix error',maxerr,flush=True)
assert maxerr<1e-4,maxerr

# Only game-compatible baked takes remain during export, so IK actions cannot leak into the FBX.
for o in list(bpy.data.objects):
    if o not in (mesh,game):bpy.data.objects.remove(o,do_unlink=True)
for a in list(bpy.data.actions):
    if a not in new_actions:bpy.data.actions.remove(a)
game.animation_data.action=next(a for a in new_actions if a.name==ROLE+'_Idle')
scene.frame_set(1)
file=OUT/(ROLE+'.fbx');export(file,[game,mesh],True)
manifest=dict(role=ROLE,model=file.relative_to(DELIVERY).as_posix(),rootBone='Root',propBone='Prop',fps=30,
    clips=clipmeta,props=props,materials=list({m['name']:m for m in all_materials}.values()),
    source=SOURCE_FILE.name,sourceSha256=hashlib.sha256(SOURCE_FILE.read_bytes()).hexdigest(),
    export=dict(boneCount=len(data.bones),meshCount=1,vertices=len(mesh.data.vertices),triangles=sum(len(p.vertices)-2 for p in mesh.data.polygons),bakedFrames=sum(len(x) for x in samples.values()),maxRestMatrixError=resterr,maxPoseMatrixError=maxerr,skinning='Linear FBX weights plus runtime DQ component',sourceSkinning='Dual quaternion (Blender)',sourceForward='+Y',fbxAxisForward='-Z',fbxAxisUp='Y'))
(OUT/(ROLE+'.json')).write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('COMPLETE',ROLE,file.stat().st_size,json.dumps(manifest['export']),flush=True)
