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

## Pack manifest <id>_pack.xml (HELICOPTER_PACK_SPEC.md, chapter 6): which glTF nodes are what, setups, animation channels.

import xml.etree.ElementTree as ET

FORMAT_VERSION = '1'


def _sub(parent, tag, text=None, **attrs):
    e = ET.SubElement(parent, tag, {k: str(v) for k, v in attrs.items() if v is not None and v != ''})
    if text is not None:
        e.text = str(text)
    return e


def _number(value):
    return None if value is None else '%g' % value


def _property(value):
    """Custom property as attribute text: arrays (colours, vectors) as numbers separated by spaces."""
    if isinstance(value, (str, int, float)):
        return value
    try:
        return ' '.join('%g' % float(v) for v in value)
    except (TypeError, ValueError):
        return str(value)


def manifest_xml(scan, files, info, generator):
    """files: dict with model, geometry, mechanics {role: file}, parameters [files], preview, setup_textures {nnn: [(slot, map, path)]}."""
    root = ET.Element('stru_helicopter_pack', {'format_version': FORMAT_VERSION})
    _sub(root, 'id', scan.id)
    for key in ('name', 'author', 'version', 'date', 'info'):
        _sub(root, key, info.get(key, ''))
    for key in ('homepagelink', 'downloadlink'):  # optional, only if the information file has them
        if info.get(key) and info[key] != '-':
            _sub(root, key, info[key])
    _sub(root, 'license', info.get('license', ''))
    _sub(root, 'generator', generator)
    _sub(root, 'source', scan.id + '.blend')
    _sub(root, 'scale', repr(scan.scale))
    _sub(root, 'parameter_schema_version', info.get('parameter_schema_version', '1'))
    _sub(root, 'model', files['model'])
    if files.get('preview'):
        _sub(root, 'preview', files['preview'])
    params = _sub(root, 'parameter_files')
    for i, f in enumerate(files.get('parameters', [])):
        _sub(params, 'file', f, default='true' if i == 0 else None)
    if files.get('geometry'):
        _sub(root, 'geometry_parameter', files['geometry'])

    groups = _sub(root, 'groups')
    for g in scan.groups:
        ge = _sub(groups, 'group', role=g.role, collection='+'.join(g.collections), origin=g.origin,
                  mechanics=files.get('mechanics', {}).get(g.role))
        for r in g.roots:
            _sub(ge, 'root', r)
        for sub, names in g.subgroups.items():
            for n in names:
                _sub(ge, sub, n)

    canopy = _sub(root, 'canopy_materials')
    for slot, names in sorted(scan.canopy_materials.items()):
        for n in names:
            _sub(canopy, 'material', n, slot=slot)

    setups = _sub(root, 'setups')
    for nnn in sorted(scan.setups):
        g = scan.setups[nnn]
        se = _sub(setups, 'setup', id=nnn, collection=g.collections[0])
        for r in g.roots:
            _sub(se, 'root', r)
        for ch in scan.channels:
            if nnn in ch.setups or not ch.setups:
                _sub(se, 'channel', ch.id)
        for slot, map_kind, path in files.get('setup_textures', {}).get(nnn, []):
            _sub(se, 'texture', path, slot=slot, map=map_kind)

    channels = _sub(root, 'channels')
    for ch in scan.channels:
        ce = _sub(channels, 'channel', id=ch.id, role=ch.role, setups=' '.join(ch.setups) or 'all',
                  mirror_of=ch.mirror_of.id if ch.mirror_of else None,
                  mirror_plane='blender_xz' if ch.mirror_of else None,
                  collections='+'.join(ch.collections) or None)
        if ch.mirror_of:
            continue
        for r in ch.roots:
            _sub(ce, 'root', r)
        for n, part_setups in ch.parts.items():
            _sub(ce, 'part', n, setups=' '.join(part_setups))
        for c in ch.clips:
            _sub(ce, 'clip', animation=c['action'], kind=c['kind'], input=c['input'], mode=c['mode'],
                 layer=c['layer'], blend=c['blend'],
                 speed=_number(c.get('speed')), speed_reverse=_number(c.get('speed_reverse')))

    anchors = _sub(root, 'anchors')
    for name, props in scan.anchors:
        _sub(anchors, 'anchor', node=name, **{k: _property(v) for k, v in props.items()})
    lights = _sub(root, 'lights')
    for name, light_type, kind in scan.lights:
        _sub(lights, 'light', node=name, type=light_type, role=kind)

    ET.indent(root, space='  ')
    return '<?xml version="1.0"?>\n' + ET.tostring(root, encoding='unicode') + '\n'


def referenced_nodes(scan):
    """Every glTF node name the manifest refers to."""
    names = set()
    for g in scan.groups:
        names.update(g.roots)
        if g.origin:
            names.add(g.origin)
        for sub in g.subgroups.values():
            names.update(sub)
    for g in scan.setups.values():
        names.update(g.roots)
    for ch in scan.channels:
        if not ch.mirror_of:
            names.update(ch.roots)
            names.update(ch.parts)
    names.update(n for n, _ in scan.anchors)
    names.update(n for n, _, _ in scan.lights)
    return names
