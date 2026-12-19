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

## Rotor mechanics kinematics (main rotor swashplate, tail rotor pitch control) computed from the point empties.
## Same math as io_export_mainrotor_mechanics_2_hoverhere.py / io_export_tailrotor_mechanics_2_hoverhere.py, but
## everything is computed in memory: the scene is only changed by update_axes_empties().
## XML layout: HoverHerePhysics/schema/mechanics.yaml

import math

from mathutils import Matrix, Vector

from . import hh_common as hc

XML_HEADER = ('<?xml version="1.0"?>\n<%s xmlns:xsd="http://www.w3.org/2001/XMLSchema" '
              'xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">\n')


class MissingPoint(Exception):
    pass


def coordinate_system(m, start, end):
    """Frame at start, -z along start->end, y towards m (compatible with Unity's Quaternion.LookRotation)."""
    forward = -(end - start)
    upward = m - start
    x = upward.cross(forward)
    rot = Matrix((x.normalized(), forward.cross(x).normalized(), forward.normalized()))
    return Matrix.Translation(start) @ rot.to_4x4().transposed()


class _Rotor:
    """Common access to the prefixed empties of one rotor mechanics."""

    def __init__(self, prefix):
        self.prefix = prefix
        o = hc.obj(prefix + 'Empty_O')
        if o is None:
            raise MissingPoint(prefix + 'Empty_O')
        self.O = o.matrix_world.translation.copy()
        self.q_O = o.matrix_world.to_quaternion()
        self.R_O_T = self.q_O.to_matrix().transposed()

    def name(self, n):
        return self.prefix + n

    def world(self, n):
        o = hc.obj(self.name(n))
        if o is None:
            raise MissingPoint(self.name(n))
        return o.matrix_world.translation.copy()

    def exists(self, n):
        return hc.obj(self.name(n)) is not None

    def count(self, pattern):
        i = 0
        while self.exists(pattern % i):
            i += 1
        return i


class MainrotorMechanics(_Rotor):
    def __init__(self):
        super().__init__('MR_')
        # the old exporter shifted all MR_ objects so that MR_Empty_O was at the origin: positions are relative to O
        self.blades = self.count('Empty_E%d')
        p = {}
        for n in ['Empty_K', 'Empty_J'] + ['Empty_%s%d' % (c, i) for c in 'ABC' for i in range(3)] + \
                 ['Empty_A%d0' % i for i in range(3)] + \
                 ['Empty_%s%d' % (c, i) for c in 'DE' for i in range(self.blades)] + \
                 ['Empty_%s%d' % (c, i) for c in 'FGH' for i in range(2)]:
            p[n] = self.world(n) - self.O
        # servo frame origins are moved along the servo axis so that their xy-plane goes through B_i
        for i in range(3):
            axes = hc.obj(self.name('Empty_Axes_A%d' % i))
            if axes is None:
                raise MissingPoint(self.name('Empty_Axes_A%d' % i))
            z = axes.matrix_world.to_quaternion().to_matrix() @ Vector((0, 0, 1))
            r_a = axes.matrix_world.translation - self.O
            p['Empty_A%d' % i] = r_a - z.normalized() * ((r_a - p['Empty_B%d' % i]) @ z)
        self.p = p
        K = p['Empty_K']
        nj = Vector((0.0, 0.0, 1.0))
        f = {
            'Empty_Axes_Swashplate_Stationary': coordinate_system(p['Empty_C0'], K, nj - K),
            'Empty_Axes_Swashplate_Rotating': coordinate_system(p['Empty_D0'], K, nj - K),
        }
        for i in range(3):
            f['Empty_Axes_A%d' % i] = coordinate_system(p['Empty_B%d' % i], p['Empty_A%d' % i], p['Empty_A%d0' % i])
            f['Empty_Axes_B%d' % i] = coordinate_system(K, p['Empty_B%d' % i], p['Empty_C%d' % i])
        for i in range(self.blades):
            f['Empty_Axes_D%d' % i] = coordinate_system(K, p['Empty_D%d' % i], p['Empty_E%d' % i])
            n_blade = Matrix.Rotation(-i * math.radians(360 / self.blades), 3, 'Z') @ Vector((1.0, 0.0, 0.0))
            f['Empty_Axes_Blade%d' % i] = coordinate_system(p['Empty_E%d' % i], Vector((0.0, 0.0, 0.0)), n_blade)
        for i, n in ((0, Vector((0.0, 1.0, 0.0))), (1, Vector((0.0, -1.0, 0.0)))):
            F, G, H = p['Empty_F%d' % i], p['Empty_G%d' % i], p['Empty_H%d' % i]
            f['Empty_Axes_F%d' % i] = coordinate_system(G, F, n + F)
            f['Empty_Axes_G%d' % i] = coordinate_system(H, G, n + G)
        # frames relative to O -> world
        self.frames = {k: Matrix.Translation(self.O) @ m for k, m in f.items()}

    def q(self, frame):
        return self.frames[frame].to_quaternion()

    def xml(self, scale=1.0):
        p, R = self.p, self.R_O_T
        K, J = p['Empty_K'], p['Empty_J']
        w = _Writer('stru_mainrotor_mechanics', scale)
        w.scalar('blades_count', self.blades)
        w.position('r_KO_O', R @ K)
        w.open('limb_stationary')
        for i in range(3):
            A, B, C = p['Empty_A%d' % i], p['Empty_B%d' % i], p['Empty_C%d' % i]
            q_A = self.q('Empty_Axes_A%d' % i)
            w.comment('############## STATIONARY LIMB %d ##############' % i)
            w.open('stru_limb_stationary', 1)
            w.open('parameter', 1)
            w.matrix('A_OLAi', self.q_O.rotation_difference(q_A).to_matrix())
            w.position('r_AiO_O', R @ A)
            w.position('r_BiAi_LAi', q_A.to_matrix().transposed() @ (B - A))
            w.position('r_CiK_LK', R @ (C - K))
            w.length('l_BiAi', (B - A).length)
            w.length('l_CiBi', (C - B).length)
            w.close('parameter', 1)
            w.close('stru_limb_stationary', 1)
        w.close('limb_stationary')
        w.comment('##############')
        w.open('limb_rotating')
        for i in range(self.blades):
            D, E = p['Empty_D%d' % i], p['Empty_E%d' % i]
            w.comment('############## ROTATING LIMB %d ##############' % i)
            w.open('stru_limb_rotating', 1)
            w.open('parameter', 1)
            w.position('r_DiJ_LJ', R @ (D - K))
            w.position('r_EiO_O', R @ E)
            w.length('l_DiJ', (D - J).length)
            w.length('l_EiDi', (E - D).length)
            w.length('l_EiO', E.length)
            w.close('parameter', 1)
            w.close('stru_limb_rotating', 1)
        w.close('limb_rotating')
        w.comment('##############')
        w.open('driver_rotating')
        for i in range(2):
            F, G, H = p['Empty_F%d' % i], p['Empty_G%d' % i], p['Empty_H%d' % i]
            w.comment('############## ROTATING SWAHPLATE DRIVE %d ##############' % i)
            w.open('stru_driver_rotating', 1)
            w.open('parameter', 1)
            w.position('r_FiO_O', R @ F)
            w.length('l_GiFi', (G - F).length)
            w.length('l_HiGi', (H - G).length)
            w.length('l_HiJ', (H - J).length)
            w.close('parameter', 1)
            w.close('stru_driver_rotating', 1)
        w.close('driver_rotating')
        return w.text()


class TailrotorMechanics(_Rotor):
    def __init__(self):
        super().__init__('TR_')
        self.blades = self.count('Empty_H%d')
        p = {}
        for n in ['Empty_%s' % c for c in ('A', 'A0', 'B', 'C', 'D', 'D0', 'E', 'F', 'K', 'J', 'G0', 'PR')] + \
                 ['Empty_%s%d' % (c, i) for c in 'GHI' for i in range(self.blades)] + \
                 ['Empty_G%d0' % i for i in range(self.blades)]:
            p[n] = self.world(n)
        self.p = p
        up = Vector((0.0, 1.0, 0.0))
        f = {
            'Empty_Axes_A': coordinate_system(p['Empty_B'], p['Empty_A'], p['Empty_A0']),
            'Empty_Axes_B': coordinate_system(p['Empty_K'], p['Empty_B'], p['Empty_C']),
            'Empty_Axes_D': coordinate_system(p['Empty_C'], p['Empty_D'], p['Empty_D0']),
            'Empty_Axes_K': coordinate_system(p['Empty_F'], p['Empty_K'], up + p['Empty_K']),
            'Empty_Axes_J': coordinate_system(p['Empty_G0'], p['Empty_J'], up + p['Empty_J']),
        }
        for i in range(self.blades):
            f['Empty_Axes_G%d' % i] = coordinate_system(p['Empty_H%d' % i], p['Empty_G%d' % i], p['Empty_G%d0' % i])
            n_blade = Matrix.Rotation(-i * math.radians(360 / self.blades), 3, 'Y') @ Vector((1.0, 0.0, 0.0))
            f['Empty_Axes_Blade%d' % i] = coordinate_system(p['Empty_H%d' % i], p['Empty_PR'], n_blade + p['Empty_PR'])
        self.frames = f

    def q(self, frame):
        return self.frames[frame].to_quaternion()

    def xml(self, scale=1.0):
        p, R, O = self.p, self.R_O_T, self.O
        A, B, C, D, E, K, J = (p['Empty_' + c] for c in 'ABCDEKJ')
        q_A, q_D, q_K, q_J = (self.q('Empty_Axes_' + c) for c in 'ADKJ')
        w = _Writer('stru_tailrotor_mechanics', scale)
        w.scalar('blades_count', self.blades)
        w.open('limb_stationary')
        w.comment('############## STATIONARY LIMB ##############')
        w.open('parameter', 1)
        w.matrix('A_OLA', self.q_O.rotation_difference(q_A).to_matrix())
        w.position('r_AO_O', R @ (A - O))
        w.position('r_BA_LA', q_A.to_matrix().transposed() @ (B - A))
        w.matrix('A_OLD', self.q_O.rotation_difference(q_D).to_matrix())
        w.position('r_DO_O', R @ (D - O))
        w.position('r_CD_LD', q_D.to_matrix().transposed() @ (C - D))
        w.position('r_ED_LD', q_D.to_matrix().transposed() @ (E - D))
        w.matrix('A_OLK', self.q_O.rotation_difference(q_K).to_matrix())
        w.position('r_KO_O', R @ (K - O))
        w.length('l_BA', (B - A).length)
        w.length('l_CB', (C - B).length)
        w.length('l_CD', (C - D).length)
        w.length('l_ED', (E - D).length)
        w.close('parameter', 1)
        w.close('limb_stationary')
        w.comment('##############')
        w.open('limb_rotating')
        for i in range(self.blades):
            G, H, I = p['Empty_G%d' % i], p['Empty_H%d' % i], p['Empty_I%d' % i]
            q_G, q_B = self.q('Empty_Axes_G%d' % i), self.q('Empty_Axes_Blade%d' % i)
            w.comment('############## ROTATING LIMB %d ##############' % i)
            w.open('stru_limb_rotating', 1)
            w.open('parameter', 1)
            w.matrix('A_OLJ', self.q_O.rotation_difference(q_J).to_matrix())
            w.position('r_JO_O', R @ (J - O))
            w.position('r_GiJ_LJ', q_J.to_matrix().transposed() @ (G - J))
            w.matrix('A_OLGi', self.q_O.rotation_difference(q_G).to_matrix())
            w.position('r_GiO_O', R @ (G - O))
            w.position('r_HiO_O', R @ (H - O))
            w.matrix('A_OLBi', self.q_O.rotation_difference(q_B).to_matrix())
            w.position('r_IiO_Bi', q_B.to_matrix().transposed() @ (I - O))
            w.length('l_GiJ', (G - J).length)
            w.length('l_HiGi', (H - G).length)
            w.length('l_HiIi', (H - I).length)
            w.close('parameter', 1)
            w.close('stru_limb_rotating', 1)
        w.close('limb_rotating')
        return w.text()


class _Writer:
    def __init__(self, root, scale=1.0):
        self.root = root
        self.scale = scale
        self.lines = [XML_HEADER % root]

    def open(self, tag, indent=0):
        self.lines.append('%s<%s>\n' % (' ' * indent, tag))

    def close(self, tag, indent=0):
        self.lines.append('%s</%s>\n' % (' ' * indent, tag))

    def comment(self, text):
        self.lines.append('<!-- %s -->\n' % text)

    def scalar(self, tag, v):
        self.lines.append('  <%s>%s</%s>\n' % (tag, v if isinstance(v, int) else repr(float(v)), tag))

    def position(self, tag, v):
        s = self.scale
        self.lines.append('  <%s>\n   <x>%r</x>\n   <y>%r</y>\n   <z>%r</z>\n  </%s>\n' % (tag, s * v[0], s * v[1], s * v[2], tag))

    def length(self, tag, v):
        self.scalar(tag, self.scale * v)

    def matrix(self, tag, m):
        self.lines.append('  <%s>  <!-- row-major order -->\n' % tag)
        for r in range(3):
            for c in range(3):
                self.lines.append('   <float>%r</float>\n' % m[r][c])
        self.lines.append('  </%s>\n' % tag)

    def text(self):
        return ''.join(self.lines) + '</%s>' % self.root


def compute(role):
    """Returns the mechanics object of a role or raises MissingPoint."""
    return MainrotorMechanics() if role == 'mainrotor_mechanics' else TailrotorMechanics()


def frame_deviation(mech):
    """Largest difference between the stored axes empties and the frames computed from the points:
    (max distance in m, max angle in degrees, name of the worst empty)."""
    worst = (0.0, 0.0, None)
    for name, m in mech.frames.items():
        o = hc.obj(mech.name(name))
        if o is None:
            return (float('inf'), float('inf'), mech.name(name))
        d = (o.matrix_world.translation - m.translation).length
        a = math.degrees(o.matrix_world.to_quaternion().rotation_difference(m.to_quaternion()).angle)
        a = min(a, 360 - a)
        if d > worst[0] or a > worst[1]:
            worst = (max(d, worst[0]), max(a, worst[1]), mech.name(name))
    return worst


def update_axes_empties(mech):
    """Writes the computed frames into the *_Empty_Axes_* empties (changes the scene, like the old exporters)."""
    for name, m in mech.frames.items():
        o = hc.obj(mech.name(name))
        if o is not None:
            o.matrix_world = m
    if isinstance(mech, MainrotorMechanics):
        for i in range(3):
            a = hc.obj(mech.name('Empty_A%d' % i))
            if a is not None:
                m = a.matrix_world.copy()
                m.translation = mech.p['Empty_A%d' % i] + mech.O
                a.matrix_world = m
