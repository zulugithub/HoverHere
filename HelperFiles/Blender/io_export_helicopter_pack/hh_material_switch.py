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

## Switch all materials of a .blend file between their procedural and their baked look.
##
## Naming convention (HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md, chapter 5.7):
##   A material that has both looks contains two shader nodes whose node name or label is
##     HH_Procedural  - any shader node (e.g. a Principled BSDF or a Mix Shader)
##     HH_Baked       - a Principled BSDF with the baked image textures
##   The script connects one of them to the Surface input of the active Material Output.
##   Materials without these nodes are not touched.
##
## Usage:
##   Text Editor:  set MODE below and run the script.
##   Headless:     blender -b file.blend -P hh_material_switch.py -- baked|procedural|toggle|report [--save]
##   Exporter:     with baked_for_export(): <glTF export>   (restores the previous connections afterwards)
##
## 2026.12.19 V1.00 Zulu

import sys
from contextlib import contextmanager

import bpy

MODE = "toggle"  # used when run from the Text Editor: "baked", "procedural", "toggle" or "report"

PROCEDURAL = "HH_Procedural"
BAKED = "HH_Baked"
CONNECTED = ('procedural', 'baked', 'other')


def _base_name(name):
    # Blender appends ".001" etc. to duplicated node names
    head, dot, tail = name.rpartition(".")
    return head if dot and tail.isdigit() else name


def _tagged(node, tag):
    return _base_name(node.name) == tag or node.label == tag


def _shader_output(node):
    return next((s for s in node.outputs if s.type == 'SHADER'), None)


def _active_output(tree):
    outputs = [n for n in tree.nodes if n.type == 'OUTPUT_MATERIAL']
    return next((n for n in outputs if n.is_active_output), outputs[0] if outputs else None)


def _local(materials):
    return [m for m in (bpy.data.materials if materials is None else materials) if m.library is None]


def inspect_material(mat):
    """Returns (status, procedural_node, baked_node, output_node).

    status: 'none' (convention not used), 'procedural', 'baked', 'other' (another node feeds the output),
            or an error text for an incomplete or invalid setup.
    """
    if not mat.use_nodes or mat.node_tree is None:
        return 'none', None, None, None
    tree = mat.node_tree
    procedural = [n for n in tree.nodes if _tagged(n, PROCEDURAL)]
    baked = [n for n in tree.nodes if _tagged(n, BAKED)]
    if not procedural and not baked:
        return 'none', None, None, None
    if len(procedural) != 1 or len(baked) != 1:
        return ("needs exactly one %s and one %s node (found %d and %d)"
                % (PROCEDURAL, BAKED, len(procedural), len(baked))), None, None, None
    p, b = procedural[0], baked[0]
    if b.type != 'BSDF_PRINCIPLED':
        return "%s must be a Principled BSDF (is %s)" % (BAKED, b.type), p, b, None
    if _shader_output(p) is None:
        return "%s has no shader output" % PROCEDURAL, p, b, None
    out = _active_output(tree)
    if out is None:
        return "no Material Output node", p, b, None
    links = out.inputs['Surface'].links
    source = links[0].from_node if links else None
    status = 'procedural' if source == p else 'baked' if source == b else 'other'
    return status, p, b, out


def switch_material(mat, look):
    """Connects the HH_Procedural or HH_Baked node of one material to its Material Output."""
    status, p, b, out = inspect_material(mat)
    if status not in CONNECTED:
        return status
    if status == look:
        return 'unchanged'
    node = p if look == 'procedural' else b
    mat.node_tree.links.new(_shader_output(node), out.inputs['Surface'])
    return 'switched'


def report(materials=None):
    """Status of every local material that uses the convention: {material name: status}."""
    result = {}
    for mat in _local(materials):
        status = inspect_material(mat)[0]
        if status != 'none':
            result[mat.name] = status
    return result


def switch_all(look, materials=None):
    """Switches all local materials to look ('procedural' or 'baked'). Returns {material name: result}."""
    if look not in ('procedural', 'baked'):
        raise ValueError("look must be 'procedural' or 'baked', not %r" % look)
    result = {}
    for mat in _local(materials):
        r = switch_material(mat, look)
        if r != 'none':
            result[mat.name] = r
    return result


def toggle_all(materials=None):
    """Switches to 'baked' if any material shows its procedural look, otherwise to 'procedural'."""
    look = 'baked' if 'procedural' in report(materials).values() else 'procedural'
    return look, switch_all(look, materials)


def save_connections(materials=None):
    """Remembers which socket feeds the Material Output of every material that uses the convention."""
    state = {}
    for mat in _local(materials):
        status, p, b, out = inspect_material(mat)
        if status in CONNECTED:
            links = out.inputs['Surface'].links
            source = (links[0].from_node.name, links[0].from_socket.identifier) if links else None
            state[mat.name] = (out.name, source)
    return state


def restore_connections(state):
    for mat_name, (out_name, source) in state.items():
        mat = bpy.data.materials.get(mat_name)
        if mat is None or mat.node_tree is None:
            continue
        tree = mat.node_tree
        out = tree.nodes.get(out_name)
        if out is None:
            continue
        surface = out.inputs['Surface']
        for link in list(surface.links):
            tree.links.remove(link)
        if source is not None:
            node = tree.nodes.get(source[0])
            socket = next((s for s in node.outputs if s.identifier == source[1]), None) if node else None
            if socket is not None:
                tree.links.new(socket, surface)


@contextmanager
def baked_for_export(materials=None):
    """Shows the baked look while the block runs (e.g. the glTF export) and restores the previous connections."""
    state = save_connections(materials)
    try:
        yield switch_all('baked', materials)
    finally:
        restore_connections(state)


def _print_result(title, result):
    print("[HH material switch] %s: %d material(s)" % (title, len(result)))
    for name, r in sorted(result.items()):
        print("    %-40s %s" % (name, r))


def main(argv):
    args = argv[argv.index("--") + 1:] if "--" in argv else []
    modes = [a for a in args if not a.startswith("--")]
    mode = modes[0] if modes else MODE
    if mode == 'report':
        _print_result("report", report())
    elif mode == 'toggle':
        look, result = toggle_all()
        _print_result("switched to " + look, result)
    elif mode in ('baked', 'procedural'):
        _print_result("switched to " + mode, switch_all(mode))
    else:
        raise SystemExit("unknown mode %r (baked, procedural, toggle, report)" % mode)
    if "--save" in args and bpy.data.filepath:
        bpy.ops.wm.save_mainfile()


if __name__ == "__main__":
    main(sys.argv)
