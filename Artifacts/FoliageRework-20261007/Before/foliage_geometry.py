"""Thin, opaque leaf geometry: open silhouettes without alpha-card sorting or solid crowns."""
import math, random
import bpy
from mathutils import Vector

def rebuild_foliage(source, family, variant=0):
    rng=random.Random(sum(map(ord,family))*701+variant*173)
    vertices=[v.co.copy() for v in source.vertices];faces=[];materials=list(source.materials)
    green=set()
    for i,m in enumerate(materials):
        r,g,b,_=m.diffuse_color
        if g>r*1.12 and g>b*1.35:green.add(i)
    leaf_faces=[f for f in source.polygons if f.material_index in green]
    for f in source.polygons:
        if f.material_index not in green:faces.append((list(f.vertices),f.material_index))
    wood_vertices={i for face,_ in faces for i in face}
    if not leaf_faces:return source
    palette=[]
    for i in range(7):
        m=bpy.data.materials.new(f'{family}_leaf_{variant}_{i}')
        # Linear colors remain semantic leaf greens in the shared environment shader.
        t=i/6;m.diffuse_color=(.065+t*.065,.16+t*.16,.045+t*.035,1)
        materials.append(m);palette.append(len(materials)-1)
    wood=next((i for i in range(len(source.materials)) if i not in green),0)
    def tube(a,b,radius):
        a,b=Vector(a),Vector(b);direction=(b-a).normalized()
        side=direction.cross(Vector((0,0,1)))
        if side.length<.001:side=Vector((1,0,0))
        side.normalize();up=direction.cross(side);start=len(vertices)
        for p,r in [(a,radius),(b,radius*.35)]:
            for j in range(4):
                angle=j*math.tau/4;vertices.append(p+(side*math.cos(angle)+up*math.sin(angle))*r)
        for j in range(4):faces.append(([start+j,start+(j+1)%4,start+(j+1)%4+4,start+j+4],wood))
        faces.append(([start+4,start+5,start+6,start+7],wood))
    def leaf(base,direction,length,width,color,roll=0):
        direction=Vector(direction).normalized();base=Vector(base)
        side=direction.cross(Vector((0,0,1)))
        if side.length<.01:side=Vector((1,0,0))
        side.normalize();normal=side.cross(direction).normalized()
        side=side*math.cos(roll)+normal*math.sin(roll);normal=side.cross(direction).normalized()
        mid=base+direction*length*.48;tip=base+direction*length-normal*length*.08
        start=len(vertices)
        lower=base+direction*length*.25;upper=base+direction*length*.62
        vertices.extend([base,lower+side*width*.42,upper+side*width*.5,tip,
                         upper-side*width*.5,lower-side*width*.42,mid+normal*width*.09])
        for j in range(6):faces.append(([start+j,start+(j+1)%6,start+6],color))
    if family=='P01':
        hub=Vector((-.6,0,5.5))
        for frond in range(9):
            angle=frond*math.tau/9+rng.uniform(-.12,.12)
            outward=Vector((math.cos(angle),math.sin(angle),0));side=Vector((-outward.y,outward.x,0))
            length=rng.uniform(2.8,3.6);previous=hub
            for step in range(1,15):
                t=step/14;point=hub+outward*length*t+Vector((0,0,.7*math.sin(math.pi*t)-.9*t*t))
                tube(previous,point,.022*(1-t*.6));previous=point
                if step==14:continue
                for sign in [-1,1]:
                    reach=(.17+.58*math.sin(math.pi*t)**.7)*rng.uniform(.85,1.15)
                    direction=side*sign+outward*.40+Vector((0,0,-.25-.28*t))
                    leaf(point,direction,reach,.095*(1-t*.5),rng.choice(palette),rng.uniform(-.2,.2))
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
        for component in components:
            lo=Vector(tuple(min(vertices[i][axis] for i in component) for axis in range(3)))
            hi=Vector(tuple(max(vertices[i][axis] for i in component) for axis in range(3)))
            center=(lo+hi)*.5;radii=(hi-lo)*.5
            scale=max(radii.x,radii.y)/1.85
            start=center+Vector((0,0,-radii.z*.38))
            if wood_vertices:
                support=min(wood_vertices,key=lambda i:(vertices[i]-start).length_squared)
                if (vertices[support]-start).length>.06:tube(vertices[support],start,.065*scale)
            # Staggered branch sprays form uneven layers, with actual gaps between leaves.
            for spray in range(10):
                angle=spray*2.39996+rng.uniform(-.24,.24)
                altitude=rng.uniform(-.5,.78);radial=math.sqrt(1-altitude*altitude)*rng.uniform(.50,.92)
                point=center+Vector((math.cos(angle)*radii.x*radial,math.sin(angle)*radii.y*radial,altitude*radii.z))
                tube(start,point,.022*scale)
                outward=Vector((math.cos(angle),math.sin(angle),rng.uniform(-.25,.35)))
                sideways=Vector((-outward.y,outward.x,0))
                for pair in range(4):
                    attachment=point-outward*(.65-pair*.21)*scale
                    for sign in [-1,1]:
                        direction=outward*.55+sideways*sign+Vector((0,0,rng.uniform(-.45,.55)))
                        leaf(attachment,direction,rng.uniform(.48,.78)*scale,rng.uniform(.25,.40)*scale,
                             rng.choice(palette),rng.uniform(-.60,.60))
                leaf(point,outward+Vector((0,0,-.10)),.65*scale,.30*scale,rng.choice(palette),rng.uniform(-.5,.5))
    # Compact unused vertices belonging to the removed solid shells.
    used=sorted({i for face,_ in faces for i in face});mapping={old:i for i,old in enumerate(used)}
    mesh=bpy.data.meshes.new(f'{family}_open_leaves_{variant}')
    mesh.from_pydata([vertices[i] for i in used],[],[[mapping[i] for i in face] for face,_ in faces])
    for material in materials:mesh.materials.append(material)
    for polygon,(_,material) in zip(mesh.polygons,faces):polygon.material_index=material
    mesh.update();return mesh
