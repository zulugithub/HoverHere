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

## Writes a complete helicopter pack folder (HELICOPTER_PACK_SPEC.md, chapter 3). The .blend file is never saved.

import datetime
import os
import shutil
import tempfile
import xml.etree.ElementTree as ET

import bpy

from . import hh_gltf, hh_ktx2, hh_manifest, hh_params, hh_scan

AUDIO_EXTENSIONS = ('.wav', '.ogg')
TEXTURE_FORMATS = ('ktx2', 'original')
# first line of the Creative Commons legal code in LICENSE.txt -> licence id in the manifest
LICENSES = {
    'Attribution-NonCommercial 4.0 International': 'CC-BY-NC-4.0',
    'Attribution-NonCommercial-ShareAlike 4.0 International': 'CC-BY-NC-SA-4.0',
}


class Result:
    def __init__(self, scan, folder):
        self.scan = scan
        self.folder = folder
        self.files = []
        self.failed = False
        self.messages = []
        self.glb = None

    def note(self, text):
        self.messages.append(text)

    def fail(self, text):
        self.failed = True
        self.messages.append('ERROR   ' + text)

    def report(self):
        lines = [self.scan.report(), 'PACK %s' % (self.folder or '-')]
        for rel in self.files:
            path = os.path.join(self.folder, rel)
            size = os.path.getsize(path) if os.path.exists(path) else 0
            lines.append('  %10s  %s' % ('{:,}'.format(size), rel))
        if self.glb:
            g = self.glb
            lines.append('GLB: %d nodes, %d meshes, %d materials, %d images, %d skins, %d lights, animations: %s'
                         % (len(g['nodes']), g['meshes'], len(g['materials']), g['images'], g['skins'], g['lights'],
                            ', '.join(g['animations']) or '-'))
        lines += self.messages
        lines.append('EXPORT %s' % ('FAILED' if self.failed else 'OK'))
        return '\n'.join(lines)


def _read_info(path):
    info = {}
    if path and os.path.exists(path):
        root = ET.parse(path).getroot()
        for key in ('name', 'author', 'date', 'version', 'info', 'homepagelink', 'downloadlink'):
            e = root.find(key)
            if e is not None and e.text:
                info[key] = ' '.join(e.text.split())
    return info


def _read_license(repo):
    """Licence id from the first line of LICENSE.txt; None without the file, '' for an unknown text."""
    path = os.path.join(repo, 'LICENSE.txt')
    if not os.path.exists(path):
        return None
    with open(path, encoding='utf-8-sig', errors='replace') as f:
        return LICENSES.get(f.readline().strip(), '')


def _prepare_folder(folder, pack_id):
    """Creates the pack folder. An existing folder is only emptied if it is a previous pack of the same helicopter."""
    if os.path.isdir(folder) and os.listdir(folder):
        if not os.path.exists(os.path.join(folder, pack_id + '_pack.xml')):
            raise RuntimeError('%s is not empty and holds no %s_pack.xml - choose an empty folder' % (folder, pack_id))
        shutil.rmtree(folder)
    os.makedirs(folder, exist_ok=True)


def export_pack(folder=None, textures='ktx2'):
    """textures: 'ktx2' (KTX2 / Basis Universal, needs the KTX-Software tool; PNG/JPEG with a warning without it) or 'original'."""
    if textures not in TEXTURE_FORMATS:
        raise ValueError('textures must be one of %s' % ', '.join(TEXTURE_FORMATS))
    scan = hh_scan.Scan()
    if not scan.id or not scan.repo:
        r = Result(scan, None)
        r.fail('save the .blend file first')
        return r
    folder = os.path.abspath(folder or os.path.join(scan.repo, '004_Pack', scan.id))
    r = Result(scan, folder)
    if scan.issues.has_errors:
        r.fail('the scan found errors - nothing was written')
        return r
    encoder = None
    if textures == 'ktx2':
        tool, reason = hh_ktx2.check_tool()
        if tool:
            encoder = hh_ktx2.Encoder(tool)
        else:
            r.note('WARNING textures stay PNG/JPEG (uncompressed in the game): %s' % reason)
    try:
        _prepare_folder(folder, scan.id)
    except RuntimeError as e:
        r.fail(str(e))
        return r
    try:
        _write_pack(scan, folder, r, encoder)
    except RuntimeError as e:  # KTX2 encoding, an unreadable setup texture
        r.fail(str(e))
    return r


def _write_pack(scan, folder, r, encoder):
    def write(rel, text):
        with open(os.path.join(folder, rel), 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        r.files.append(rel)

    def copy(src, rel):
        os.makedirs(os.path.dirname(os.path.join(folder, rel)) or folder, exist_ok=True)
        shutil.copy2(src, os.path.join(folder, rel))
        r.files.append(rel)

    files = {'model': scan.id + '.glb', 'mechanics': {}, 'parameters': [], 'setup_textures': {}}

    # parameters: geometry overlay, rotor mechanics, hand-made parameter sets
    if scan.rotors:
        files['geometry'] = scan.id + '_geometry_parameter.xml'
        write(files['geometry'], hh_params.geometry_xml(scan))
    for role, mech in scan.mechanics.items():
        rel = '%s_%s.xml' % (scan.id, role)
        write(rel, mech.xml(scan.scale))
        files['mechanics'][role] = rel
    param_dir = os.path.join(scan.repo, '005_Parameter')
    info_file = None
    if os.path.isdir(param_dir):
        names = sorted(os.listdir(param_dir))
        default = scan.id + '_parameter_file.xml'
        sets = [n for n in names if n.startswith(scan.id + '_parameter_file') and n.endswith('.xml')]
        sets.sort(key=lambda n: (n != default, n))
        for n in sets:
            copy(os.path.join(param_dir, n), n)
            files['parameters'].append(n)
        if scan.id + '_information_file.xml' in names:
            info_file = os.path.join(param_dir, scan.id + '_information_file.xml')
        for n in names:
            if n.lower().startswith((scan.id + '_preview_image').lower()):
                copy(os.path.join(param_dir, n), n)
                files['preview'] = n
                break
    if not files['parameters']:
        r.note('WARNING no parameter set %s_parameter_file*.xml in 005_Parameter - the pack uses the defaults only' % scan.id)
    info = _read_info(info_file)
    if not info:
        r.note('WARNING no %s_information_file.xml in 005_Parameter - name/author/version are empty' % scan.id)
    license_id = _read_license(scan.repo)
    if license_id == '':
        r.note('WARNING LICENSE.txt is not one of %s - the manifest has no licence' % ', '.join(sorted(LICENSES.values())))
    info['license'] = license_id or ''

    # audio, licence
    audio_dir = os.path.join(scan.repo, '003_Audio')
    if os.path.isdir(audio_dir):
        for n in sorted(os.listdir(audio_dir)):
            if n.lower().endswith(AUDIO_EXTENSIONS) and n.startswith(scan.id + '_'):
                copy(os.path.join(audio_dir, n), 'audio/' + n)
    for n in ('LICENSE.txt', 'CREDITS.md'):
        if os.path.exists(os.path.join(scan.repo, n)):
            copy(os.path.join(scan.repo, n), n)

    # model
    glb_path = os.path.join(folder, files['model'])
    unknown = hh_gltf.export_glb(scan, glb_path)
    if unknown:
        r.note('INFO    glTF options unknown to this Blender (ignored): %s' % ', '.join(unknown))
    for anim, count in hh_gltf.dedupe_animation_channels(glb_path).items():
        r.note('INFO    animation %s: %d duplicate channel(s) removed (action stashed twice in the NLA)' % (anim, count))
    if encoder:
        r.messages += hh_ktx2.convert_glb(glb_path, encoder)
    r.files.append(files['model'])
    r.glb = hh_gltf.summary(hh_gltf.read_glb_json(glb_path))

    # setup textures; as KTX2 the colour maps keep their alpha only for a slot with a transparent canopy material (like the GLB images);
    # roughness and metallic maps of a slot become one texture, packed like glTF's metallicRoughnessTexture
    alpha_slots = set()
    if encoder:
        modes = {m.get('name'): m.get('alphaMode', 'OPAQUE') for m in hh_gltf.read_glb_json(glb_path).get('materials', [])}
        alpha_slots = {slot for slot, names in scan.canopy_materials.items() if any(modes.get(n, 'OPAQUE') != 'OPAQUE' for n in names)}

    def setup_texture(nnn, slot, map_kind, src, fname):
        if encoder:
            rel = 'setups/%s/%s.ktx2' % (nnn, os.path.splitext(fname)[0])
            os.makedirs(os.path.dirname(os.path.join(folder, rel)), exist_ok=True)
            if map_kind == 'color':
                transfer, channels = 'srgb', None if slot in alpha_slots else 3
            else:
                transfer, channels = 'linear', 1 if map_kind == 'ao' else 3
            encoder.encode_file(src, os.path.join(folder, rel), transfer, channels)
            r.files.append(rel)
        else:
            rel = 'setups/%s/%s' % (nnn, fname)
            copy(src, rel)
        files['setup_textures'].setdefault(nnn, []).append((slot, map_kind, rel))

    for nnn, found in scan.setup_textures.items():
        packed = {}  # slot -> {'roughness': file, 'metallic': file}
        for slot, map_kind, fname in found:
            if map_kind in ('roughness', 'metallic'):
                packed.setdefault(slot, {})[map_kind] = os.path.join(scan.blend_dir, fname)
            else:
                setup_texture(nnn, slot, map_kind, os.path.join(scan.blend_dir, fname), fname)
        for slot, maps in sorted(packed.items()):
            fname = '%s_Canopy_RoughnessMetallic_%s_%s.png' % (scan.id, nnn, slot)
            with tempfile.TemporaryDirectory() as tmp:
                src = os.path.join(tmp, fname)
                write_roughness_metallic(maps.get('roughness'), maps.get('metallic'), src)
                setup_texture(nnn, slot, 'roughness_metallic', src, fname)
    if encoder:
        r.messages += encoder.lines
        r.note('KTX2    %d file(s) encoded in %.0f s: %s -> %s bytes' % (
            len(encoder.lines), encoder.seconds, '{:,}'.format(encoder.bytes_in), '{:,}'.format(encoder.bytes_out)))

    # manifest and cross-check with the GLB
    generator = 'HoverHere pack exporter %s, Blender %s, %s, textures %s' % (
        '.'.join(str(v) for v in _addon_version()), bpy.app.version_string, datetime.date.today().isoformat(),
        'KTX2' if encoder else 'PNG/JPEG')
    write(scan.id + '_pack.xml', hh_manifest.manifest_xml(scan, files, info, generator))
    nodes = set(r.glb['nodes'])
    missing = sorted(hh_manifest.referenced_nodes(scan) - nodes)
    if missing:
        r.fail('manifest refers to nodes that are not in the GLB: %s' % ', '.join(missing))
    animations = set(r.glb['animations'])
    clips = {c['action'] for ch in scan.channels for c in ch.clips}
    if clips - animations:
        r.fail('clips missing in the GLB: %s' % ', '.join(sorted(clips - animations)))
    if animations - clips:
        r.note('INFO    animations in the GLB that no channel uses: %s' % ', '.join(sorted(animations - clips)))


def write_roughness_metallic(roughness, metallic, dst):
    """Writes the roughness and the metallic map (files, either may be None) as one linear RGB PNG the way Blender's glTF exporter packs
    metallicRoughnessTexture: G = roughness, B = metallic, each taken from the red channel of its map; R and a missing map are white,
    so the material's factor applies (the GLB keeps the factor of a constant socket). A smaller map is scaled to the larger size."""
    import numpy as np
    images = []
    try:
        maps = []  # (channel, image)
        for channel, path in ((1, roughness), (2, metallic)):
            if path:
                image = bpy.data.images.load(path, check_existing=False)
                images.append(image)
                image.colorspace_settings.name = 'Non-Color'
                maps.append((channel, image))
        width = max(image.size[0] for _, image in maps)
        height = max(image.size[1] for _, image in maps)
        pixels = np.ones((width * height, 4), np.float32)
        buffer = np.empty(width * height * 4, np.float32)
        for channel, image in maps:
            if tuple(image.size) != (width, height):
                image.scale(width, height)
            image.pixels.foreach_get(buffer)
            pixels[:, channel] = buffer[0::4]
        del buffer
        out = bpy.data.images.new(os.path.basename(dst), width, height, alpha=False)
        images.append(out)
        out.colorspace_settings.name = 'Non-Color'
        out.pixels.foreach_set(pixels.ravel())
        out.filepath_raw = dst
        out.file_format = 'PNG'
        out.save()
    finally:
        for image in images:
            bpy.data.images.remove(image)


def _addon_version():
    from . import bl_info
    return bl_info['version']
