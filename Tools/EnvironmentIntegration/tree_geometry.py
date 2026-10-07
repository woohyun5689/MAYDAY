"""Continuous, tapered woody skeletons for the approved plant families."""
import math, random
import bpy
from mathutils import Vector

CACHE={}

def build_wood(family, variant, anchors):
    key=(family,variant,tuple(tuple(round(c,4) for c in p) for p in anchors))
    if key in CACHE:return CACHE[key]
    rng=random.Random(9127+sum(map(ord,family))*17+variant*173)
    vertices=[];faces=[];collisions=[]
    unit=.40 if family=='U02' else .33 if family=='U01' else 1
    def sweep(points,radii,sides=10,collision=False,chunks=3):
        points=[Vector(p) for p in points];start=len(vertices)
        # Project a stable frame onto each curved segment to avoid twisted branch joins.
        previous_side=Vector((1,0,0))
        for ring,p in enumerate(points):
            tangent=(points[min(ring+1,len(points)-1)]-points[max(0,ring-1)]).normalized()
            side=previous_side-tangent*previous_side.dot(tangent)
            if side.length<.01:side=tangent.cross(Vector((0,1,0)))
            side.normalize();up=tangent.cross(side).normalized();previous_side=side
            for j in range(sides):
                angle=j*math.tau/sides
                radius=radii[ring]*(1+.035*math.sin(j*3.1+ring*.65+variant))
                vertices.append(p+(side*math.cos(angle)+up*math.sin(angle))*radius)
            if ring:
                a=start+(ring-1)*sides;b=start+ring*sides
                for j in range(sides):faces.append([a+j,a+(j+1)%sides,b+(j+1)%sides,b+j])
        faces.append([start+j for j in range(sides-1,-1,-1)])
        end=start+(len(points)-1)*sides;faces.append([end+j for j in range(sides)])
        if collision:
            stride=math.ceil((len(points)-1)/chunks)
            for i in range(0,len(points)-1,stride):
                j=min(i+stride,len(points)-1)
                collisions.append((tuple(points[i]),tuple(points[j]),max(radii[i:j+1])))
    def curve(a,b,r0,r1,bend,collision=False):
        a,b,bend=Vector(a),Vector(b),Vector(bend)
        pts=[];radii=[]
        for i in range(8):
            t=i/7;pts.append(a.lerp(b,t)+bend*math.sin(math.pi*t))
            radii.append(r1+(r0-r1)*(1-t)**1.25)
        sweep(pts,radii,8,collision,1)
    if family=='P01':
        pts=[];radii=[]
        for i in range(24):
            t=i/23;pts.append(Vector((-.6*t**1.55+.10*math.sin(math.pi*t),.12*math.sin(t*math.pi*1.7),5.5*t)))
            radii.append((.245*(1-.39*t)+.13*math.exp(-t*24))*(1+.026*math.sin(t*math.pi*34)))
        sweep(pts,radii,12,True)
    elif family=='U01':
        for i,end in enumerate(anchors):
            root=Vector((end.x*.35,end.y*.35,-.035))
            curve(root,end,.065,.025,(rng.uniform(-.12,.12),rng.uniform(-.1,.1),.07),False)
    else:
        end=max(anchors,key=lambda p:p.z)
        base_radius={'B01':.32,'B02':.45,'W01':.29,'U02':.135}[family]
        pts=[];radii=[]
        for i in range(13):
            t=i/12;wander=math.sin(math.pi*t)
            p=end*t
            p.x+=unit*(.20*math.sin(t*math.tau+variant*.7))*wander
            p.y+=unit*(.17*math.sin(t*math.pi*1.5+variant))*wander
            p.z-=.045*unit*(1-t)
            pts.append(p)
            radii.append(.048*unit+(base_radius-.048*unit)*(1-t)**1.12+.15*unit*math.exp(-t*28))
        sweep(pts,radii,12,family!='U02')
        for i,anchor in enumerate(anchors):
            if (anchor-end).length<.02:continue
            t=(.38+.085*(i%4)) if family!='B02' else .53+.055*(i%3)
            sample=t*12;low=int(sample);root=pts[low].lerp(pts[min(12,low+1)],sample-low)
            delta=anchor-root
            bend=Vector((-delta.y*.17,delta.x*.17,delta.length*.16))
            r0=min(base_radius*.61,max(.075*unit,delta.length*.055))
            curve(root,anchor,r0,.043*unit,bend,family not in ['U02'] and r0>.11)
        # Buttress roots merge into the trunk and taper below the local ground.
        for i in range(5 if family!='B02' else 7):
            angle=i*2.39996+rng.uniform(-.25,.25);reach=rng.uniform(.65,1.05)*unit
            root=Vector((0,0,.36*unit))
            toe=Vector((math.cos(angle)*reach,math.sin(angle)*reach,-.045*unit))
            curve(root,toe,base_radius*.34,.014*unit,(0,0,-.08*unit))
    mesh=bpy.data.meshes.new('Temporary woody union');mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new('Temporary woody union',mesh);bpy.context.scene.collection.objects.link(obj)
    previous=bpy.context.view_layer.objects.active;bpy.context.view_layer.objects.active=obj
    try:
        # Voxel union blends intersecting limbs into branch collars rather than stacked poles.
        modifier=obj.modifiers.new('Joined branch collars','REMESH');modifier.mode='VOXEL';modifier.voxel_size=.04*unit
        modifier.use_smooth_shade=True
        bpy.ops.object.modifier_apply(modifier=modifier.name)
        relax=obj.modifiers.new('Weathered wood contour','SMOOTH');relax.factor=.65;relax.iterations=3
        bpy.ops.object.modifier_apply(modifier=relax.name)
        decimate=obj.modifiers.new('Woody surface budget','DECIMATE');decimate.ratio=.24
        bpy.ops.object.modifier_apply(modifier=decimate.name)
        result=([tuple(v.co) for v in obj.data.vertices],[list(p.vertices) for p in obj.data.polygons],collisions)
        CACHE[key]=result;return result
    finally:
        bpy.context.view_layer.objects.active=previous
        result_mesh=obj.data;bpy.data.objects.remove(obj,do_unlink=True)
        if result_mesh.users==0:bpy.data.meshes.remove(result_mesh)
        if mesh!=result_mesh and mesh.users==0:bpy.data.meshes.remove(mesh)
