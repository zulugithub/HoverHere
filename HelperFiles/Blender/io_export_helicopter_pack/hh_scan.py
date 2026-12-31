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

## Read-only scan of a helicopter .blend: what the pack exporter would export and what is wrong with it.
## Conventions: HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md (chapters 5 and 8)

import os
import re

import bpy

from . import hh_common as hc
from . import hh_gltf
from . import hh_material_switch as switch
from . import hh_mechanics
from . import hh_params

# material nodes the glTF exporter can translate (everything else between texture and output is lost)
GLTF_NODE_TYPES = {
    'OUTPUT_MATERIAL', 'BSDF_PRINCIPLED', 'TEX_IMAGE', 'NORMAL_MAP', 'UVMAP', 'TEX_COORD', 'MAPPING',
    'SEPARATE_COLOR', 'COMBINE_COLOR', 'SEPARATE_RGB', 'COMBINE_RGB', 'REROUTE', 'EMISSION', 'BSDF_TRANSPARENT',
    'VERTEX_COLOR', 'ATTRIBUTE', 'GLTF_SETTINGS',
}

# clip kinds per channel role, in layer order (first present = override layer, all others additive)
CLIP_LAYERS = {
    'gear': ('transition', 'deflection', 'rolling', 'steering'),
    'doors': ('transition', 'transition_rear'),
    'speed_brake': ('transition',),
    'special': ('transition',),
    'pilot': ('stick_forward', 'stick_backward', 'stick_left', 'stick_right', 'yaw_left', 'yaw_right', 'collective'),
}
CLIP_INPUTS = {
    ('gear', 'transition'): ('Wheel_Status', 'toggle'),
    ('gear', 'deflection'): ('Wheel_Deflection', 'driven'),
    ('gear', 'rolling'): ('Wheel_Rolling', 'driven'),
    ('gear', 'steering'): ('Wheel_Steering', 'driven'),
    ('doors', 'transition'): ('DoorsStatus', 'toggle'),
    ('doors', 'transition_rear'): ('DoorsRearStatus', 'toggle'),
    ('speed_brake', 'transition'): ('Speed_Brake_Status', 'toggle'),
    ('special', 'transition'): ('Status', 'toggle'),
}
MIRRORS = (('gear_left', 'gear_right'), ('gear_steering_left', 'gear_steering_right'))
FX_KINDS = ('afterburner', 'heatwave', 'smoke')  # game effect prefabs (HELICOPTER_PACK_SPEC.md chapter 5.11)
FX_TRIGGERS = ('booster',)  # hh_fx_trigger: the effect is only on while the booster is (up arrow)
AUDIO_ROLES = ('motor', 'mainrotor', 'tailrotor', 'propeller', 'servo_0', 'servo_1', 'servo_2', 'servo_3', 'booster', 'booster_continuous')
AUDIO_ROLE_ALIASES = {'booster_continous': 'booster_continuous'}  # former spelling, still accepted by the game
POINTS_COLLECTION_RE = re.compile(r'^Points(\.\d+)?$')
ID_RE = re.compile(r'^[A-Za-z0-9_\-]+$')


def clip_family(role):
    return 'gear' if role.startswith('gear') else role


def clip_kind(action_name, family):
    n = action_name.lower()
    if family == 'pilot':
        for k in CLIP_LAYERS['pilot']:
            if k in n:
                return k
        return None
    if 'doorsrear' in n and 'transition' in n:
        return 'transition_rear'
    for token, kind in (('transition', 'transition'), ('deflection', 'deflection'), ('rolling', 'rolling'),
                        ('rotation', 'rolling'), ('steering', 'steering')):
        if token in n:
            return kind
    if 'opened' in n or 'closed' in n:
        return 'end_pose'
    return None


class Group:
    def __init__(self, role, collections, origin=None, setup=None):
        self.role = role
        self.collections = collections
        self.origin = origin
        self.setup = setup
        self.objects = []          # exported object names
        self.subgroups = {}        # e.g. fixed / rotating parts of the mechanics

    @property
    def roots(self):
        names = set(self.objects)
        return [n for n in self.objects if not (bpy.data.objects[n].parent and bpy.data.objects[n].parent.name in names)]


class Channel:
    def __init__(self, role, collection, setup):
        self.role = role
        self.collections = [collection]
        self.setups = [setup] if setup else []
        self.objects = []
        self.armatures = []
        self.parts = {}            # object -> setups: objects of merged channels shown only in some of its setups
        self.clips = []            # dicts: kind, action, input, mode, layer, blend
        self.mirror_of = None
        self.id = None

    @property
    def roots(self):
        names = set(self.objects)
        return [n for n in self.objects if not (bpy.data.objects[n].parent and bpy.data.objects[n].parent.name in names)]


class Scan:
    def __init__(self):
        self.issues = hc.Issues()
        self.id = hc.helicopter_id()
        self.blend = bpy.data.filepath
        self.blend_dir = os.path.dirname(bpy.data.filepath) if bpy.data.filepath else None
        self.repo = hc.repository_root()
        self.scale = float(bpy.context.scene.get('hh_scale', 1.0))
        self.parameter_diffs = []  # (file, role, key, file value, generated value)
        self.groups = []
        self.setups = {}           # nnn -> Group
        self.channels = []
        self.anchors = []          # (object, {hh_ props})
        self.lights = []           # (object, light type, hh_light)
        self.rotors = {}           # role -> dict(empty, posLH, oriLH)
        self.mechanics = {}        # role -> mechanics object
        self.materials = []        # exported material names
        self.canopy_materials = {} # slot -> [material names]
        self.setup_textures = {}   # nnn -> [(slot, map, file)]
        self.export_objects = []
        self.unmapped_actions = [] # (object, action) detached during the export
        self.extra_clips = []      # (armature, action) chosen by hh_clip_<kind> but not assigned: pushed into the NLA during the export

        if not self.id:
            self.issues.error('file', 'the .blend file is not saved, no helicopter id')
            return
        if not ID_RE.match(self.id):
            self.issues.error('file', 'helicopter id %r contains characters other than A-Z a-z 0-9 _ -' % self.id)
        self._collections()
        self._rotors()
        self._parameter_files()
        self._mechanics()
        self._channels_clips()
        self._mirrors()
        self._base_pose()
        self._anchors_lights()
        self._materials()
        self._setup_textures()
        self._paths()
        self._skinning()
        self._export_objects()

    # ---------------------------------------------------------------------------------------------------------------
    def _collections(self):
        scene_colls = list(bpy.context.scene.collection.children_recursive)
        names = {c.name for c in scene_colls}
        known = {}
        low_rpm = {}   # tag collection -> role of the blur group
        for role, coll, origin in hc.PARTS:
            if coll in names:
                known[coll] = Group(role, [coll], origin)
        for role, coll, empty, blur_coll, blur_empty in hc.ROTORS:
            if coll in names:
                known[coll] = Group(role, [coll], empty)
            if blur_coll in names:
                known[blur_coll] = Group(role + '_blur', [blur_coll], blur_empty)
            if hc.low_rpm_collection(coll) in names:
                low_rpm[hc.low_rpm_collection(coll)] = role + '_blur'
        mech_sub = {}
        for role, prefix, colls in hc.MECHANICS:
            present = [c for c in colls if c in names]
            if present:
                g = Group(role, present, prefix + 'Empty_O')
                for c in present:
                    known[c] = g
                for sub in ('FIXED', 'ROTATING'):
                    sub_name = colls[0].replace('_EXPORT', '_%s_EXPORT' % sub)
                    if sub_name in names:
                        mech_sub[sub_name] = (g, sub.lower())
        setup_groups = {}
        channel_colls = []
        for c in scene_colls:
            m = hc.SETUP_RE.match(c.name)
            if m:
                g = Group('setup', [c.name], setup=m.group(1))
                known[c.name] = g
                setup_groups[m.group(1)] = g
                continue
            m = hc.CHANNEL_RE.match(c.name)
            if m:
                role = dict(hc.CHANNEL_COLLECTIONS)[m.group(1)]
                channel_colls.append((c, role, m.group(2)))
        recognized = set(known) | set(mech_sub) | set(low_rpm) | {c.name for c, _, _ in channel_colls}

        for c in scene_colls:
            if c.name in recognized:
                continue
            if 'LOW_RPM' in c.name.upper():
                self.issues.warning('collections', 'collection %r is not recognised (name typo? expected %s) - the blur will not '
                                    'hide its objects' % (c.name, hc.low_rpm_collection('<ROTOR>_EXPORT')))
            elif 'EXPORT' in c.name.upper():
                self.issues.warning('collections', 'collection %r is not recognised (name typo?) - it is not exported' % c.name)

        seen_groups = []
        for g in known.values():
            if g in seen_groups:
                continue
            seen_groups.append(g)
            objs = []
            for cname in g.collections:
                objs += self._owned(bpy.data.collections[cname], recognized)
            g.objects = _unique(objs)
            if g.origin and g.role != 'setup' and hc.obj(g.origin) is None:
                self.issues.error(g.role, 'origin empty %r is missing' % g.origin)
            if g.role == 'setup':
                self.setups[g.setup] = g
            else:
                self.groups.append(g)
        for sub_name, (g, sub) in mech_sub.items():
            g.subgroups[sub] = self._owned(bpy.data.collections[sub_name], recognized)
            g.objects = _unique(g.objects + g.subgroups[sub])

        for c, role, setup in channel_colls:
            ch = Channel(role, c.name, setup)
            ch.objects = _unique(self._owned(c, recognized))
            ch.armatures = [n for n in ch.objects if bpy.data.objects[n].type == 'ARMATURE']
            if setup and setup not in self.setups:
                self.issues.warning('channels', '%s belongs to setup %s, but there is no SETUP_%s_EXPORT' % (c.name, setup, setup))
            if not ch.objects:
                self.issues.info('channels', '%s is empty' % c.name)
                continue
            self.channels.append(ch)

        # an object in two non-setup groups is exported once; the first group wins
        owner = {}
        for g in self.groups:
            for n in list(g.objects):
                if n in owner and owner[n] is not g:
                    self.issues.warning('collections', '%r is in %s and %s - kept in %s' % (n, owner[n].role, g.role, owner[n].role))
                    g.objects.remove(n)
                else:
                    owner[n] = g

        # tag collections <ROTOR>_BLUR_LOW_RPM_OBJECTS_LIST: objects shown at low rpm that the blur replaces at speed; they are linked
        # additionally and exported by their own collection (rotor, mechanics, fuselage)
        exported = {n for g in self.groups + list(self.setups.values()) for n in g.objects} | \
                   {n for ch in self.channels for n in ch.objects}
        for tag, blur_role in low_rpm.items():
            blur = next((g for g in self.groups if g.role == blur_role), None)
            objs = _unique(self._owned(bpy.data.collections[tag], recognized))
            if blur is None:
                self.issues.warning('collections', '%s is ignored: there is no %s' % (tag, blur_role.upper() + '_EXPORT'))
                continue
            for n in objs:
                if n not in exported:
                    self.issues.warning('collections', '%r is in %s but in no exported collection - link it into its rotor '
                                        'or mechanics collection as well' % (n, tag))
            blur.subgroups['low_rpm'] = [n for n in objs if n in exported]
            if not blur.subgroups['low_rpm']:
                self.issues.info('collections', '%s is empty' % tag)

    def _owned(self, coll, recognized):
        """Exported objects of a collection, including child collections that are not recognised collections themselves."""
        result = []
        for o in coll.objects:
            if self._exportable(o):
                result.append(o.name)
        for child in coll.children:
            if child.name in recognized or POINTS_COLLECTION_RE.match(child.name):
                continue
            result += self._owned(child, recognized)
        return result

    @staticmethod
    def _exportable(o):
        if o.library is not None or o.type in ('CAMERA',):
            return False
        if hc.base_name(o.name).startswith('DUMMY_PLANE'):
            return False
        return True

    # ---------------------------------------------------------------------------------------------------------------
    def _rotors(self):
        for role, coll, empty, blur_coll, blur_empty in hc.ROTORS:
            e = hc.obj(empty)
            if e is None:
                if hc.collection(coll):
                    self.issues.error(role, '%s exists but %s is missing' % (coll, empty))
                continue
            if e.parent is not None:
                self.issues.warning(role, '%s has a parent - posLH/oriLH use its world transform' % empty)
            mw = e.matrix_world
            self.rotors[role] = {'empty': empty, 'posLH': tuple(self.scale * v for v in hc.pos_lh(mw.translation)),
                                 'oriLH': hc.ori_lh(mw.to_quaternion())}
            b = hc.obj(blur_empty)
            if b is not None and (b.matrix_world.translation - mw.translation).length > 1e-4:
                self.issues.warning(role, '%s is %.2f mm away from %s' % (blur_empty, 1000 * (b.matrix_world.translation - mw.translation).length, empty))

    def _parameter_files(self):
        """Compares the generated rotor geometry with the hand-made parameter files in 005_Parameter."""
        folder = os.path.join(self.repo, '005_Parameter') if self.repo else None
        if not folder or not os.path.isdir(folder):
            self.issues.info('parameters', 'no 005_Parameter folder next to 002_3D_Model')
            return
        files = sorted(f for f in os.listdir(folder) if f.startswith(self.id + '_parameter_file') and f.endswith('.xml'))
        if not files:
            self.issues.warning('parameters', 'no %s_parameter_file*.xml in 005_Parameter' % self.id)
        for f in files:
            try:
                diffs = hh_params.compare(self, os.path.join(folder, f))
            except Exception as e:  # a broken XML file must not stop the scan
                self.issues.warning('parameters', '%s cannot be read: %s' % (f, e))
                continue
            for role, key, old, new in diffs:
                self.parameter_diffs.append((f, role, key, old, new))
                self.issues.warning('parameters', '%s: %s.%s = (%s) in the file, Blender gives (%s)%s' % (
                    f, role, key, ', '.join(hc.fmt(v, 6) for v in old), ', '.join(hc.fmt(v, 6) for v in new),
                    ' - check the scene property hh_scale (now %g)' % self.scale if key == 'posLH' else ''))

    def _mechanics(self):
        for role, prefix, colls in hc.MECHANICS:
            if not hc.collection(colls[0]):
                continue
            try:
                mech = hh_mechanics.compute(role)
            except hh_mechanics.MissingPoint as e:
                self.issues.error(role, 'point/empty %s is missing - no kinematics XML' % e)
                continue
            self.mechanics[role] = mech
            dist, angle, worst = hh_mechanics.frame_deviation(mech)
            if dist > 1e-5 or angle > 0.01:
                self.issues.warning(role, 'axes empties differ from the frames computed from the points (%.3f mm, %.3f deg at %s) - '
                                    'run "Update mechanics frames" before exporting' % (dist * 1000, angle, worst))
            rotor = self.rotors.get(role.replace('_mechanics', ''))
            if rotor:
                d = (hc.obj(rotor['empty']).matrix_world.translation - mech.O).length
                if d > 1e-4:
                    self.issues.warning(role, '%sEmpty_O is %.2f mm away from %s (the rotor empty is authoritative)' % (prefix, d * 1000, rotor['empty']))

    # ---------------------------------------------------------------------------------------------------------------
    def _merge_channels(self):
        """Channels of one role that share objects (an armature linked into the collections of several setups) become one channel - the
        GLB has every object once. Objects that are not in all of the merged collections become parts, shown only in their setups;
        the objects of a general collection (no setup) are always shown, and a general channel stays general."""
        groups = []
        for ch in self.channels:
            joined = [g for g in groups if g[0].role == ch.role and any(set(ch.objects) & set(m.objects) for m in g)]
            if not joined:
                groups.append([ch])
                continue
            for g in joined[1:]:
                joined[0].extend(g)
                groups.remove(g)
            joined[0].append(ch)
        self.channels = [members[0] if len(members) == 1 else self._merged(members) for members in groups]

    def _merged(self, members):
        ch = Channel(members[0].role, members[0].collections[0], None)
        ch.collections = [c for m in members for c in m.collections]
        general = [m for m in members if not m.setups]
        ch.setups = [] if general else sorted({s for m in members for s in m.setups})
        ch.objects = _unique([n for m in members for n in m.objects])
        ch.armatures = _unique([a for m in members for a in m.armatures])
        always = set.intersection(*(set(m.objects) for m in members)) | {n for m in general for n in m.objects}
        parts = {n: sorted({s for m in members if n in m.objects for s in m.setups}) for n in ch.objects if n not in always}
        for n, setups in parts.items():
            parent = bpy.data.objects[n].parent
            if not (parent and parts.get(parent.name) == setups):  # below a part with the same setups it follows its parent
                ch.parts[n] = setups
        shared = [n for n in ch.objects if sum(n in m.objects for m in members) > 1]
        self.issues.info(ch.collections[0], '%d collections share %s - exported as one channel%s' % (
            len(members), ', '.join(shared[:3]) + (' ...' if len(shared) > 3 else ''),
            ', %d part(s) shown per setup' % len(ch.parts) if ch.parts else ''))
        return ch

    def _channels_clips(self):
        self._merge_channels()
        for ch in self.channels:
            family = clip_family(ch.role)
            candidates = []
            for n in ch.objects:
                ad = bpy.data.objects[n].animation_data
                if ad is None:
                    continue
                if ad.action:
                    candidates.append((n, ad.action.name))
                stashed = [s.action.name for t in ad.nla_tracks for s in t.strips if s.action]
                for action in sorted(set(stashed)):
                    if stashed.count(action) > 1:
                        self.issues.warning(ch.collections[0], 'action %r is %d times in the NLA of %r - remove the extra NLA '
                                            'track(s); the exporter keeps one' % (action, stashed.count(action), n))
                candidates += [(n, a) for a in stashed]
            by_kind = {}   # kind -> {action: [objects that have it]}
            for owner, action in _unique(candidates):
                kind = clip_kind(action, family)
                if kind is None:
                    self.issues.info(ch.collections[0], 'action %r of %r is not a known clip name - ignored' % (action, owner))
                    continue
                if kind == 'end_pose':
                    continue
                by_kind.setdefault(kind, {}).setdefault(action, []).append(owner)
            explicit = {}
            for a in ch.armatures:
                for key, value in bpy.data.objects[a].items():
                    if key.startswith('hh_clip_'):
                        kind = key[len('hh_clip_'):]
                        if str(value) not in bpy.data.actions:
                            self.issues.error(ch.collections[0], '%s.%s names the missing action %r' % (a, key, value))
                        else:
                            explicit.setdefault(kind, {}).setdefault(str(value), []).append(a)
                            assigned = {act.name for act, _ in hh_gltf.exported_actions(bpy.data.objects[a])}
                            if str(value) not in assigned and (a, str(value)) not in self.extra_clips:
                                self.extra_clips.append((a, str(value)))
            by_kind.update(explicit)  # hh_clip_<kind> of any armature of the channel replaces the candidates of that kind
            if family == 'pilot':
                for kind in CLIP_LAYERS['pilot']:
                    if kind in by_kind:
                        continue
                    lost = [a.name for a in bpy.data.actions if a.library is None and clip_kind(a.name, 'pilot') == kind]
                    if lost:
                        self.issues.warning(ch.collections[0], 'pilot clip %r missing: action %s is not on the pilot armature - '
                                            'push it into the NLA of %s or set the property hh_clip_%s'
                                            % (kind, ', '.join(repr(x) for x in lost), ', '.join(ch.armatures) or '?', kind))
            layer = 0
            for kind in CLIP_LAYERS[family]:
                owners = by_kind.get(kind)
                if not owners:
                    continue
                # actions of one kind on different objects (e.g. the weapon armatures of the Bell222) play together in one layer;
                # two actions on the same object are ambiguous
                taken = {}
                for action, objects in owners.items():
                    for o in objects:
                        if o in taken:
                            self.issues.error(ch.collections[0], 'several actions for clip %r on %s: %s, %s - set the armature property hh_clip_%s'
                                              % (kind, o, taken[o], action, kind))
                        taken[o] = action
                inp, mode = CLIP_INPUTS.get((family, kind), (kind, 'driven'))
                for action in owners:
                    speed, speed_reverse = self._clip_speeds(ch, action, mode)
                    ch.clips.append({'kind': kind, 'action': action, 'input': inp, 'mode': mode, 'layer': layer,
                                     'blend': 'override' if layer == 0 else 'additive',
                                     'speed': speed, 'speed_reverse': speed_reverse})
                layer += 1
            if not ch.clips:
                self.issues.warning(ch.collections[0], 'no clip found (active action or NLA strip of %s)' % (', '.join(ch.objects[:3])))

    def _clip_speeds(self, ch, action_name, mode):
        """Action properties hh_speed / hh_speed_reverse of a toggle clip: playback speed first -> last frame and back (None = 1)."""
        action = bpy.data.actions.get(action_name)
        speeds = []
        for key in ('hh_speed', 'hh_speed_reverse'):
            raw = action.get(key) if action is not None else None
            if raw is None:
                speeds.append(None)
                continue
            if mode != 'toggle':
                self.issues.info(ch.collections[0], '%s.%s ignored: only transitions (toggle clips) have a speed' % (action_name, key))
                speeds.append(None)
                continue
            try:
                value = float(raw)
            except (TypeError, ValueError):
                value = 0.0
            if value <= 0:
                self.issues.error(ch.collections[0], '%s.%s must be a positive number (is %r)' % (action_name, key, raw))
                value = None
            speeds.append(value)
        return speeds

    def _mirrors(self):
        scopes = {}
        for ch in self.channels:
            for s in (ch.setups or [None]):
                scopes.setdefault(s, {})[ch.role] = ch
        added = []
        for left, right in MIRRORS:
            for scope, roles in scopes.items():
                if left in roles and right not in roles and not (scope and right in scopes.get(None, {})):
                    src = roles[left]
                    twin = next((m for m in added if m.mirror_of is src), None)
                    if twin is None:
                        twin = Channel(right, src.collections[0], None)
                        twin.collections = []
                        twin.mirror_of = src
                        added.append(twin)
                    if scope:
                        twin.setups.append(scope)
        self.channels += added
        counts = {}
        for ch in self.channels:
            counts[ch.role] = counts.get(ch.role, 0) + 1
            ch.id = '%s_%d' % (ch.role, counts[ch.role])

    # ---------------------------------------------------------------------------------------------------------------
    def _base_pose(self):
        for ch in self.channels:
            for a in ch.armatures:
                plan, bones = hh_gltf.base_pose_plan(bpy.data.objects[a])
                if bones:
                    self.issues.info(ch.collections[0], '%s: %d posed bone(s) are not keyed by every clip - the export writes their pose '
                                     '(the first frame of a clip that keys them, else the current pose) into the other clips' % (a, len(bones)))

    def _anchors_lights(self):
        exported = {n for g in self.groups + list(self.setups.values()) for n in g.objects} | \
                   {n for ch in self.channels for n in ch.objects}
        mirrored = {n: ch.mirror_of.id for ch in self.channels if ch.mirror_of for n in ch.mirror_of.objects}
        for n in sorted(exported):
            o = bpy.data.objects[n]
            props = {k: (o[k].to_list() if hasattr(o[k], 'to_list') else o[k]) for k in o.keys() if k.startswith('hh_')}
            if 'hh_collider' in props:
                # glTF has no empty size: the edge length of the cube goes into the manifest, the node scale does the rest
                if props['hh_collider'] not in ('rotor_strike', 'fuselage_strike'):
                    self.issues.warning('colliders', '%r has no valid hh_collider (rotor_strike, fuselage_strike)' % n)
                if o.type != 'EMPTY' or o.empty_display_type != 'CUBE':
                    self.issues.warning('colliders', '%r: hh_collider needs an empty with display type Cube' % n)
                else:
                    props['hh_collider_size'] = round(2.0 * o.empty_display_size, 6)
            if 'hh_fx' in props:
                if props['hh_fx'] not in FX_KINDS:
                    self.issues.warning('effects', '%r: hh_fx %r is no game effect (%s)' % (n, props['hh_fx'], ', '.join(FX_KINDS)))
                if o.type != 'EMPTY':
                    self.issues.warning('effects', '%r: hh_fx belongs on an empty (the effect is placed at its origin)' % n)
            if 'hh_fx_trigger' in props:
                if props['hh_fx_trigger'] not in FX_TRIGGERS:
                    self.issues.warning('effects', '%r: hh_fx_trigger %r is unknown (%s) - the effect is always on'
                                        % (n, props['hh_fx_trigger'], ', '.join(FX_TRIGGERS)))
                if 'hh_fx' not in props:
                    self.issues.warning('effects', '%r: hh_fx_trigger without hh_fx' % n)
            if 'hh_audio' in props:
                role = props['hh_audio']
                if role in AUDIO_ROLE_ALIASES:
                    self.issues.info('audio', '%r: hh_audio %r is the former spelling, the game accepts it - better %r'
                                     % (n, role, AUDIO_ROLE_ALIASES[role]))
                elif role not in AUDIO_ROLES:
                    self.issues.warning('audio', '%r: hh_audio %r is no sound role (%s) - the game ignores it' % (n, role, ', '.join(AUDIO_ROLES)))
            if props:
                self.anchors.append((n, props))
            if o.type == 'LIGHT':
                kind = o.get('hh_light')
                self.lights.append((n, o.data.type, kind))
                if kind not in ('position_blinking', 'landing'):
                    self.issues.warning('lights', 'light %r has no valid hh_light (position_blinking, landing)' % n)
                missing = [k for k in ('hh_light_range', 'hh_light_intensity') if k not in o.keys()]
                if missing:
                    self.issues.info('lights', 'light %r has no %s (Unity values) - the game uses its defaults for %s'
                                     % (n, ' / '.join(missing), kind))
                mirror_color = props.get('hh_light_color_mirrored')
                if mirror_color is not None and not _is_color(mirror_color):
                    self.issues.warning('lights', 'light %r: hh_light_color_mirrored must be a colour (3 numbers, linear like the light colour)' % n)
                if n in mirrored and mirror_color is None:
                    self.issues.info('lights', 'light %r is mirrored with channel %s and keeps its colour there - set hh_light_color_mirrored '
                                     'for another colour on the right side' % (n, mirrored[n]))
                elif n not in mirrored and mirror_color is not None:
                    self.issues.info('lights', 'light %r: hh_light_color_mirrored is not used (the light is in no mirrored channel)' % n)

    def _materials(self):
        mats = []
        for n in self._all_exported():
            o = bpy.data.objects[n]
            for slot in getattr(o, 'material_slots', []):
                if slot.material and slot.material.name not in mats:
                    mats.append(slot.material.name)
        self.materials = mats
        procedural = []
        for name in mats:
            m = bpy.data.materials[name]
            if m.node_tree is None:
                continue
            status, p, b, out = switch.inspect_material(m)
            if status not in ('none', 'procedural', 'baked', 'other'):
                self.issues.error('materials', '%s: %s' % (name, status))
                continue
            if status in ('procedural', 'baked', 'other'):
                start = b
            else:
                out = switch._active_output(m.node_tree)
                links = out.inputs['Surface'].links if out else []
                start = links[0].from_node if links else None
            bad = sorted({t for t in _upstream_types(start)} - GLTF_NODE_TYPES) if start else []
            if bad:
                procedural.append('%s (%s)' % (name, ', '.join(bad)))
            base = hc.base_name(name)
            if re.match(r'^Canopy_[A-F]$', base):
                self.canopy_materials.setdefault(base[-1], []).append(name)
        if procedural:
            self.issues.warning('materials', '%d material(s) use nodes glTF cannot export (bake them or accept the simpler look): %s'
                                % (len(procedural), '; '.join(procedural)))

    def _setup_textures(self):
        if not self.blend_dir:
            return
        files = {f.lower(): f for f in os.listdir(self.blend_dir)}
        for nnn in sorted(self.setups):
            found = []
            for slot in hc.CANOPY_SLOTS:
                for map_kind, stem in hc.CANOPY_MAPS:
                    for ext in hc.IMAGE_EXTENSIONS:
                        fname = '%s_%s_%s_%s%s' % (self.id, stem, nnn, slot, ext)
                        if fname.lower() in files:
                            found.append((slot, map_kind, files[fname.lower()]))
                            break
            self.setup_textures[nnn] = found
            if self.canopy_materials and not any(f[1] == 'color' for f in found):
                self.issues.warning('setups', 'setup %s: no canopy texture %s_Canopy_%s_<A..F> next to the .blend' % (nnn, self.id, nnn))

    def _paths(self):
        common = os.sep + 'HoverHere-Heli-Common' + os.sep
        for lib in bpy.data.libraries:
            if hc.BLENDER_ASSET_LIBRARY_RE.match(lib.name):
                continue
            p = lib.filepath
            ap = os.path.normpath(bpy.path.abspath(p))
            if not p.startswith('//'):
                self.issues.warning('paths', 'library %s has an absolute path %s' % (lib.name, p))
            elif self.repo and not ap.startswith(self.repo + os.sep) and common not in ap:
                self.issues.warning('paths', 'library %s lies outside the repository and HoverHere-Heli-Common: %s' % (lib.name, ap))
            if not os.path.exists(ap):
                self.issues.error('paths', 'library %s not found: %s' % (lib.name, ap))
        used = set()
        for name in self.materials:
            m = bpy.data.materials[name]
            if m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == 'TEX_IMAGE' and nd.image:
                        used.add(nd.image)
        for im in sorted(used, key=lambda i: i.name):
            if im.source != 'FILE' or im.packed_file:
                if im.packed_file and im.library is None:
                    self.issues.info('paths', 'image %s is packed into the .blend (check its licence in CREDITS.md)' % im.name)
                continue
            fp = im.filepath_raw
            ap = os.path.normpath(bpy.path.abspath(fp, library=im.library))
            if not fp.startswith('//'):
                self.issues.warning('paths', 'image %s has an absolute path %s' % (im.name, fp))
            elif im.library is None and self.repo and not ap.startswith(self.repo + os.sep):
                self.issues.warning('paths', 'image %s lies outside the repository: %s' % (im.name, fp))
            if not os.path.exists(ap):
                self.issues.warning('paths', 'image %s not found: %s' % (im.name, ap))

    def _skinning(self):
        for n in self._all_exported():
            o = bpy.data.objects[n]
            if o.type != 'MESH' or not any(md.type == 'ARMATURE' for md in o.modifiers):
                continue
            mx = max((sum(1 for g in v.groups if g.weight > 0) for v in o.data.vertices), default=0)
            if mx > 4:
                self.issues.warning('skinning', '%s has up to %d bone weights per vertex - glTF keeps the 4 strongest' % (n, mx))

    def _all_exported(self):
        names = []
        for g in self.groups + [self.setups[k] for k in sorted(self.setups)]:
            names += g.objects
        for ch in self.channels:
            names += ch.objects
        return _unique(names)

    def _export_objects(self):
        self.export_objects = self._all_exported()
        for n in self.export_objects:
            o = bpy.data.objects[n]
            if o.instance_type == 'COLLECTION' and o.instance_collection:
                c = o.instance_collection
                self.issues.info('instances', '%s instances collection %s%s (%d objects) - exported as real objects' % (
                    n, c.name, ' from ' + c.library.name if c.library else '', len(c.all_objects)))
        channel_objects = {n for ch in self.channels for n in ch.objects}
        for n in self.export_objects:
            ad = bpy.data.objects[n].animation_data
            if ad and ad.action and n not in channel_objects:
                self.unmapped_actions.append((n, ad.action.name))
        if self.unmapped_actions:
            self.issues.info('animations', '%d object action(s) outside animation channels are not exported: %s'
                             % (len(self.unmapped_actions), ', '.join('%s (%s)' % x for x in self.unmapped_actions)))

    # ---------------------------------------------------------------------------------------------------------------
    def report(self):
        L = []
        add = L.append
        add('=' * 100)
        add('HoverHere pack scan: %s' % self.id)
        add('  file:       %s' % self.blend)
        add('  repository: %s' % self.repo)
        add('  scale:      %g (scene property hh_scale)' % self.scale)
        add('-' * 100)
        add('GROUPS (always visible unless noted)')
        for g in self.groups:
            sub = ''.join(' | %s: %d' % (k, len(v)) for k, v in g.subgroups.items())
            add('  %-22s %-46s origin=%-22s objects=%3d roots=%d%s' % (g.role, '+'.join(g.collections), g.origin or '-',
                                                                     len(g.objects), len(g.roots), sub))
        for g in self.groups:
            if g.subgroups.get('low_rpm'):
                add('  %-22s low rpm (replaced by the blur at speed): %s' % (g.role, ', '.join(g.subgroups['low_rpm'])))
        add('ROTORS (physics parameters, right handed)')
        for role, r in self.rotors.items():
            add('  %-10s %-16s posLH=(%s)  oriLH=(%s)' % (role, r['empty'], ', '.join(hc.fmt(v, 6) for v in r['posLH']),
                                                        ', '.join(hc.fmt(v, 3) for v in r['oriLH'])))
        add('MECHANICS')
        for role, m in self.mechanics.items():
            dist, angle, worst = hh_mechanics.frame_deviation(m)
            add('  %-20s blades=%d  frames computed=%d  stored axes deviation: %.4f mm / %.4f deg' % (role, m.blades, len(m.frames), dist * 1000, angle))
        add('SETUPS (T key)')
        for nnn in sorted(self.setups):
            g = self.setups[nnn]
            chans = [ch.id for ch in self.channels if nnn in ch.setups]
            tex = ', '.join('%s:%s' % (s, k) for s, k, f in self.setup_textures.get(nnn, []))
            add('  %s  objects=%2d  channels=%s  textures=%s' % (nnn, len(g.objects), ', '.join(chans) or '-', tex or '-'))
        add('CHANNELS (animations)')
        for ch in self.channels:
            scope = 'setups ' + ' '.join(ch.setups) if ch.setups else 'all setups'
            if ch.mirror_of:
                add('  %-24s mirror of %s (%s)' % (ch.id, ch.mirror_of.id, scope))
                continue
            add('  %-24s %s  root=%s  [%s]' % (ch.id, '+'.join(ch.collections), ', '.join(ch.roots), scope))
            for n, setups in ch.parts.items():
                add('      part %-32s setups %s' % (n, ' '.join(setups)))
            for c in ch.clips:
                speed = ''
                if c['mode'] == 'toggle':
                    speed = '  speed %g / reverse %g' % (c['speed'] or 1, c['speed_reverse'] or 1)
                add('      layer %d %-8s %-6s %-18s <- %s%s' % (c['layer'], c['blend'], c['mode'], c['input'], c['action'], speed))
        add('CANOPY MATERIALS (texture swap): %s' % (', '.join('%s=%s' % (k, '/'.join(v)) for k, v in sorted(self.canopy_materials.items())) or '-'))
        add('ANCHORS (hh_ properties): %s' % (', '.join('%s %s' % (n, p) for n, p in self.anchors) or '-'))
        add('LIGHTS: %s' % (', '.join('%s (%s, %s)' % x for x in self.lights) or '-'))
        add('EXPORT: %d objects, %d materials' % (len(self.export_objects), len(self.materials)))
        add('-' * 100)
        for level in ('ERROR', 'WARNING', 'INFO'):
            for lv, area, text in self.issues.items:
                if lv == level:
                    add('%-7s [%s] %s' % (lv, area, text))
        add('-' * 100)
        add('%d error(s), %d warning(s), %d info(s)' % (self.issues.count('ERROR'), self.issues.count('WARNING'), self.issues.count('INFO')))
        add('=' * 100)
        return '\n'.join(L)


def _unique(items):
    seen = set()
    out = []
    for i in items:
        if i not in seen:
            seen.add(i)
            out.append(i)
    return out


def _is_color(value):
    if isinstance(value, str):
        return False
    try:
        return len([float(v) for v in value]) in (3, 4)
    except (TypeError, ValueError):
        return False


def _upstream_types(node):
    """Types of all nodes that feed node (directly or indirectly)."""
    seen, stack = set(), [node]
    while stack:
        n = stack.pop()
        if n is None or n in seen:
            continue
        seen.add(n)
        for inp in n.inputs:
            for link in inp.links:
                stack.append(link.from_node)
    return {'GLTF_SETTINGS' if n.type == 'GROUP' and n.node_tree and n.node_tree.name.startswith('glTF') else n.type for n in seen}
