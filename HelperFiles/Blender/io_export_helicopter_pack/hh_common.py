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

## Shared names, coordinate conversions and the issue list of the HoverHere pack exporter.
## Conventions: HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md

import math
import os
import re

import bpy
from mathutils import Quaternion

# Rotor reference orientation of the old exporters: an empty rotated like this has the shaft (+Y) along Blender +Z
ROTOR_Q_REF = Quaternion((0.7071068286895752, 0.7071068286895752, 0.0, 0.0))

ROTORS = (
    # role,        model collection,   empty,             blur collection,         blur empty
    ('mainrotor', 'MAINROTOR_EXPORT', 'Empty_Mainrotor', 'MAINROTOR_BLUR_EXPORT', 'Empty_Mainrotor_Blur'),
    ('tailrotor', 'TAILROTOR_EXPORT', 'Empty_Tailrotor', 'TAILROTOR_BLUR_EXPORT', 'Empty_Tailrotor_Blur'),
    ('propeller', 'PROPELLER_EXPORT', 'Empty_Propeller', 'PROPELLER_BLUR_EXPORT', 'Empty_Propeller_Blur'),
)

PARTS = (
    # role,      collection,        origin empty
    ('fuselage', 'FUSELAGE_EXPORT', None),
    ('motor',    'MOTOR_EXPORT',    'Empty_Motor'),
    ('maingear', 'MAINGEAR_EXPORT', 'Empty_Maingear'),
)

MECHANICS = (
    # role,                 prefix, collections (first one holds the points and axes empties)
    ('mainrotor_mechanics', 'MR_', ('MAINROTOR_MECHANICS_EXPORT', 'MAINROTOR_MECHANICS_EXPORT_OBJECTS')),
    ('tailrotor_mechanics', 'TR_', ('TAILROTOR_MECHANICS_EXPORT', 'TAILROTOR_MECHANICS_EXPORT_OBJECTS')),
)

# animated channels: collection name pattern -> channel role (setup-specific variants end with _SETUP_nnn_EXPORT)
CHANNEL_COLLECTIONS = (
    ('SKIDS_LEFT',              'gear_left'),
    ('SKIDS_RIGHT',             'gear_right'),
    ('WHEEL_LEFT',              'gear_left'),
    ('WHEEL_RIGHT',             'gear_right'),
    ('WHEEL_STEERING_CENTER',   'gear_steering_center'),
    ('WHEEL_STEERING_LEFT',     'gear_steering_left'),
    ('WHEEL_STEERING_RIGHT',    'gear_steering_right'),
    ('ANIMATION_DOORS',         'doors'),
    ('SPEED_BRAKE',             'speed_brake'),
    ('ANIMATION_PILOT',         'pilot'),
    ('ANIMATION_SPECIAL',       'special'),
)

SETUP_RE = re.compile(r'^SETUP_(\d{3})_EXPORT$')
CHANNEL_RE = re.compile(r'^(%s)(?:_SETUP_(\d{3}))?_EXPORT$' % '|'.join(c for c, _ in CHANNEL_COLLECTIONS))
CANOPY_SLOTS = 'ABCDEF'
CANOPY_MAPS = (('color', 'Canopy'), ('roughness', 'Canopy_Roughness'), ('metallic', 'Canopy_Metallic'), ('ao', 'Canopy_AO'))
IMAGE_EXTENSIONS = ('.png', '.jpg', '.jpeg', '.tga')

# Blender's own asset libraries are linked with absolute paths by Blender itself
BLENDER_ASSET_LIBRARY_RE = re.compile(r'^essentials_.*\.blend$')


def base_name(name):
    """Name without Blender's duplicate suffix (.001)."""
    head, dot, tail = name.rpartition('.')
    return head if dot and tail.isdigit() else name


def low_rpm_collection(rotor_collection):
    """Tag collection of the objects the rotor blur replaces at speed: MAINROTOR_EXPORT -> MAINROTOR_BLUR_LOW_RPM_OBJECTS_LIST."""
    return rotor_collection.replace('_EXPORT', '_BLUR_LOW_RPM_OBJECTS_LIST')


def pos_lh(v):
    """Blender world position -> physics posLH (right handed, x forward, y up, z right)."""
    return (v.x, v.z, -v.y)


def ori_lh(q):
    """Blender world orientation of a rotor empty -> physics oriLH (S123, degrees), as the old exporter computed it."""
    e = ROTOR_Q_REF.rotation_difference(q).to_euler('XYZ')
    return tuple(math.degrees(a) for a in (e.x, e.y, e.z))


def clean(x, digits=9):
    """Rounds and removes -0.0 for readable XML numbers."""
    v = round(float(x), digits)
    return 0.0 if v == 0 else v


def fmt(x, digits=9):
    return repr(clean(x, digits))


def collection(name):
    c = bpy.data.collections.get(name)
    return c if c is not None and c.library is None else None


def obj(name):
    o = bpy.data.objects.get(name)
    return o if o is not None and o.library is None else None


def helicopter_id():
    """Pack id: scene property hh_name, else the .blend file name without extension (case-sensitive)."""
    name = bpy.context.scene.get('hh_name')
    if name:
        return str(name)
    if not bpy.data.filepath:
        return None
    return os.path.splitext(os.path.basename(bpy.data.filepath))[0]


def repository_root():
    """Repository folder: the parent of the folder that holds the .blend (002_3D_Model)."""
    if not bpy.data.filepath:
        return None
    return os.path.dirname(os.path.dirname(os.path.abspath(bpy.data.filepath)))


class Issues:
    """Errors stop the export, warnings and infos are only reported."""

    def __init__(self):
        self.items = []

    def add(self, level, area, text):
        self.items.append((level, area, text))

    def error(self, area, text):
        self.add('ERROR', area, text)

    def warning(self, area, text):
        self.add('WARNING', area, text)

    def info(self, area, text):
        self.add('INFO', area, text)

    def count(self, level):
        return sum(1 for i in self.items if i[0] == level)

    @property
    def has_errors(self):
        return self.count('ERROR') > 0
