"""Bake approved Blender models for Unity. Source .blend files remain unchanged.
Run with Blender --background --python this_file.py. No game or tests are run.
"""
from pathlib import Path
import bpy, bmesh, math, struct, json, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mathutils import noise

PROJECT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(Path(__file__).resolve().parent))
from foliage_geometry import rebuild_foliage
SOURCE=PROJECT.parent/'MAYDAY/ArtSource/Blender/Environment'
OUT=PROJECT/'Assets/MaydayIslands/Editor/EnvironmentSource'
OUT.mkdir(parents=True,exist_ok=True)
records=[]
coast_records=[]
foliage_records={}
DEFS={d['code']:d for version in ['v002','v004'] for d in json.loads((SOURCE/version/'Source/geometry.json').read_text(encoding='utf-8'))['islands']}

def rect_distance(x,z,x0,x1,z0,z1):
    return math.hypot(max(x0-x,0,x-x1),max(z0-z,0,z-z1))

def runway_weight(x,z):
    d=min(rect_distance(x,z,-19,19,-205,205),rect_distance(x,z,-94,9,-145,-62))
    t=max(0,min(1,d/24))
    return 1-t*t*(3-2*t)

def weather_coast(terrain, code, major, runway, anchor):
    """Reshape the real coast, keeping the closed mesh and protected airfield intact."""
    bm=bmesh.new();bm.from_mesh(terrain.data);bm.normal_update()
    before=len(bm.verts);samples=[];ledges=[]
    # Inland shelf rims can read as a cut slab too; weather only sharp convex/concave
    # junctions with an upward-facing surface, leaving broad slopes undisturbed.
    for edge in bm.edges:
        if len(edge.link_faces)!=2:continue
        a,b=(v.co for v in edge.verts);n0,n1=(f.normal for f in edge.link_faces)
        if min(a.z,b.z)<.15 or max(n0.z,n1.z)<.35 or n0.dot(n1)>.55:continue
        count=max(1,math.ceil((b-a).length/1.5))
        ledges.extend(a.lerp(b,n/count) for n in range(count+1))
    for face in bm.faces:
        hits=[]
        for edge in face.edges:
            a,b=(v.co for v in edge.verts)
            if (a.z>.09)==(b.z>.09):continue
            hits.append(a.lerp(b,(.09-a.z)/(b.z-a.z)))
        if len(hits)==2:
            count=max(1,math.ceil((hits[1]-hits[0]).length/1.5))
            samples.extend(hits[0].lerp(hits[1],n/count) for n in range(count+1))
    if not samples:bm.free();return
    coast=KDTree(len(samples))
    for i,p in enumerate(samples):coast.insert(Vector((p.x,p.y,0)),i)
    coast.balance();width=11 if major else 7;resolution=4.5 if major else 2.4
    rims=KDTree(len(ledges)) if ledges else None
    if rims:
        for i,p in enumerate(ledges):rims.insert(p,i)
        rims.balance()
    def weight(p):
        if p.z < -4:return 0
        if runway and runway_weight(p.x,p.y)>0:return 0
        distance=coast.find(Vector((p.x,p.y,0)))[2]
        w=max(0,1-distance/width);w=w*w*(3-2*w)
        if rims:
            rim=max(0,1-rims.find(p)[2]/(5 if major else 3.5))
            w=max(w,rim*rim*(3-2*rim)*.85)
        # Leave the supply landing itself level; trees are grounded after this pass.
        protection=max(0,min(1,(math.hypot(p.x-anchor.x,p.y-anchor.y)-3)/4))
        return w*protection
    # Shared midpoint indices let both adjacent triangles split the same edge.
    # Explicit triangle templates also avoid overlapping faces at partial subdivisions.
    for _ in range(4):
        edges=[e for e in bm.edges if e.calc_length()>resolution and
               (weight(e.verts[0].co)>.015 or weight(e.verts[1].co)>.015 or weight((e.verts[0].co+e.verts[1].co)*.5)>.015)]
        if not edges:break
        bm.verts.index_update()
        points=[v.co.copy() for v in bm.verts];midpoints={};faces=[]
        for edge in edges:
            a,b=(v.index for v in edge.verts);key=tuple(sorted((a,b)))
            midpoints[key]=len(points);points.append((points[a]+points[b])*.5)
        for face in bm.faces:
            ids=[v.index for v in face.verts]
            mids=[midpoints.get(tuple(sorted((ids[i],ids[(i+1)%3])))) for i in range(3)]
            splits=sum(m is not None for m in mids)
            if splits==0:parts=[ids]
            elif splits==3:
                a,b,c=ids;ab,bc,ca=mids
                parts=[(a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca)]
            else:
                first=next(i for i in range(3) if mids[i] is not None and (splits==1 or mids[(i+1)%3] is not None))
                a,b,c=[ids[(first+i)%3] for i in range(3)]
                ab=mids[first]
                if splits==1:parts=[(a,ab,c),(ab,b,c)]
                else:
                    bc=mids[(first+1)%3];parts=[(a,ab,c),(ab,bc,c),(ab,b,bc)]
            faces.extend((part,face.material_index) for part in parts)
        bm.free();bm=bmesh.new()
        verts=[bm.verts.new(p) for p in points]
        for ids,material in faces:
            face=bm.faces.new([verts[i] for i in ids]);face.material_index=material
        bm.normal_update()
    weights={v:weight(v.co) for v in bm.verts}
    for _ in range(5):
        edits=[]
        for v,w in weights.items():
            if w<.001:continue
            neighbours=[e.other_vert(v).co for e in v.link_edges]
            if not neighbours:continue
            average=sum(neighbours,Vector())/len(neighbours)
            edits.append((v,v.co.lerp(average,.30*w)))
        for v,p in edits:v.co=p
    bm.normal_update();changed=0
    for v,w in weights.items():
        if w<.001:continue
        p=v.co.copy();out=Vector((v.normal.x,v.normal.y,0))
        if out.length>.0001:out.normalize()
        broad=noise.noise(Vector((p.x*.16,p.y*.16,p.z*.10)))
        fine=noise.noise(Vector((p.x*.61+14,p.y*.61-7,p.z*.29)))
        amplitude=2.5 if major else 1.65
        # An irregular foot slopes into the sea, rather than a vertical extrusion at the waterline.
        foot=max(0,1-abs(p.z-.15)/4)*(2.5 if major else 1.65)
        v.co+=out*w*(foot+amplitude*(broad*.8+fine*.3))
        v.co.z+=w*(.45 if major else .28)*fine*max(0,min(1,(p.z+1)/3))
        changed+=1
    bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.normal_update()
    boundary=sum(1 for e in bm.edges if e.is_boundary)
    nonmanifold=sum(1 for e in bm.edges if not e.is_manifold)
    if boundary or nonmanifold:
        bm.free();raise RuntimeError(f'{code}: coastal authoring left {boundary} open / {nonmanifold} nonmanifold edges')
    coast_records.append({'code':code,'verticesBefore':before,'verticesAfter':len(bm.verts),'coastalVerticesShaped':changed,'openEdges':boundary,'nonmanifoldEdges':nonmanifold})
    bm.to_mesh(terrain.data);bm.free();terrain.data.update()

def unified_airfield(terrain,bvh):
    """One closed height surface: no second coplanar foundation under the strip."""
    step=2.0
    lo=[min(v.co[i] for v in terrain.data.vertices) for i in range(2)]
    hi=[max(v.co[i] for v in terrain.data.vertices) for i in range(2)]
    lo=[min(lo[0],-120),min(lo[1],-232)];hi=[max(hi[0],46),max(hi[1],232)]
    x0=math.floor(lo[0]/step)*step;y0=math.floor(lo[1]/step)*step
    nx=math.ceil((hi[0]-x0)/step)+1;ny=math.ceil((hi[1]-y0)/step)+1
    vertices=[];faces=[];colors=[];indices={}
    earth=bpy.data.materials.new('Graded_earth');earth.diffuse_color=(.255,.28,.125,1)
    mats=list(terrain.data.materials)+[earth];earth_index=len(mats)-1
    surface_material={}
    for ix in range(nx):
        for iy in range(ny):
            x,y=x0+ix*step,y0+iy*step
            hit=bvh.ray_cast(Vector((x,y,200)),Vector((0,0,-1)),300)
            w=runway_weight(x,y)
            if hit[0] is None and w<=0:continue
            base=hit[0].z if hit[0] is not None else -2
            height=base*(1-w)+12*w
            if w>0:height=max(height,-2+14*w)
            material=terrain.data.polygons[hit[2]].material_index if hit[0] is not None else earth_index
            if w>.85:material=earth_index
            indices[ix,iy]=len(vertices);vertices.append((x,y,height));surface_material[ix,iy]=material
    for ix in range(nx-1):
        for iy in range(ny-1):
            for coords in [[(ix,iy),(ix+1,iy),(ix+1,iy+1)],[(ix,iy),(ix+1,iy+1),(ix,iy+1)]]:
                if all(k in indices for k in coords):
                    faces.append([indices[k] for k in coords]);colors.append(surface_material[coords[0]])
    # Close every exterior shore and internal channel boundary at the seabed.
    from collections import Counter
    counts=Counter(tuple(sorted((f[i],f[(i+1)%3]))) for f in faces for i in range(3))
    boundaries=[(f[i],f[(i+1)%3]) for f in faces for i in range(3) if counts[tuple(sorted((f[i],f[(i+1)%3]))) ]==1]
    top_count=len(vertices);floor=min(-6,min(v[2] for v in vertices)-1)
    vertices += [(v[0],v[1],floor) for v in vertices[:top_count]]
    tops=list(faces);topcolors=list(colors)
    for f,c in zip(tops,topcolors):faces.append([i+top_count for i in reversed(f)]);colors.append(c)
    for a,b in boundaries:
        faces.extend([[b,a,a+top_count],[b,a+top_count,b+top_count]]);colors.extend([earth_index,earth_index])
    mesh=bpy.data.meshes.new(terrain.name+'_Unified');mesh.from_pydata(vertices,[],faces)
    for m in mats:mesh.materials.append(m)
    for p,c in zip(mesh.polygons,colors):p.material_index=c
    mesh.update();terrain.data=mesh

for code in [f'I{i:02}' for i in range(1,10)]+[f'S{i:02}' for i in range(1,55) if i not in [22,27,28,31,47]]:
    major=code.startswith('I'); runway=code in ['I01','I06','I09']
    version='v002' if major else 'v004'
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE/version/'Models'/f'MAYDAY_{code}.blend'))
    collection=bpy.data.collections.get('ASSET_'+code)
    objs=[o for o in collection.all_objects if o.type=='MESH']
    foliage_cache={};uv_cache={}
    for o in objs:
        family=o.get('vegetation_family') or (o.name[:3] if o.name[:3] in ['P01','B01','B02','W01','U01','U02'] else None)
        if not family:continue
        variant=sum(map(ord,o.name))%4;key=(o.data.name,family,variant)
        if key not in foliage_cache:foliage_cache[key]=rebuild_foliage(o.data,family,variant)
        o.data=foliage_cache[key]
        if family not in foliage_records:
            mesh=o.data;mesh.calc_loop_triangles();preview=[];preview_uv=[]
            uv_cache[mesh.name]=[tuple(loop.uv) for loop in mesh.uv_layers.active.data]
            for tri in mesh.loop_triangles:
                col=tuple(max(0,min(255,round(c*255))) for c in mesh.materials[tri.material_index].diffuse_color)
                for idx,loop in zip(reversed(tri.vertices),reversed(tri.loops)):
                    q=mesh.vertices[idx].co;preview.append((q.x,q.z,q.y,*col))
                    preview_uv.append(uv_cache[mesh.name][loop])
            folder=OUT/'Foliage';folder.mkdir(exist_ok=True)
            with (folder/f'{family}.bytes').open('wb') as f:
                f.write(struct.pack('<i',len(preview)))
                for vertex in preview:f.write(struct.pack('<fffBBBB',*vertex))
            with (folder/f'{family}-uv.bytes').open('wb') as f:
                f.write(struct.pack('<i',len(preview_uv)))
                for uv in preview_uv:f.write(struct.pack('<ff',*uv))
            foliage_records[family]={'family':family,'triangles':len(preview)//3,'variants':4}
    if '--foliage-preview' in sys.argv and len(foliage_records)==6:
        print('FOLIAGE_PREVIEW_COMPLETE',flush=True)
        sys.exit(0)
    terrain=next(o for o in objs if 'Terrain' in o.name)
    original=terrain.data.copy()
    radius=max(math.hypot(v.co.x,v.co.y) for v in original.vertices)
    sx,sz=(2,3) if major else (40/radius,40/radius)
    # Refine only the terrain, to grade the flight strip and small supply clearing.
    bm=bmesh.new();bm.from_mesh(terrain.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    if major:
        bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=2,use_grid_fill=True)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(terrain.data);bm.free()
    for v in terrain.data.vertices:
        v.co.x*=sx;v.co.y*=sz
        if not major:v.co.z*=sx
    terrain.data.update()
    vv=[v.co.copy() for v in terrain.data.vertices]
    ff=[list(p.vertices) for p in terrain.data.polygons]
    bvh=BVHTree.FromPolygons(vv,ff,all_triangles=True)
    def ground(x,z):
        hit=bvh.ray_cast(Vector((x,z,150)),Vector((0,0,-1)),200)
        return hit[0].z if hit[0] is not None else -10
    # Favor a low, broad coastal patch, rather than the origin (often a lagoon).
    candidates=[]
    for p in terrain.data.polygons:
        if p.normal.z<.92 or p.center.z<.6:continue
        c=p.center
        samples=[ground(c.x+dx,c.y+dz) for dx,dz in [(0,0),(6,0),(-6,0),(0,6),(0,-6),(4,4),(-4,-4)]]
        if min(samples)<.3:continue
        score=max(samples)*3+(max(samples)-min(samples))*12+abs(c.x)*.015+max(0,c.y)*.02
        candidates.append((score,c.copy()))
    if not candidates:
        candidates=[(p.center.z,p.center.copy()) for p in terrain.data.polygons if p.normal.z>.7 and p.center.z>.4]
    anchor=min(candidates,key=lambda t:t[0])[1]
    if runway:anchor=Vector((-68,-80,12))
    if runway:unified_airfield(terrain,bvh)
    else:
        for v in terrain.data.vertices:
            x,z,y=v.co
            if y<-.2:continue
            w=max(0,min(1,(12-math.hypot(x-anchor.x,z-anchor.y))/5))
            w=w*w*(3-2*w)
            v.co.z=y*(1-w)+anchor.z*w
    terrain.data.update()
    weather_coast(terrain,code,major,runway,anchor)
    final_bvh=BVHTree.FromPolygons([v.co.copy() for v in terrain.data.vertices],[list(p.vertices) for p in terrain.data.polygons])
    def final_ground(x,y):
        hit=final_bvh.ray_cast(Vector((x,y,200)),Vector((0,0,-1)),300)
        return hit[0].z if hit[0] is not None else None
    source_anchor=DEFS[code].get('anchor',[0,0])
    ax,ay=source_anchor[:2];feature_ground=ground(ax*sx,ay*sz)
    feature_x,feature_y=ax*sx,ay*sz
    if runway and code!='I01' and runway_weight(feature_x,feature_y)>.05:
        # Keep the island's landmark, moving the complete structure beside the strip.
        spots=[]
        for x in range(-140,141,8):
            for y in range(-160,161,8):
                if runway_weight(x,y)>.001:continue
                hit=final_bvh.ray_cast(Vector((x,y,200)),Vector((0,0,-1)),300)
                if hit[0] is not None and hit[0].z>1 and hit[1].z>.90:
                    samples=[final_ground(x+dx,y+dy) for dx,dy in [(5,0),(-5,0),(0,5),(0,-5)]]
                    if any(h is None for h in samples) or max(samples)-min(samples)>1.2:continue
                    spots.append((math.hypot(x-feature_x,y-feature_y)+hit[0].z*2,x,y))
        if not spots:raise RuntimeError('No clear landmark site for '+code)
        _,feature_x,feature_y=min(spots)
    feature_z=final_ground(feature_x,feature_y)
    if feature_z is None:feature_z=feature_ground
    groups={'Terrain':[],'Vegetation':[],'Relics':[]};foliage_uv=[]
    trunks=[];tree_capsules=[]
    for o in objs:
        plant=o.get('vegetation_family') or (o.name[:3] if o.name[:3] in ['P01','B01','B02','W01','U01','U02'] else None)
        isterrain=o==terrain
        loc=o.matrix_world.translation
        px,pz=loc.x*sx,loc.y*sz
        scattered=any(o.name.startswith(n) for n in ['Fractured_outcrop','Gravel','Loose_gravel','Driftwood','Runway_edge_rubble'])
        # Remove authored decorative I01 paving in favor of the usable full-size strip.
        if code=='I01' and any(s in o.name for s in ['Runway','center_mark']):continue
        if (plant or scattered) and runway and runway_weight(px,pz)>.05:continue
        if plant and math.hypot(px-anchor.x,pz-anchor.y)<12:continue
        if plant and (major and code!='I01' or code=='S04') and math.hypot(px-feature_x,pz-feature_y)<(16 if major else 8*sx):continue
        g='Terrain' if isterrain else 'Vegetation' if plant else 'Relics'
        mesh=o.data;mesh.calc_loop_triangles()
        if plant and mesh.name not in uv_cache:
            uv_cache[mesh.name]=[tuple(loop.uv) for loop in mesh.uv_layers.active.data]
        vertices=[]
        size=1.25 if major else sx
        landing=final_ground(px,pz)
        base_z=loc.z if major else loc.z*sx
        grounded_z=base_z if landing is None else landing
        if plant and (landing is None or landing<.05):continue
        for v in mesh.vertices:
            q=o.matrix_world@v.co
            if not isterrain:
                if plant:
                    q=Vector((px+(q.x-loc.x)*size,pz+(q.y-loc.y)*size,grounded_z+(q.z-loc.z)*size))
                    above=q.z-grounded_z
                    if above<.5*size:
                        floor=final_ground(q.x,q.y)
                        if floor is not None:q.z+=max(-size*.6,min(size*.6,floor-grounded_z))*max(0,min(1,1-above/(.5*size)))
                elif scattered:
                    old_floor=ground(px,pz)
                    delta=0 if landing is None else landing-old_floor
                    q=Vector((px+(q.x-loc.x)*size,pz+(q.y-loc.y)*size,base_z+(q.z-loc.z)*size+delta))
                else:
                    # The whole ruin uses one anchor: scaling each beam's position
                    # separately broke roofs, lighthouse bands, ribs and pier joints.
                    original_floor=feature_ground if major else feature_ground/sx
                    q=Vector((feature_x+(q.x-ax)*size,feature_y+(q.y-ay)*size,feature_z+(q.z-original_floor)*size))
            vertices.append(q)
        if plant and plant not in ['U01','U02']:
            trunks.append([px,grounded_z,pz,.28*size, max(1.2*size,min(7*size,max(v.z for v in vertices)-grounded_z))])
            segments=list(mesh.get('wood_segments',[]))
            for segment in range(0,len(segments),7):
                endpoints=[]
                for offset in [0,3]:
                    q=o.matrix_world@Vector(segments[segment+offset:segment+offset+3])
                    endpoints.extend([px+(q.x-loc.x)*size,grounded_z+(q.z-loc.z)*size,pz+(q.y-loc.y)*size])
                tree_capsules.append((*endpoints,segments[segment+6]*size*max(o.scale.x,o.scale.y)))
        for tri in mesh.loop_triangles:
            mat=mesh.materials[tri.material_index] if mesh.materials else None
            rgba=mat.diffuse_color if mat else (.5,.5,.5,1)
            # Store linear vertex colors for the URP lighting shader.
            col=tuple(max(0,min(255,round(c*255))) for c in rgba)
            for idx,loop in zip(reversed(tri.vertices),reversed(tri.loops)):
                q=vertices[idx];groups[g].append((q.x,q.z,q.y,*col))
                if g=='Vegetation':foliage_uv.append(uv_cache[mesh.name][loop])
    with (OUT/f'{code}-foliage-uv.bytes').open('wb') as f:
        f.write(struct.pack('<i',len(foliage_uv)))
        for uv in foliage_uv:f.write(struct.pack('<ff',*uv))
    with (OUT/f'{code}-tree-colliders.bytes').open('wb') as f:
        f.write(struct.pack('<i',len(tree_capsules)))
        for capsule in tree_capsules:f.write(struct.pack('<fffffff',*capsule))
    with (OUT/f'{code}.bytes').open('wb') as f:
        f.write(struct.pack('<i',3))
        for name,vertices in groups.items():
            f.write(struct.pack('<i',len(vertices)))
            for v in vertices:f.write(struct.pack('<fffBBBB',*v))
        f.write(struct.pack('<i',len(trunks)))
        for trunk in trunks:f.write(struct.pack('<fffff',*trunk))
    records.append({'code':code,'sourceVersion':version,'runway':runway,
        'supply':{'x':anchor.x,'y':anchor.z,'z':anchor.y},
        'halfWidth':max(abs(v[0]) for v in groups['Terrain']),
        'halfLength':max(abs(v[2]) for v in groups['Terrain'])})
    print('EXPORTED',code,flush=True)
(OUT/'catalog.json').write_text(json.dumps({'models':records},indent=2),encoding='utf-8')
(OUT/'coastal-authoring.json').write_text(json.dumps({'models':coast_records,'sourceBlendsChanged':False,'testsExecuted':False,'playModeEntered':False},indent=2),encoding='utf-8')
(OUT/'foliage-authoring.json').write_text(json.dumps({'plants':list(foliage_records.values()),'solidCrownsRemoved':True,'testsExecuted':False,'playModeEntered':False},indent=2),encoding='utf-8')
print('ENVIRONMENT_EXPORT_COMPLETE',flush=True)
