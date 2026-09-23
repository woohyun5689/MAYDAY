"""Export only MAYDAY's assembled plane, preserving both propeller animations.

Run: blender --background --threads 2 --python export_plane.py
The source .blend is opened read-only in memory and never saved.
"""
import hashlib
import json
import math
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree


HERE = Path(__file__).resolve().parent
DELIVERY = HERE.parents[1]
WORKSPACE = DELIVERY if (DELIVERY / 'ArtSource').exists() else DELIVERY.parent
SOURCE = WORKSPACE / 'ArtSource/Blender/Plane_Phase4_Propeller_Animation/MAYDAY_Plane_Propeller_Animation.blend'
OUTPUT = DELIVERY / 'Assets/MAYDAY/Models/Plane'
FBX = OUTPUT / 'MAYDAY_Plane.fbx'
FPS = 30
START, END = 1, 61  # Includes the duplicate loop endpoint, exactly two seconds.
PROPELLERS = ('Propeller_L', 'Propeller_R')


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def evaluated_geometry(objects):
    graph = bpy.context.evaluated_depsgraph_get()
    vertices, triangles = {}, 0
    for obj in objects:
        if obj.type != 'MESH':
            continue
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        mesh.calc_loop_triangles()
        vertices[obj.name] = [evaluated.matrix_world @ vertex.co for vertex in mesh.vertices]
        triangles += len(mesh.loop_triangles)
        evaluated.to_mesh_clear()
    return vertices, triangles


def bounds(vertices):
    points = [point for group in vertices.values() for point in group]
    low = [min(point[i] for point in points) for i in range(3)]
    high = [max(point[i] for point in points) for i in range(3)]
    return {'min': low, 'max': high, 'dimensions': [high[i] - low[i] for i in range(3)]}


def material_spec(material):
    bsdf = next((node for node in material.node_tree.nodes if node.type == 'BSDF_PRINCIPLED'), None)
    color = list(bsdf.inputs['Base Color'].default_value) if bsdf else list(material.diffuse_color)
    result = {'name': material.name, 'color': color, 'baseColor': color,
              'colorSpace': 'linear',
              'roughness': float(bsdf.inputs['Roughness'].default_value) if bsdf else material.roughness,
              'metallic': float(bsdf.inputs['Metallic'].default_value) if bsdf else material.metallic}
    if bsdf:
        result.update({'alpha': float(bsdf.inputs['Alpha'].default_value),
                       'emissionColor': list(bsdf.inputs['Emission Color'].default_value),
                       'emissionStrength': float(bsdf.inputs['Emission Strength'].default_value),
                       'transmission': float(bsdf.inputs['Transmission Weight'].default_value)})
    return result


def bake_evaluated_triangles(objects):
    """Preserve Blender's actual evaluated tessellation, including n-gon ears.

    FBX's optional BMesh triangulation gives a different count on this model's
    upper fuselage. Explicit loop triangles avoid silently dropping that face.
    Copy split normals, material indices and UV coordinates to the export-only
    mesh. No source .blend save is performed.
    """
    graph = bpy.context.evaluated_depsgraph_get()
    topology_cleanup = {'same_winding_same_material_faces_removed': {},
                        'opposite_facing_or_distinct_material_faces_preserved': {}}
    for obj in objects:
        if obj.type != 'MESH':
            continue
        evaluated = obj.evaluated_get(graph)
        original = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph)
        original.calc_loop_triangles()
        all_triangles = list(original.loop_triangles)
        triangles = []
        new_mesh = bpy.data.meshes.new(obj.name + '_UnityTriangles')
        vertices = [tuple(vertex.co) for vertex in original.vertices]
        faces, seen, same_facing_seen, split_count, removed_count = [], set(), set(), 0, 0
        for triangle in all_triangles:
            face = tuple(triangle.vertices)
            key = tuple(sorted(face))
            oriented_key = (min(face[i:] + face[:i] for i in range(3)),
                            original.materials[triangle.material_index].name)
            if oriented_key in same_facing_seen:
                removed_count += 1
                continue
            same_facing_seen.add(oriented_key)
            triangles.append(triangle)
            if key in seen:
                # FBX import validates away faces sharing the same vertex IDs.
                # Keep opposite-facing or different-material source facets by
                # assigning distinct vertex IDs without moving any vertices.
                duplicated = tuple(range(len(vertices), len(vertices) + 3))
                vertices.extend(tuple(original.vertices[index].co) for index in face)
                faces.append(duplicated)
                split_count += 1
            else:
                faces.append(face)
                seen.add(key)
        if split_count:
            topology_cleanup['opposite_facing_or_distinct_material_faces_preserved'][obj.name] = split_count
        if removed_count:
            topology_cleanup['same_winding_same_material_faces_removed'][obj.name] = removed_count
        new_mesh.from_pydata(vertices, [], faces)
        new_mesh.update()
        for material in original.materials:
            # Evaluated materials must not become persistent datablock links.
            new_mesh.materials.append(bpy.data.materials[material.name])
        for polygon, triangle in zip(new_mesh.polygons, triangles):
            polygon.material_index = triangle.material_index
            polygon.use_smooth = original.polygons[triangle.polygon_index].use_smooth
        normals = [tuple(original.corner_normals[loop].vector)
                   for triangle in triangles for loop in triangle.loops]
        new_mesh.normals_split_custom_set(normals)
        for layer in original.uv_layers:
            new_layer = new_mesh.uv_layers.new(name=layer.name)
            source_loops = [loop for triangle in triangles for loop in triangle.loops]
            for new_loop, source_loop in enumerate(source_loops):
                new_layer.data[new_loop].uv = layer.data[source_loop].uv
        evaluated.to_mesh_clear()
        obj.data = new_mesh
        for modifier in list(obj.modifiers):
            obj.modifiers.remove(modifier)
    bpy.context.view_layer.update()
    return topology_cleanup


def combine_structural_parts(assembly):
    """One renderer per authored part; preserve every original structural pivot."""
    groups, mesh_to_pivot = {}, {}
    part_collections = [part for category in assembly.children for part in category.children]
    assert len(part_collections) == 50
    for part in part_collections:
        owned = set(part.all_objects)
        roots = [obj for obj in owned if obj.parent not in owned]
        assert len(roots) == 1, (part.name, [obj.name for obj in roots])
        pivot = roots[0]
        meshes = sorted([obj for obj in owned if obj.type == 'MESH'], key=lambda obj: obj.name)
        assert meshes
        original_names = [obj.name for obj in meshes]
        pivot_world = pivot.matrix_world.copy()
        vertices, faces, corner_normals, polygon_info = [], [], [], []
        materials, material_indices = [], {}
        uv_names = sorted({layer.name for obj in meshes for layer in obj.data.uv_layers})
        uv_values = {name: [] for name in uv_names}
        for obj in meshes:
            mesh = obj.data
            matrix = pivot_world.inverted() @ obj.matrix_world
            normal_matrix = matrix.to_3x3().inverted().transposed()
            flip = matrix.to_3x3().determinant() < 0
            base = len(vertices)
            vertices.extend(tuple(matrix @ vertex.co) for vertex in mesh.vertices)
            for polygon in mesh.polygons:
                assert len(polygon.vertices) == 3
                loops = list(polygon.loop_indices)
                if flip:
                    loops.reverse()
                faces.append(tuple(base + mesh.loops[loop].vertex_index for loop in loops))
                corner_normals.extend(tuple((normal_matrix @ mesh.corner_normals[loop].vector).normalized())
                                      for loop in loops)
                material = mesh.materials[polygon.material_index]
                if material.name not in material_indices:
                    material_indices[material.name] = len(materials)
                    materials.append(material)
                polygon_info.append((material_indices[material.name], polygon.use_smooth))
                for name in uv_names:
                    layer = mesh.uv_layers.get(name)
                    uv_values[name].extend(tuple(layer.data[loop].uv) if layer else (0., 0.) for loop in loops)
        joined = bpy.data.meshes.new(pivot.name + '_CombinedPart')
        joined.from_pydata(vertices, [], faces)
        joined.update()
        for material in materials:
            joined.materials.append(material)
        for polygon, (index, smooth) in zip(joined.polygons, polygon_info):
            polygon.material_index = index
            polygon.use_smooth = smooth
        joined.normals_split_custom_set(corner_normals)
        for name, values in uv_values.items():
            layer = joined.uv_layers.new(name=name)
            for loop, uv in enumerate(values):
                layer.data[loop].uv = uv
        if pivot.type == 'MESH':
            combined = pivot
            combined.data = joined
        else:
            combined = bpy.data.objects.new(pivot.name + '_Mesh', joined)
            part.objects.link(combined)
            combined.parent = pivot
            combined.matrix_world = pivot_world
        removed = {obj for obj in meshes if obj != combined}
        # Retain structural empties even if an original mesh was their parent.
        for obj in owned:
            if obj.type == 'EMPTY' and obj.parent in removed:
                matrix = obj.matrix_world.copy()
                obj.parent = pivot
                obj.matrix_world = matrix
        for obj in removed:
            bpy.data.objects.remove(obj, do_unlink=True)
        groups[combined.name] = original_names
        mesh_to_pivot[combined.name] = pivot.name
    bpy.context.view_layer.update()
    return groups, mesh_to_pivot


def fbx_take_names(path):
    from io_scene_fbx import parse_fbx
    root, version = parse_fbx.parse(str(path))
    takes = next(element for element in root.elems if element.id == b'Takes')
    result = []
    for take in takes.elems:
        if take.id == b'Take':
            data = {'name': take.props[0].decode()}
            for element in take.elems:
                if element.id == b'LocalTime':
                    data['local_time_ticks'] = list(element.props)
                    data['duration_seconds'] = (element.props[1] - element.props[0]) / 46186158000
            result.append(data)
    return result, version


def main():
    source_hash = sha256(SOURCE)
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE), load_ui=False)
    scene = bpy.data.scenes['01_Assembly']
    bpy.context.window.scene = scene
    assembly = bpy.data.collections['00_MAYDAY_Model']
    selected = list(assembly.all_objects)
    assert all(obj.type in {'MESH', 'EMPTY'} for obj in selected)
    assert not any(obj.constraints for obj in selected)
    source_names = {obj.name for obj in selected}
    source_node_count = len(selected)
    mesh_names = {obj.name for obj in selected if obj.type == 'MESH'}
    assert len(mesh_names) == 433
    assert {obj.name for obj in selected if obj.animation_data and obj.animation_data.action} == set(PROPELLERS)
    source_roots = [obj.name for obj in selected if obj.parent is None]

    # The independent access stairs become part of the same mechanical root.
    # Preserve their world-space matrix exactly; geometry is unchanged.
    root = bpy.data.objects['MAYDAY_Plane_Root']
    for obj in selected:
        if obj != root and obj.parent is None:
            matrix = obj.matrix_world.copy()
            obj.parent = root
            obj.matrix_world = matrix
    scene.name = 'PropellerLoop'  # Global FBX animation stack/take name.
    scene.frame_start, scene.frame_end = START, END
    scene.render.fps, scene.render.fps_base = FPS, 1.0
    scene.frame_set(START)
    bpy.context.view_layer.update()
    source_geometry, source_triangles = evaluated_geometry(selected)
    material_set = {material for obj in selected if obj.type == 'MESH'
                    for material in obj.data.materials if material}
    materials = [material_spec(material) for material in sorted(material_set, key=lambda m: m.name)]
    snapshots = {}
    for frame in range(START, END + 1):
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        snapshots[frame] = {obj.name: obj.matrix_world.copy() for obj in selected}
    scene.frame_set(START)
    topology_cleanup = bake_evaluated_triangles(selected)
    geometry_groups, mesh_to_pivot = combine_structural_parts(assembly)
    selected = list(assembly.all_objects)
    export_names = {obj.name for obj in selected}
    export_mesh_names = {obj.name for obj in selected if obj.type == 'MESH'}
    assert len(export_mesh_names) == 50
    for frame, matrices in snapshots.items():
        for mesh_name, pivot_name in mesh_to_pivot.items():
            matrices[mesh_name] = matrices[pivot_name]
    comparison_geometry = {name: [point for original in originals for point in source_geometry[original]]
                           for name, originals in geometry_groups.items()}
    _, prepared_triangles = evaluated_geometry(selected)
    redundant_triangles = sum(topology_cleanup['same_winding_same_material_faces_removed'].values())
    assert prepared_triangles == source_triangles - redundant_triangles
    for obj in list(scene.objects):
        obj.select_set(False)
    for obj in selected:
        obj.hide_set(False)
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    OUTPUT.mkdir(parents=True, exist_ok=True)
    settings = dict(use_selection=True, object_types={'EMPTY', 'MESH'},
                    global_scale=1.0, apply_unit_scale=True,
                    apply_scale_options='FBX_SCALE_UNITS',
                    axis_forward='-Z', axis_up='Y', use_space_transform=True,
                    bake_space_transform=False, use_mesh_modifiers=True,
                    mesh_smooth_type='OFF', use_triangles=False, add_leaf_bones=False,
                    use_custom_props=False, bake_anim=True,
                    bake_anim_use_all_bones=False, bake_anim_use_nla_strips=False,
                    bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                    bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                    path_mode='AUTO', embed_textures=False)
    bpy.ops.export_scene.fbx(filepath=str(FBX), check_existing=False, **settings)
    takes, version = fbx_take_names(FBX)
    assert len(takes) == 1 and takes[0]['name'] == 'PropellerLoop', takes
    assert abs(takes[0]['duration_seconds'] - 2.0) < 1e-8
    fbx_hash = sha256(FBX)

    # Reimport into an empty scene. The importer reverses standard axis/unit
    # conversion, enabling direct comparison to source Blender coordinates.
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=str(FBX), use_anim=True, anim_offset=0.0,
                            use_custom_normals=True)
    imported = list(bpy.context.scene.objects)
    imported_names = {obj.name for obj in imported}
    assert imported_names == export_names, {'missing': list(export_names - imported_names),
                                           'extra': list(imported_names - export_names)}
    assert all(obj.type in {'MESH', 'EMPTY'} for obj in imported)
    assert len([obj for obj in imported if obj.type == 'MESH']) == 50
    assert all(bpy.data.objects[name].animation_data and bpy.data.objects[name].animation_data.action
               for name in PROPELLERS)
    imported_ranges = {obj.name: list(obj.animation_data.action.frame_range)
                       for obj in imported if obj.animation_data and obj.animation_data.action}
    propeller_range = imported_ranges[PROPELLERS[0]]
    assert abs(propeller_range[1] - propeller_range[0] - 60) < 1e-5
    offset = propeller_range[0] - START
    max_matrix_error = 0.0
    per_propeller = {name: {'maximum_matrix_error': 0.0, 'moving_steps': 0} for name in PROPELLERS}
    previous = {}
    for frame in range(START, END + 1):
        imported_frame = frame + offset
        bpy.context.scene.frame_set(int(imported_frame), subframe=imported_frame % 1)
        bpy.context.view_layer.update()
        for obj in imported:
            expected = snapshots[frame][obj.name]
            error = max(abs(obj.matrix_world[i][j] - expected[i][j]) for i in range(4) for j in range(4))
            max_matrix_error = max(max_matrix_error, error)
            if obj.name in per_propeller:
                result = per_propeller[obj.name]
                result['maximum_matrix_error'] = max(result['maximum_matrix_error'], error)
                if obj.name in previous:
                    rotation_delta = obj.matrix_world.to_quaternion().rotation_difference(previous[obj.name]).angle
                    result['moving_steps'] += int(rotation_delta > .1)
                previous[obj.name] = obj.matrix_world.to_quaternion()
    assert max_matrix_error < 2e-4, max_matrix_error
    assert all(item['moving_steps'] == 60 for item in per_propeller.values())
    bpy.context.scene.frame_set(int(START + offset))
    bpy.context.view_layer.update()
    imported_geometry, imported_triangles = evaluated_geometry(imported)
    assert imported_triangles == prepared_triangles, (prepared_triangles, imported_triangles)
    max_geometry_error = 0.0
    for name, points in imported_geometry.items():
        source_points = comparison_geometry[name]
        tree = KDTree(len(source_points))
        for index, point in enumerate(source_points):
            tree.insert(point, index)
        tree.balance()
        max_geometry_error = max(max_geometry_error,
                                 max(tree.find(point)[2] for point in points))
    assert max_geometry_error < 2e-4, max_geometry_error
    assert sha256(SOURCE) == source_hash, 'Source file was unexpectedly modified'

    report = {'fbx': str(FBX), 'fbx_sha256': fbx_hash, 'fbx_version': version,
              'blender_version': bpy.app.version_string,
              'source_sha256_unchanged': source_hash,
              'source_mesh_count': len(mesh_names), 'imported_mesh_count': len(imported_geometry),
              'source_triangles': source_triangles, 'export_triangles': prepared_triangles,
              'imported_triangles': imported_triangles,
              'topology_cleanup': topology_cleanup,
              'export_node_names_and_count_preserved_on_reimport': True,
              'source_nodes': source_node_count, 'export_nodes': len(export_names),
              'source_meshes_combined_by_structural_part': geometry_groups,
              'tested_animation_frames': 61, 'take_data': takes,
              'imported_propeller_action_range': propeller_range,
              'maximum_world_matrix_component_error': max_matrix_error,
              'maximum_nearest_source_vertex_distance_m': max_geometry_error,
              'propeller_results': per_propeller,
              'excluded_types_found': dict(Counter(obj.type for obj in imported if obj.type not in {'EMPTY', 'MESH'})),
              'source_bounds_blender_m': bounds(source_geometry),
              'reimport_bounds_blender_m': bounds(imported_geometry),
              'validation_note': 'Blender FBX roundtrip measured. Unity import validation is performed by the integration stage.'}
    report_path = HERE / 'reports' / 'plane_reimport_report.json'
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    manifest = {
        'role': 'Plane', 'assetType': 'plane',
        'model': 'Assets/MAYDAY/Models/Plane/MAYDAY_Plane.fbx', 'fps': FPS,
        'clips': [{'name': 'PropellerLoop', 'motion': 'PropellerLoop',
                   'takeName': 'PropellerLoop', 'firstFrame': START, 'lastFrame': END,
                   'importFirstFrame': 1, 'importLastFrame': 61,
                   'loop': True, 'inPlace': True, 'propMode': 0,
                   'durationSeconds': 2.0, 'duplicateLoopEndpoint': True}],
        'materials': materials, 'props': [],
        'source': {'path': str(SOURCE), 'sha256': source_hash,
                   'collection': '00_MAYDAY_Model', 'originalScene': '01_Assembly'},
        'export': {'fileSha256': fbx_hash, 'bytes': FBX.stat().st_size,
                   'blenderVersion': bpy.app.version_string,
                   'generatedAtUtc': datetime.now(timezone.utc).isoformat(),
                   'axisForward': '-Z', 'axisUp': 'Y', 'sourceNoseAxis': '+Y',
                   'sourceUpAxis': '+Z', 'unit': 'metre',
                   'applyScaleOptions': 'FBX_SCALE_UNITS', 'bakeSpaceTransform': False,
                   'triangulation': 'explicit evaluated loop triangles, preserving split normals/material indices/UVs',
                   'unityNoseAxis': '+Z', 'unityUpAxis': '+Y',
                   'unityNoseVerification': 'Confirm actual importer axis in the Unity integration QA report'},
        'structure': {'meshNodes': len(export_mesh_names), 'sourceMeshNodes': len(mesh_names),
                      'structuralEmptyNodes': len(export_names)-len(export_mesh_names),
                      'rootNode': 'MAYDAY_Plane_Root', 'sourceIndependentRoots': source_roots,
                      'rootConsolidation': 'Entry_Steps parented to MAYDAY_Plane_Root with world transform preserved',
                      'partCollections': 50, 'triangles': prepared_triangles,
                      'sourceTriangles': source_triangles,
                      'redundantSameFacingTrianglesRemoved': redundant_triangles,
                      'animatedNodes': list(PROPELLERS),
                      'animationType': 'object transform rotation; no skeleton',
                      'propellerRpm': 120.0, 'sourceRotationAxis': 'local +Y',
                      'excludedCollections': ['90_Studio', '91_Cutaway_Preview', '92_Exploded_Preview', '93_Interior_Parts_Preview'],
                      'cameras': 0, 'lights': 0, 'armatures': 0, 'controllers': 0},
        'validation': report,
    }
    (OUTPUT / 'plane_manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
    print('PLANE_EXPORT_COMPLETE ' + json.dumps({'file': str(FBX), 'sha256': fbx_hash,
          'take': takes, 'triangles': source_triangles,
          'maximum_matrix_error': max_matrix_error,
          'maximum_vertex_error_m': max_geometry_error}), flush=True)


if __name__ == '__main__':
    main()
