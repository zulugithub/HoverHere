## ##### BEGIN GPL LICENSE BLOCK #####
##
##  This program is free software; you can redistribute it and/or
##  modify it under the terms of the GNU General Public License
##  as published by the Free Software Foundation; either version 2
##  of the License, or (at your option) any later version.
##
##  This program is distributed in the hope that it will be useful,
##  but WITHOUT ANY WARRANTY; without even the implied warranty of
##  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
##  GNU General Public License for more details.
##
## ##### END GPL LICENSE BLOCK #####

## glTF (GLB) export of a scanned helicopter and a check of the written file.
## The scene is changed only temporarily (temporary collection, detached actions, base pose keys, baked material look) and restored.

import json
import struct

import bpy
from mathutils import Matrix

from . import hh_material_switch as switch

GLTF_SETTINGS = dict(
    export_format='GLB', use_selection=False, use_visible=False, use_renderable=False, use_active_scene=False,
    use_active_collection=True, use_active_collection_with_nested=True,
    export_yup=True, export_apply=True, export_extras=True, export_lights=True, export_cameras=False,
    export_materials='EXPORT', export_image_format='AUTO', export_texcoords=True, export_normals=True,
    export_animations=True, export_animation_mode='ACTIONS', export_merge_animation='ACTION',
    export_anim_single_armature=False, export_nla_strips=True, export_force_sampling=True,
    export_anim_slide_to_zero=True, export_reset_pose_bones=True, export_skins=True, export_influence_nb=4,
    export_def_bones=False, export_morph=True, export_hierarchy_flatten_objs=False,
)
TEMP_COLLECTION = 'HH_PACK_EXPORT_TMP'


def _supported_settings():
    names = {p.identifier for p in bpy.ops.export_scene.gltf.get_rna_type().properties}
    return {k: v for k, v in GLTF_SETTINGS.items() if k in names}, sorted(k for k in GLTF_SETTINGS if k not in names)


def _layer_collection(layer, name):
    if layer.collection.name == name:
        return layer
    for child in layer.children:
        found = _layer_collection(child, name)
        if found:
            return found
    return None


def _object_matrix(o):
    """World matrix of an object inside its own collection (linked objects that are only instanced are never evaluated)."""
    if o.parent is None:
        return o.matrix_basis.copy()
    return _object_matrix(o.parent) @ o.matrix_parent_inverse @ o.matrix_basis


def realize_instances(names, collection):
    """Temporary local copies of the objects of collection instances (e.g. the linked NexusXR receiver), parented to the
    instancing empty - the glTF exporter does not export instanced collections. Returns the created objects."""
    created = []
    for name in names:
        inst = bpy.data.objects[name]
        coll = inst.instance_collection if inst.instance_type == 'COLLECTION' else None
        if coll is None:
            continue
        offset = Matrix.Translation(-coll.instance_offset)
        for src in coll.all_objects:
            if src.type in ('CAMERA', 'LIGHT_PROBE'):
                continue
            copy = src.copy()
            copy.name = src.name
            collection.objects.link(copy)
            world = inst.matrix_world @ offset @ _object_matrix(src)
            copy.parent = inst
            copy.matrix_world = world
            created.append(copy)
    return created


# ---------------------------------------------------------------------------------------------------------------
# Pose bones: the exporter option export_reset_pose_bones puts every bone into its rest pose before it samples an action (so that
# the clips do not take over each other's values), and leaves them there. A bone channel that an action does not key is therefore
# exported at rest - an armature posed by hand (the seated pilot) would stand at its rest pose in every clip. Before the export
# every action gets temporary constant keys for the channels it does not key: the first frame (neutral pose) of another action that
# keys the channel, else the current pose. The keys and the pose are restored afterwards.
REST_VALUES = {'location': (0.0, 0.0, 0.0), 'rotation_quaternion': (1.0, 0.0, 0.0, 0.0), 'rotation_euler': (0.0, 0.0, 0.0),
               'rotation_axis_angle': (0.0, 0.0, 1.0, 0.0), 'scale': (1.0, 1.0, 1.0)}
POSE_PROPERTIES = tuple(REST_VALUES)


def _rotation_property(pose_bone):
    return {'QUATERNION': 'rotation_quaternion', 'AXIS_ANGLE': 'rotation_axis_angle'}.get(pose_bone.rotation_mode, 'rotation_euler')


def exported_actions(obj):
    """(action, slot) pairs the glTF exporter (animation mode ACTIONS) samples for an object: active action and NLA strips."""
    ad = obj.animation_data
    found = []
    if ad is None:
        return found
    if ad.action:
        found.append((ad.action, getattr(ad, 'action_slot', None)))
    for track in ad.nla_tracks:
        for strip in track.strips:
            if strip.action and all(strip.action != a for a, _ in found):
                found.append((strip.action, getattr(strip, 'action_slot', None)))
    return found


def _fcurves(action, slot):
    """F-curve collection of an action for one slot (layered actions), the legacy action.fcurves, or None."""
    if not hasattr(action, 'layers'):
        return getattr(action, 'fcurves', None)
    if slot is None and len(action.slots) == 1:
        slot = action.slots[0]
    if slot is None:
        return None
    for layer in action.layers:
        for strip in layer.strips:
            bag = strip.channelbag(slot)
            if bag is not None:
                return bag.fcurves
    return None


def base_pose_plan(armature):
    """Keys the export adds to the actions of an armature: [(action, fcurves, data path, index, value)] and the bones concerned."""
    actions = []
    for action, slot in exported_actions(armature):
        fcurves = _fcurves(action, slot)
        if fcurves is not None:
            actions.append((action, fcurves, {(fc.data_path, fc.array_index): fc for fc in fcurves}))
    plan, bones = [], set()
    if not actions:
        return plan, bones
    neutral = {}
    for action, _, keyed in actions:
        for key, fc in keyed.items():
            neutral.setdefault(key, fc.evaluate(action.frame_range[0]))
    for pb in armature.pose.bones:
        prefix = 'pose.bones["%s"].' % bpy.utils.escape_identifier(pb.name)
        for prop in ('location', _rotation_property(pb), 'scale'):
            current = getattr(pb, prop)
            for i, rest in enumerate(REST_VALUES[prop]):
                key = (prefix + prop, i)
                value = neutral.get(key, current[i])
                if abs(value - rest) < 1e-6:
                    continue  # the reset gives this value anyway
                for action, fcurves, keyed in actions:
                    if key not in keyed:
                        plan.append((action, fcurves, key[0], i, value))
                        bones.add(pb.name)
    return plan, bones


def _add_base_pose_keys(armatures):
    added = []
    for arm in armatures:
        plan, _ = base_pose_plan(arm)
        for action, fcurves, data_path, index, value in plan:
            fc = fcurves.new(data_path, index=index)
            fc.keyframe_points.add(1)
            fc.keyframe_points[0].co = (action.frame_range[0], value)
            fc.keyframe_points[0].interpolation = 'CONSTANT'
            fc.update()
            added.append((fcurves, fc))
    return added


def _pose_snapshot(armatures):
    return [(arm.name, pb.name, {p: tuple(getattr(pb, p)) for p in POSE_PROPERTIES}) for arm in armatures for pb in arm.pose.bones]


def _restore_pose(snapshot):
    for arm_name, bone_name, values in snapshot:
        pb = bpy.data.objects[arm_name].pose.bones.get(bone_name)
        if pb is not None:
            for prop, value in values.items():
                setattr(pb, prop, value)


def _push_extra_clips(extra_clips):
    """Temporary NLA track on the armature for every action chosen by hh_clip_<kind> that is not assigned to it (the exporter only
    samples the active action and NLA strips). Returns [(animation data, track)] to remove again."""
    pushed = []
    for arm_name, action_name in extra_clips:
        arm, action = bpy.data.objects[arm_name], bpy.data.actions[action_name]
        ad = arm.animation_data or arm.animation_data_create()
        track = ad.nla_tracks.new()
        track.name = 'HH_CLIP_TMP'
        strip = track.strips.new(action.name, int(action.frame_range[0]), action)
        slots = getattr(action, 'slots', None)
        if slots is not None and len(slots) == 1 and getattr(strip, 'action_slot', None) != slots[0]:
            strip.action_slot = slots[0]
        pushed.append((ad, track))
    return pushed


def export_glb(scan, filepath):
    """Exports the objects of the scan into one GLB. Returns the list of glTF options this Blender does not know."""
    scene = bpy.context.scene
    view_layer = bpy.context.view_layer
    settings, unknown = _supported_settings()
    previous_active = view_layer.active_layer_collection.collection.name
    armatures = [bpy.data.objects[n] for n in scan.export_objects if bpy.data.objects[n].type == 'ARMATURE']
    pose = _pose_snapshot(armatures)
    tmp = bpy.data.collections.new(TEMP_COLLECTION)
    scene.collection.children.link(tmp)
    detached = []
    realized = []
    base_keys = []
    pushed = []
    try:
        for name in scan.export_objects:
            tmp.objects.link(bpy.data.objects[name])
        realized = realize_instances(scan.export_objects, tmp)
        for name, _ in scan.unmapped_actions:
            ad = bpy.data.objects[name].animation_data
            detached.append((ad, ad.action, getattr(ad, 'action_slot', None)))
            ad.action = None
        pushed = _push_extra_clips(getattr(scan, 'extra_clips', []))
        if settings.get('export_reset_pose_bones'):
            base_keys = _add_base_pose_keys(armatures)
        view_layer.active_layer_collection = _layer_collection(view_layer.layer_collection, tmp.name)
        materials = [bpy.data.materials[m] for m in scan.materials]
        with switch.baked_for_export(materials):
            bpy.ops.export_scene.gltf(filepath=filepath, **settings)
    finally:
        for fcurves, fc in reversed(base_keys):
            fcurves.remove(fc)
        for ad, track in reversed(pushed):
            ad.nla_tracks.remove(track)
        _restore_pose(pose)
        for o in realized:
            bpy.data.objects.remove(o, do_unlink=True)
        for ad, action, slot in detached:
            ad.action = action
            if slot is not None and getattr(ad, 'action_slot', None) != slot:
                try:
                    ad.action_slot = slot
                except (TypeError, AttributeError, RuntimeError):
                    pass
        bpy.data.collections.remove(tmp)
        restored = _layer_collection(view_layer.layer_collection, previous_active)
        if restored:
            view_layer.active_layer_collection = restored
    return unknown


def read_glb_json(filepath):
    with open(filepath, 'rb') as f:
        data = f.read()
    magic, version, length = struct.unpack_from('<4sII', data, 0)
    if magic != b'glTF' or version != 2:
        raise ValueError('%s is no glTF 2.0 binary' % filepath)
    chunk_length, chunk_type = struct.unpack_from('<I4s', data, 12)
    if chunk_type != b'JSON':
        raise ValueError('%s: first chunk is not JSON' % filepath)
    return json.loads(data[20:20 + chunk_length].decode('utf-8'))


def dedupe_animation_channels(filepath):
    """Removes animation channels that target the same node property twice (Blender exports an action that is
    stashed twice in the NLA twice into the same animation). Returns {animation name: removed channels}."""
    with open(filepath, 'rb') as f:
        data = f.read()
    json_length = struct.unpack_from('<I', data, 12)[0]
    doc = json.loads(data[20:20 + json_length].decode('utf-8'))
    removed = {}
    for anim in doc.get('animations', []):
        seen, keep = set(), []
        for ch in anim['channels']:
            key = (ch['target'].get('node'), ch['target']['path'])
            if key in seen:
                removed[anim.get('name', '')] = removed.get(anim.get('name', ''), 0) + 1
                continue
            seen.add(key)
            keep.append(ch)
        anim['channels'] = keep
    if not removed:
        return removed
    new_json = json.dumps(doc, separators=(',', ':')).encode('utf-8')
    new_json += b' ' * (-len(new_json) % 4)
    rest = data[20 + json_length:]  # BIN chunk (header + data), unchanged
    total = 12 + 8 + len(new_json) + len(rest)
    with open(filepath, 'wb') as f:
        f.write(struct.pack('<4sII', b'glTF', 2, total))
        f.write(struct.pack('<I4s', len(new_json), b'JSON'))
        f.write(new_json)
        f.write(rest)
    return removed


def summary(doc):
    """Counts and names of a glTF document for the export report."""
    nodes = [n.get('name', '') for n in doc.get('nodes', [])]
    return {
        'nodes': nodes,
        'meshes': len(doc.get('meshes', [])),
        'materials': [m.get('name', '') for m in doc.get('materials', [])],
        'images': len(doc.get('images', [])),
        'skins': len(doc.get('skins', [])),
        'animations': [a.get('name', '') for a in doc.get('animations', [])],
        'lights': len(doc.get('extensions', {}).get('KHR_lights_punctual', {}).get('lights', [])),
        'extras_nodes': [n.get('name', '') for n in doc.get('nodes', []) if any(k.startswith('hh_') for k in n.get('extras', {}))],
    }
