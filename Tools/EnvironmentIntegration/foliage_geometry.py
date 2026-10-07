"""Thin, opaque leaf geometry: open silhouettes without alpha-card sorting or solid crowns."""
import math, random
import bpy
from mathutils import Vector
from tree_geometry import build_wood

def rebuild_foliage(source, family, variant=0):
    rng=random.Random(sum(map(ord,family))*701+variant*173)
    vertices=[v.co.copy() for v in source.vertices];faces=[];materials=list(source.materials);leaf_uv={}
    green=set()
    for i,m in enumerate(materials):
        r,g,b,_=m.diffuse_color
        if g>r*1.12 and g>b*1.35:green.add(i)
    leaf_faces=[f for f in source.polygons if f.material_index in green]
    if not leaf_faces:return source
    palette=[]
    for i in range(7):
        m=bpy.data.materials.new(f'{family}_leaf_{variant}_{i}')
        # Linear colors remain semantic leaf greens in the shared environment shader.
        t=i/6;m.diffuse_color=(.065+t*.065,.16+t*.16,.045+t*.035,1)
        materials.append(m);palette.append(len(materials)-1)
    wood=next((i for i in range(len(source.materials)) if i not in green),0)
    wood_segments=[]
    def woody_body(anchors):
        nonlocal wood_segments
        vv,ff,wood_segments=build_wood(family,variant,anchors);offset=len(vertices)
        vertices.extend(Vector(v) for v in vv);faces.extend(([offset+i for i in f],wood) for f in ff)
    def tube(a,b,radius):
        a,b=Vector(a),Vector(b);direction=(b-a).normalized()
        side=direction.cross(Vector((0,0,1)))
        if side.length<.001:side=Vector((1,0,0))
        side.normalize();up=direction.cross(side);start=len(vertices)
        for p,r in [(a,radius),(b,radius*.45)]:
            for j in range(3):
                angle=j*math.tau/3;vertices.append(p+(side*math.cos(angle)+up*math.sin(angle))*r)
        for j in range(3):faces.append(([start+j,start+(j+1)%3,start+(j+1)%3+3,start+j+3],wood))
        faces.append(([start+3,start+4,start+5],wood))
    def leaf(base,direction,length,width,color,roll=0):
        direction=Vector(direction).normalized();base=Vector(base)
        side=direction.cross(Vector((0,0,1)))
        if side.length<.01:side=Vector((1,0,0))
        side.normalize();normal=side.cross(direction).normalized()
        side=side*math.cos(roll)+normal*math.sin(roll);normal=side.cross(direction).normalized()
        start=len(vertices)
        # Curved, asymmetric blades without the old flat triangle-fan fold.
        curl=rng.uniform(.10,.25);twist=rng.uniform(-.35,.35);asymmetry=rng.uniform(.85,1.15)
        vertices.append(base)
        for t,w in [(.29,.44),(.68,.42)]:
            center=base+direction*length*t+normal*length*(.12*math.sin(math.pi*t)-curl*t*t)
            across=side*math.cos(t*twist)+normal*math.sin(t*twist)
            vertices.extend([center+across*width*w,center-across*width*w*asymmetry])
        vertices.append(base+direction*length-normal*length*curl+side*width*rng.uniform(-.10,.10))
        for i,uv in enumerate([(.5,0),(0,.29),(1,.29),(0,.68),(1,.68),(.5,1)]):leaf_uv[start+i]=uv
        for triangle in [(0,1,2),(1,3,2),(2,3,4),(3,5,4)]:
            faces.append(([start+i for i in triangle],color))
    if family=='P01':
        hub=Vector((-.6,0,5.5))
        woody_body([hub])
        for frond in range(11):
            angle=frond*math.tau/11+rng.uniform(-.16,.16)
            outward=Vector((math.cos(angle),math.sin(angle),0));side=Vector((-outward.y,outward.x,0))
            length=rng.uniform(2.7,3.6);previous=hub
            lift=rng.uniform(.55,1.05);droop=rng.uniform(.55,1.15)
            for step in range(1,20):
                t=step/19;point=hub+outward*length*t+Vector((0,0,lift*math.sin(math.pi*t)-droop*t*t))
                tube(previous,point,.022*(1-t*.6));previous=point
                if step==19:continue
                for sign in [-1,1]:
                    reach=(.17+.66*math.sin(math.pi*t)**.7)*rng.uniform(.85,1.15)
                    direction=side*sign+outward*.40+Vector((0,0,-.25-.28*t))
                    leaf(point+outward*rng.uniform(-.035,.035),direction,reach,.12*(1-t*.5),rng.choice(palette),rng.uniform(-.3,.3))
    else:
        # Original disconnected green shells identify each authored crown volume.
        neighbours={}
        for f in leaf_faces:
            ids=list(f.vertices)
            for index in ids:neighbours.setdefault(index,set()).update(ids)
        components=[];remaining=set(neighbours)
        while remaining:
            stack=[min(remaining)];component=set()
            while stack:
                index=stack.pop()
                if index in component:continue
                component.add(index);stack.extend(neighbours[index]-component)
            remaining-=component;components.append(component)
        crowns=[]
        for component in components:
            lo=Vector(tuple(min(vertices[i][axis] for i in component) for axis in range(3)))
            hi=Vector(tuple(max(vertices[i][axis] for i in component) for axis in range(3)))
            center=(lo+hi)*.5;radii=(hi-lo)*.5
            crowns.append((center,radii))
        woody_body([center+Vector((0,0,-radii.z*.38)) for center,radii in crowns])
        for center,radii in crowns:
            scale=max(radii.x,radii.y)/1.85
            start=center+Vector((0,0,-radii.z*.38))
            # Forked shoots fill several depth layers instead of radial, flat leaf fans.
            for spray in range(7):
                angle=spray*2.39996+rng.uniform(-.5,.5)
                altitude=-.5+(spray+.5)/7*1.3+rng.uniform(-.18,.18)
                radial=math.sqrt(max(.1,1-altitude*altitude))*rng.uniform(.38,.72)
                point=center+Vector((math.cos(angle)*radii.x*radial,math.sin(angle)*radii.y*radial,altitude*radii.z))
                bend=start.lerp(point,.55)+Vector((0,0,.16*scale))
                tube(start,bend,.029*scale);tube(bend,point,.019*scale)
                outward=Vector((math.cos(angle),math.sin(angle),rng.uniform(-.35,.45))).normalized()
                sideways=Vector((-outward.y,outward.x,0))
                for fork in [-1,0,1]:
                    shoot=(outward+sideways*(fork*.75+rng.uniform(-.15,.15))+Vector((0,0,rng.uniform(-.45,.6)))).normalized()
                    root=point-outward*rng.uniform(.06,.24)*scale
                    length=rng.uniform(.65,.95)*scale;tip=root+shoot*length
                    tube(root,tip,.010*scale)
                    lateral=Vector((-shoot.y,shoot.x,0)).normalized()
                    for node in range(6):
                        for sign in [-1,1]:
                            t=(node+.35+rng.uniform(-.2,.2))/6
                            attachment=root+shoot*length*t
                            direction=shoot*rng.uniform(.15,.55)+lateral*sign+Vector((0,0,rng.uniform(-.55,.65)))
                            leaf(attachment,direction,rng.uniform(.29,.46)*scale,rng.uniform(.15,.24)*scale,
                                 rng.choice(palette),rng.uniform(-1.0,1.0))
                    leaf(tip,shoot,.34*scale,.18*scale,rng.choice(palette),rng.uniform(-.5,.5))
    # Compact unused vertices belonging to the removed solid shells.
    used=sorted({i for face,_ in faces for i in face});mapping={old:i for i,old in enumerate(used)}
    mesh=bpy.data.meshes.new(f'{family}_open_leaves_{variant}')
    mesh.from_pydata([vertices[i] for i in used],[],[[mapping[i] for i in face] for face,_ in faces])
    for material in materials:mesh.materials.append(material)
    for polygon,(_,material) in zip(mesh.polygons,faces):polygon.material_index=material
    layer=mesh.uv_layers.new(name='Leaf blade coordinates')
    for loop in mesh.loops:layer.data[loop.index].uv=leaf_uv.get(used[loop.vertex_index],(-1,-1))
    mesh['wood_segments']=[value for a,b,r in wood_segments for value in (*a,*b,r)]
    mesh.update();return mesh
