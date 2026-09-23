"""Independent read-only source-to-FBX bone and rigid-prop validation.

Run with Blender --background --threads 1 --python this_file.py.
Samples every clip at its first/25%/50%/75%/last frame. Also checks bind
matrices and selected posed geometry with source-equivalent preserve-volume
skinning. Does not save blends or mutate exported assets. Unity's native
linear skinning is not equivalent to the source dual-quaternion deformation.
"""
import hashlib
import json
import math
from datetime import datetime, timezone
from pathlib import Path

import bpy
from mathutils.kdtree import KDTree


HERE = Path(__file__).resolve().parent
DELIVERY = HERE.parents[1]
SOURCE_ROOT = (DELIVERY if (DELIVERY / 'ArtSource').exists() else DELIVERY.parent) / 'ArtSource/Blender/Characters/Phase2_RigAnimation/v001'
MODEL_ROOT = DELIVERY / 'Assets/MAYDAY/Models'
ROLES = {'Pilot': 23, 'Mechanic': 23, 'Forager': 25, 'Cargo': 24}
POSITION_TOLERANCE_M = .0001
MATRIX_TOLERANCE = .0001
REST_GEOMETRY_TOLERANCE_M = .0005
# Source clothing shells thicken/bevel after deformation. FBX bakes those
# modifiers at rest before skinning, so sub-mm shell differences are expected.
# The agreed posed-geometry acceptance is 1 mm; bone and rest limits are kept.
GEOMETRY_TOLERANCE_M = .001


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def set_action(rig, action, frame):
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.use_nla = False
    for track in rig.animation_data.nla_tracks:
        track.mute = True
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]
    bpy.context.scene.frame_set(int(math.floor(frame)), subframe=frame % 1)
    bpy.context.view_layer.update()


def sample_frames(start, end):
    return [start + round((end - start) * fraction) for fraction in (0, .25, .5, .75, 1)]


def import_empty(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True, anim_offset=0,
                            automatic_bone_orientation=False, force_connect_children=False,
                            ignore_leaf_bones=False, use_prepost_rot=True)


def max_nearest_distance(points, expected):
    tree = KDTree(len(expected))
    for index, point in enumerate(expected):
        tree.insert(point, index)
    tree.balance()
    return max(tree.find(point)[2] for point in points)


def world_vertices(objects, provenance=None):
    graph = bpy.context.evaluated_depsgraph_get()
    points = []
    for obj in objects:
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        start = len(points)
        points.extend(evaluated.matrix_world @ vertex.co for vertex in mesh.vertices)
        if provenance is not None:
            provenance.append((obj.name, start, len(points)))
        evaluated.to_mesh_clear()
    return points


def symmetric_distance(first, second):
    return max(max_nearest_distance(first, second), max_nearest_distance(second, first))


def modifier_details(obj):
    result = []
    for modifier in obj.modifiers:
        item = {'name': modifier.name, 'type': modifier.type}
        if modifier.type == 'SOLIDIFY':
            item['thickness_m'] = modifier.thickness
        elif modifier.type == 'BEVEL':
            item['width_m'] = modifier.width
            item['segments'] = modifier.segments
        result.append(item)
    return result


def source_object_errors(actual, expected, provenance, modifier_stacks):
    tree = KDTree(len(actual))
    for index, point in enumerate(actual):
        tree.insert(point, index)
    tree.balance()
    results = []
    for name, start, end in provenance:
        error = max(tree.find(point)[2] for point in expected[start:end])
        results.append({'source_object': name, 'maximum_source_to_fbx_vertex_distance_m': error,
                        'source_modifier_stack': modifier_stacks[name]})
    return sorted(results, key=lambda item: item['maximum_source_to_fbx_vertex_distance_m'], reverse=True)[:5]


def audit_role(role, expected_actions):
    source = SOURCE_ROOT / role / ('MAYDAY_' + role + '_RigAnimation.blend')
    fbx = MODEL_ROOT / 'Characters' / role / (role + '.fbx')
    manifest_path = fbx.with_suffix('.json')
    manifest = json.loads(manifest_path.read_text(encoding='utf-8'))
    hashes = {str(path): digest(path) for path in (source, fbx, manifest_path)}
    bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False, use_scripts=False)
    rig = next(obj for obj in bpy.context.scene.objects if obj.type == 'ARMATURE')
    mapping = {'Root': 'CTRL_root',
               **{bone.name: bone.name for bone in rig.data.bones if bone.name.startswith('DEF_')},
               'Prop': 'CTRL_prop'}
    source_meshes = [obj for obj in bpy.data.collections['CHARACTER'].all_objects if obj.type == 'MESH']
    source_modifier_stacks = {obj.name: modifier_details(obj) for obj in source_meshes}
    rig.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    source_rest_matrices = {destination: rig.matrix_world @ rig.data.bones[origin].matrix_local
                            for destination, origin in mapping.items()}
    source_rest_vertices = world_vertices(source_meshes)
    rig.data.pose_position = 'POSE'
    bpy.context.view_layer.update()
    actions = sorted([a for a in bpy.data.actions if a.name.startswith(role + '_')], key=lambda a: a.name)
    assert len(actions) == expected_actions
    snapshots, action_metadata = {}, {}
    for action in actions:
        metadata = json.loads(action['MAYDAY_metadata'])
        action_metadata[action.name] = metadata
        snapshots[action.name] = {}
        for frame in sample_frames(metadata['frame_start'], metadata['frame_end']):
            set_action(rig, action, frame)
            evaluated = rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
            snapshots[action.name][frame] = {
                destination: evaluated.matrix_world @ evaluated.pose.bones[origin].matrix
                for destination, origin in mapping.items()}

    # Bone animation can be correct while the skeleton's bind/rest basis is
    # wrong. Check actual deformed geometry, including crouched and raised-box
    # poses, with the same preserve-volume deformation used by the source.
    geometry_cases = [('Idle', 1), ('CarryIdle', 1), ('CarryWalk', 19),
                      ('Lift', 1), ('Lift', 21), ('Lift', 41), ('Lift', 61)]
    if role == 'Forager':
        geometry_cases.append(('ClimbStep', 19))
    elif role == 'Cargo':
        geometry_cases.extend([('StackPlace', 1), ('StackPlace', 31)])
    elif role == 'Mechanic':
        geometry_cases.append(('Repair', 25))
    source_geometry_cases = {}
    source_geometry_provenance = {}
    for motion, frame in geometry_cases:
        name = role + '_' + motion
        set_action(rig, bpy.data.actions[name], frame)
        provenance = []
        source_geometry_cases[(name, frame)] = world_vertices(source_meshes, provenance)
        source_geometry_provenance[(name, frame)] = provenance

    # Authored props are rigid and attach at CTRL_prop's head. Evaluate the
    # actual source geometry and invert that pose, rather than relying on an
    # exporter implementation's assumptions about scale or parent offsets.
    source_props = {}
    for prop in manifest['props']:
        key = prop['key']
        visible_action = {'crate': 'CarryIdle', 'map': 'ReadMap', 'wrench': 'Repair'}[key]
        set_action(rig, bpy.data.actions[role + '_' + visible_action], 1)
        graph = bpy.context.evaluated_depsgraph_get()
        evaluated_rig = rig.evaluated_get(graph)
        prop_inverse = (evaluated_rig.matrix_world @ evaluated_rig.pose.bones['CTRL_prop'].matrix).inverted()
        for obj in bpy.data.objects:
            if obj.type != 'MESH' or obj.get('mayday_phase2_prop') != key:
                continue
            evaluated = obj.evaluated_get(graph)
            mesh = evaluated.to_mesh()
            source_props.setdefault(key, []).extend(prop_inverse @ evaluated.matrix_world @ vertex.co
                                                    for vertex in mesh.vertices)
            evaluated.to_mesh_clear()

    import_empty(fbx)
    imported_rigs = [obj for obj in bpy.context.scene.objects if obj.type == 'ARMATURE']
    assert len(imported_rigs) == 1
    imported_rig = imported_rigs[0]
    assert set(imported_rig.data.bones.keys()) == set(mapping), (role, list(imported_rig.data.bones.keys()))
    assert not any(b.constraints for b in imported_rig.pose.bones)
    imported_meshes = [obj for obj in bpy.context.scene.objects if obj.type == 'MESH']
    imported_rig.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    rest_matrix_errors = {name: max(abs((imported_rig.matrix_world @ imported_rig.data.bones[name].matrix_local)[i][j]
                                        - expected[i][j]) for i in range(4) for j in range(4))
                          for name, expected in source_rest_matrices.items()}
    rest_geometry_error = symmetric_distance(world_vertices(imported_meshes), source_rest_vertices)
    imported_rig.data.pose_position = 'POSE'
    for obj in imported_meshes:
        for modifier in obj.modifiers:
            if modifier.type == 'ARMATURE':
                modifier.use_deform_preserve_volume = True
    bpy.context.view_layer.update()
    clip_reports = []
    maximum_position, maximum_matrix = 0.0, 0.0
    bone_samples = 0
    for source_name, frames in snapshots.items():
        matching = [a for a in bpy.data.actions if a.name == source_name or a.name.endswith('|' + source_name)]
        assert len(matching) == 1, (role, source_name, [a.name for a in bpy.data.actions])
        action = matching[0]
        metadata = action_metadata[source_name]
        offset = action.frame_range[0] - metadata['frame_start']
        expected_duration = metadata['frame_end'] - metadata['frame_start']
        assert abs(action.frame_range[1] - action.frame_range[0] - expected_duration) < 1e-4
        clip = {'name': source_name, 'fbx_action': action.name,
                'source_range': [metadata['frame_start'], metadata['frame_end']],
                'fbx_reimport_range': list(action.frame_range),
                'frame_offset': offset, 'samples': [],
                'maximum_position_error_m': 0.0, 'maximum_matrix_component_error': 0.0}
        for source_frame, expected_matrices in frames.items():
            set_action(imported_rig, action, source_frame + offset)
            evaluated = imported_rig.evaluated_get(bpy.context.evaluated_depsgraph_get())
            sample = {'source_frame': source_frame, 'fbx_frame': source_frame + offset,
                      'maximum_position_error_m': 0.0, 'maximum_matrix_component_error': 0.0,
                      'worst_position_bone': None, 'worst_matrix_bone': None}
            for name, expected_matrix in expected_matrices.items():
                actual_matrix = evaluated.matrix_world @ evaluated.pose.bones[name].matrix
                position_error = (actual_matrix.translation - expected_matrix.translation).length
                matrix_error = max(abs(actual_matrix[i][j] - expected_matrix[i][j])
                                   for i in range(4) for j in range(4))
                bone_samples += 1
                if position_error > sample['maximum_position_error_m']:
                    sample.update(maximum_position_error_m=position_error, worst_position_bone=name)
                if matrix_error > sample['maximum_matrix_component_error']:
                    sample.update(maximum_matrix_component_error=matrix_error, worst_matrix_bone=name)
            clip['samples'].append(sample)
            clip['maximum_position_error_m'] = max(clip['maximum_position_error_m'], sample['maximum_position_error_m'])
            clip['maximum_matrix_component_error'] = max(clip['maximum_matrix_component_error'], sample['maximum_matrix_component_error'])
        maximum_position = max(maximum_position, clip['maximum_position_error_m'])
        maximum_matrix = max(maximum_matrix, clip['maximum_matrix_component_error'])
        clip_reports.append(clip)

    geometry_reports = []
    for (name, frame), expected in source_geometry_cases.items():
        action = next(a for a in bpy.data.actions if a.name == name or a.name.endswith('|' + name))
        offset = action.frame_range[0] - action_metadata[name]['frame_start']
        set_action(imported_rig, action, frame + offset)
        actual = world_vertices(imported_meshes)
        error = symmetric_distance(actual, expected)
        geometry_reports.append({'action': name, 'source_frame': frame, 'fbx_frame': frame + offset,
                                 'source_vertices': len(expected), 'fbx_vertices': len(actual),
                                 'maximum_symmetric_vertex_distance_m': error,
                                 'largest_source_object_errors': source_object_errors(
                                     actual, expected, source_geometry_provenance[(name, frame)], source_modifier_stacks)})

    prop_reports = []
    for entry in manifest['props']:
        key, path = entry['key'], DELIVERY / entry['model']
        hashes[str(path)] = digest(path)
        import_empty(path)
        props = [obj for obj in bpy.context.scene.objects if obj.type == 'MESH']
        assert len(props) == 1
        assert not any(obj.type == 'ARMATURE' for obj in bpy.context.scene.objects)
        assert not any(obj.animation_data and obj.animation_data.action for obj in props)
        assert not any(mod.type == 'ARMATURE' for obj in props for mod in obj.modifiers)
        actual = [obj.matrix_world @ vertex.co for obj in props for vertex in obj.data.vertices]
        error = max(max_nearest_distance(actual, source_props[key]),
                    max_nearest_distance(source_props[key], actual))
        prop_reports.append({'key': key, 'file': str(path), 'sha256': hashes[str(path)],
                             'mesh_objects': 1, 'armatures': 0, 'animation_actions': 0,
                             'skin_modifiers': 0, 'maximum_symmetric_vertex_distance_m': error,
                             'source_vertices': len(source_props[key]), 'fbx_vertices': len(actual)})
    unchanged = all(digest(Path(path)) == value for path, value in hashes.items())
    assert unchanged
    passed = maximum_position < POSITION_TOLERANCE_M and maximum_matrix < MATRIX_TOLERANCE
    passed &= max(rest_matrix_errors.values()) < MATRIX_TOLERANCE
    passed &= rest_geometry_error < REST_GEOMETRY_TOLERANCE_M
    passed &= all(item['maximum_symmetric_vertex_distance_m'] < GEOMETRY_TOLERANCE_M for item in geometry_reports)
    passed &= all(item['maximum_symmetric_vertex_distance_m'] < POSITION_TOLERANCE_M for item in prop_reports)
    report = {'role': role, 'passed': passed, 'source': str(source), 'fbx': str(fbx),
              'files_unchanged_sha256': hashes, 'bone_mapping': mapping,
              'summary': {'clips': len(clip_reports), 'sampled_poses': sum(len(c['samples']) for c in clip_reports),
                          'sampled_bone_matrices': bone_samples,
                          'maximum_bone_position_error_m': maximum_position,
                          'maximum_matrix_component_error': maximum_matrix,
                          'position_tolerance_m': POSITION_TOLERANCE_M,
                          'matrix_component_tolerance': MATRIX_TOLERANCE,
                          'maximum_rest_matrix_component_error': max(rest_matrix_errors.values()),
                          'rest_geometry_error_m': rest_geometry_error,
                          'rest_geometry_tolerance_m': REST_GEOMETRY_TOLERANCE_M,
                          'posed_geometry_cases': len(geometry_reports),
                          'maximum_posed_geometry_error_m': max(item['maximum_symmetric_vertex_distance_m'] for item in geometry_reports),
                          'geometry_tolerance_m': GEOMETRY_TOLERANCE_M,
                          'rigid_prop_assets': len(prop_reports)},
              'rest_matrix_errors': rest_matrix_errors,
              'posed_geometry': {'method': 'Source preserve-volume vs reimported FBX with Blender preserve-volume enabled, symmetric nearest-vertex comparison',
                                 'acceptance_note': 'Posed geometry is accepted within 1 mm. Source ARMATURE then SOLIDIFY/BEVEL differs from FBX rest-baked shell modifiers then skinning. Deformation is not bit-exact; no geometry was changed for this audit. Bone, bind/rest matrix and rest-geometry limits remain unchanged.',
                                 'cases': geometry_reports},
              'clips': clip_reports, 'props': prop_reports}
    print('CHARACTER_FBX_AUDIT ' + json.dumps({'role': role, 'passed': passed, 'summary': report['summary'],
                                             'props': prop_reports}), flush=True)
    return report


if __name__ == '__main__':
    reports = [audit_role(role, count) for role, count in ROLES.items()]
    output = {'generated_at_utc': datetime.now(timezone.utc).isoformat(),
              'blender_version': bpy.app.version_string,
              'method': 'Independent source evaluated world bone matrices compared with reimported FBX; five poses per clip. Rigid props compared in CTRL_prop head local space.',
              'scope_limit': 'Measures FK bones, rest/bind matrices, actual posed geometry with source-equivalent preserve-volume deformation, and rigid props. Unity native linear skinning differs; the supplied Unity DQ implementation requires its own engine validation.',
              'all_passed': all(report['passed'] for report in reports), 'roles': reports}
    (HERE / 'character_fbx_roundtrip_report.json').write_text(json.dumps(output, ensure_ascii=False, indent=2), encoding='utf-8')
