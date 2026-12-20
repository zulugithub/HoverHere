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

## KTX2 / Basis Universal textures (HELICOPTER_PACK_SPEC.md, chapter 8). The images of the exported GLB and the setup textures are
## encoded with the command line tool `ktx` of KTX-Software (4.3 or newer): UASTC with Zstandard supercompression and a full mip chain,
## colour maps in sRGB, data maps linear, sizes rounded to a multiple of 4 (glTF extension KHR_texture_basisu, required by the GLB).
## Identical images used the same way are stored once. The game transcodes the textures to BC7 at load time (HelicopterPackTextures.cs;
## the default of KTX for Unity would be BC1/DXT1 for RGB, which is too coarse for 4096 px maps). UASTC quality 3 without RDO: RDO saves
## ~1% size but costs quality, and the quality levels above 3 are slow for no visible gain.
## Does not use bpy: the module also runs outside Blender.

import copy
import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
import tempfile
import time

TOOL_ENV = 'HH_KTX'
TOOL_LOCATIONS = (r'C:\Program Files\KTX-Software\bin\ktx.exe', '/usr/local/bin/ktx', '/opt/homebrew/bin/ktx')
MIN_VERSION = (4, 3)
EXTENSION = 'KHR_texture_basisu'

# material texture slots with colour data (sRGB); every other slot holds linear data
COLOR_SLOTS = {'baseColorTexture', 'emissiveTexture', 'diffuseTexture', 'specularGlossinessTexture', 'specularColorTexture',
               'sheenColorTexture'}
UASTC = ['--encode', 'uastc', '--uastc-quality', '3', '--zstd', '18', '--generate-mipmap']


def find_tool():
    """The ktx executable: environment variable HH_KTX (the executable or its folder), PATH, the default install folders. None if missing."""
    exe = 'ktx.exe' if os.name == 'nt' else 'ktx'
    candidates = []
    env = os.environ.get(TOOL_ENV, '').strip('" ')
    if env:
        candidates.append(os.path.join(env, exe) if os.path.isdir(env) else env)
    candidates.append(shutil.which('ktx'))
    candidates += TOOL_LOCATIONS
    for c in candidates:
        if c and os.path.isfile(c):
            return c
    return None


def tool_version(tool):
    out = subprocess.run([tool, '--version'], capture_output=True, text=True, timeout=60)
    m = re.search(r'v?(\d+)\.(\d+)', out.stdout + out.stderr)
    return (int(m.group(1)), int(m.group(2))) if m else None


def check_tool():
    """(tool, None) or (None, reason)."""
    tool = find_tool()
    if tool is None:
        return None, ('the KTX-Software tool "ktx" was not found (PATH, %s or environment variable %s)'
                      % (TOOL_LOCATIONS[0] if os.name == 'nt' else TOOL_LOCATIONS[1], TOOL_ENV))
    version = tool_version(tool)
    if version is None or version < MIN_VERSION:
        return None, '%s is version %s, %d.%d or newer is needed' % (tool, '.'.join(map(str, version or ())) or '?', *MIN_VERSION)
    return tool, None


def image_info(data):
    """(width, height, channels, bits per channel) of PNG or JPEG data."""
    if data[:8] == b'\x89PNG\r\n\x1a\n':
        width, height, bits, color_type = struct.unpack('>IIBB', data[16:26])
        channels = {0: 1, 2: 3, 3: 3, 4: 2, 6: 4}[color_type]
        pos = 8
        while color_type == 3 and pos + 8 <= len(data):
            length, kind = struct.unpack('>I4s', data[pos:pos + 8])
            if kind == b'tRNS':
                channels = 4
            if kind in (b'tRNS', b'IDAT'):
                break
            pos += 12 + length
        return width, height, channels, bits
    if data[:2] == b'\xff\xd8':
        pos = 2
        while pos + 4 <= len(data):
            marker, length = data[pos + 1], struct.unpack('>H', data[pos + 2:pos + 4])[0]
            if 0xC0 <= marker <= 0xCF and marker not in (0xC4, 0xC8, 0xCC):
                bits, height, width, channels = struct.unpack('>BHHB', data[pos + 4:pos + 10])
                return width, height, channels, bits
            pos += 2 + length
    raise ValueError('neither PNG nor JPEG')


def _multiple_of_4(n):
    return max(4, (n + 2) // 4 * 4)


def _format(transfer, channels):
    if channels == 1:
        return 'R8_UNORM'
    suffix = '_SRGB' if transfer == 'srgb' else '_UNORM'
    return ('R8G8B8A8' if channels == 4 else 'R8G8B8') + suffix


class Encoder:
    """Runs `ktx create` and `ktx validate`; collects one report line per file."""

    def __init__(self, tool):
        self.tool = tool
        self.lines = []
        self.seconds = 0.0
        self.bytes_in = 0
        self.bytes_out = 0

    def encode(self, data, name, transfer, channels):
        """KTX2 bytes of PNG/JPEG data. transfer: 'srgb' or 'linear'; channels: 1 (red), 3 (RGB) or 4 (RGBA) of the texture as used."""
        try:
            width, height, _, bits = image_info(data)
        except (ValueError, KeyError, struct.error) as e:
            raise RuntimeError('%s: only PNG and JPEG images can be encoded as KTX2 (%s)' % (name, e))
        w4, h4 = _multiple_of_4(width), _multiple_of_4(height)
        tmp = tempfile.mkdtemp(prefix='hh_ktx2_')
        try:
            src = os.path.join(tmp, 'in.jpg' if data[:2] == b'\xff\xd8' else 'in.png')
            dst = os.path.join(tmp, 'out.ktx2')
            with open(src, 'wb') as f:
                f.write(data)
            args = [self.tool, 'create', '--format', _format(transfer, channels), '--assign-tf', transfer,
                    '--assign-primaries', 'bt709' if transfer == 'srgb' else 'none'] + UASTC
            if (w4, h4) != (width, height):
                args += ['--width', str(w4), '--height', str(h4)]
            start = time.perf_counter()
            run = subprocess.run(args + [src, dst], capture_output=True, text=True)
            if run.returncode != 0:
                raise RuntimeError('ktx create failed for %s: %s' % (name, (run.stderr or run.stdout).strip()))
            check = subprocess.run([self.tool, 'validate', '--gltf-basisu', dst], capture_output=True, text=True)
            if check.returncode != 0:
                raise RuntimeError('ktx validate failed for %s: %s' % (name, (check.stdout or check.stderr).strip()))
            seconds = time.perf_counter() - start
            with open(dst, 'rb') as f:
                out = f.read()
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
        self.seconds += seconds
        self.bytes_in += len(data)
        self.bytes_out += len(out)
        self.lines.append('  %-44s %5dx%-5d%s %-6s %s %9s -> %9s  %5.1f s%s' % (
            name[:44], width, height, (' -> %dx%d' % (w4, h4)) if (w4, h4) != (width, height) else '', transfer,
            {1: 'R   ', 3: 'RGB ', 4: 'RGBA'}[channels], '{:,}'.format(len(data)), '{:,}'.format(len(out)), seconds,
            ', 16 bit stored as 8 bit' if bits > 8 else ''))
        return out

    def encode_file(self, src, dst, transfer, channels=None):
        """Encodes an image file; channels None: RGBA if the file has alpha, else RGB."""
        with open(src, 'rb') as f:
            data = f.read()
        if channels is None:
            channels = 4 if image_info(data)[2] in (2, 4) else 3
        out = self.encode(data, os.path.basename(src), transfer, channels)
        with open(dst, 'wb') as f:
            f.write(out)


# ----------------------------------------------------------------------------------------------------------------------------------
# GLB
# ----------------------------------------------------------------------------------------------------------------------------------
def read_glb(path):
    with open(path, 'rb') as f:
        data = f.read()
    magic, version, length = struct.unpack_from('<4sII', data, 0)
    if magic != b'glTF' or version != 2:
        raise ValueError('%s is no glTF 2.0 binary' % path)
    doc, binary, pos = None, b'', 12
    while pos < length:
        chunk_length, chunk_type = struct.unpack_from('<I4s', data, pos)
        chunk = data[pos + 8:pos + 8 + chunk_length]
        if chunk_type == b'JSON':
            doc = json.loads(chunk.decode('utf-8'))
        elif chunk_type == b'BIN\x00':
            binary = chunk
        pos += 8 + chunk_length
    return doc, binary


def write_glb(path, doc, binary):
    text = json.dumps(doc, separators=(',', ':')).encode('utf-8')
    text += b' ' * (-len(text) % 4)
    binary = bytes(binary) + b'\x00' * (-len(binary) % 4)
    total = 12 + 8 + len(text) + (8 + len(binary) if binary else 0)
    with open(path, 'wb') as f:
        f.write(struct.pack('<4sII', b'glTF', 2, total))
        f.write(struct.pack('<I4s', len(text), b'JSON'))
        f.write(text)
        if binary:
            f.write(struct.pack('<I4s', len(binary), b'BIN\x00'))
            f.write(binary)


def _texture_infos(doc):
    """(texture info dict, slot name, material) of every material texture, extensions included."""
    found = []

    def walk(node, slot, material):
        if isinstance(node, dict):
            if isinstance(node.get('index'), int) and slot and slot.endswith('Texture'):
                found.append((node, slot, material))
            for key, value in node.items():
                walk(value, key, material)
        elif isinstance(node, list):
            for value in node:
                walk(value, slot, material)

    for material in doc.get('materials', []):
        walk(material, None, material)
    return found


def _usage(slot, material, has_alpha):
    """(transfer, channels) of a texture slot (texture types of KHR_texture_basisu)."""
    if slot in COLOR_SLOTS:
        alpha = slot == 'baseColorTexture' and has_alpha and material.get('alphaMode', 'OPAQUE') != 'OPAQUE'
        return 'srgb', 4 if alpha else 3
    return 'linear', 1 if slot == 'occlusionTexture' else 3


def _remap_buffer_views(node, mapping):
    if isinstance(node, dict):
        for key, value in node.items():
            if key == 'bufferView' and isinstance(value, int):
                node[key] = mapping[value]
            else:
                _remap_buffer_views(value, mapping)
    elif isinstance(node, list):
        for value in node:
            _remap_buffer_views(value, mapping)


def convert_glb(path, encoder):
    """Replaces the PNG/JPEG images of a GLB by KTX2 images (KHR_texture_basisu, required). Returns report lines."""
    doc, binary = read_glb(path)
    images, textures = doc.get('images', []), doc.get('textures', [])
    if not images:
        return ['KTX2    no images in the GLB']
    if len(doc.get('buffers', [])) != 1 or any(v.get('buffer', 0) != 0 for v in doc.get('bufferViews', [])):
        raise RuntimeError('%s: only one buffer is supported' % path)
    if any('bufferView' not in image for image in images):
        raise RuntimeError('%s: only images embedded in the GLB are supported' % path)

    def image_data(index):
        view = doc['bufferViews'][images[index]['bufferView']]
        start = view.get('byteOffset', 0)
        return binary[start:start + view['byteLength']]

    def has_alpha(index):
        try:
            return image_info(image_data(index))[2] in (2, 4)
        except (ValueError, KeyError, struct.error) as e:
            raise RuntimeError('image %s: only PNG and JPEG images can be encoded as KTX2 (%s)' % (images[index].get('name', index), e))

    # 1. every material texture gets the transfer of its use; a texture used as colour and as data is split into two textures
    uses = {}  # texture index -> {transfer: channels}
    refs = []
    for info, slot, material in _texture_infos(doc):
        texture = textures[info['index']]
        if 'source' not in texture:
            continue
        transfer, channels = _usage(slot, material, has_alpha(texture['source']))
        per_texture = uses.setdefault(info['index'], {})
        per_texture[transfer] = max(per_texture.get(transfer, 0), channels)
        refs.append((info, transfer))
    split = {}
    for index, per_texture in list(uses.items()):
        for transfer in sorted(per_texture)[1:]:
            textures.append(copy.deepcopy(textures[index]))
            split[(index, transfer)] = len(textures) - 1
            uses[len(textures) - 1] = {transfer: per_texture.pop(transfer)}
    for info, transfer in refs:
        info['index'] = split.get((info['index'], transfer), info['index'])

    # 2. one KTX2 image per image content and transfer (Blender writes an image once per image datablock, copies included)
    groups = {}  # (content hash, transfer) -> {'source', 'transfer', 'channels', 'textures'}
    for index, texture in enumerate(textures):
        if 'source' not in texture:
            continue
        if index in uses:
            transfer, channels = next(iter(uses[index].items()))
        else:  # not used by a material
            transfer, channels = 'srgb', 4 if has_alpha(texture['source']) else 3
        key = (hashlib.sha1(image_data(texture['source'])).hexdigest(), transfer)
        group = groups.setdefault(key, {'source': texture['source'], 'transfer': transfer, 'channels': 0, 'textures': []})
        group['channels'] = max(group['channels'], channels)
        group['textures'].append(index)
    converted = {textures[t]['source'] for group in groups.values() for t in group['textures']}

    # 3. new binary: the buffer views still referenced (accessors, images without a texture), then the KTX2 images
    kept = [i for i in range(len(images)) if i not in converted]
    doc['images'] = [images[i] for i in kept]
    used_views = set()

    def collect(node):
        if isinstance(node, dict):
            for key, value in node.items():
                if key == 'bufferView' and isinstance(value, int):
                    used_views.add(value)
                else:
                    collect(value)
        elif isinstance(node, list):
            for value in node:
                collect(value)

    collect(doc)
    new_binary, new_views, mapping = bytearray(), [], {}
    for old in sorted(used_views):
        view = dict(doc['bufferViews'][old])
        start = view.get('byteOffset', 0)
        new_binary += b'\x00' * (-len(new_binary) % 4)
        view['byteOffset'] = len(new_binary)
        new_binary += binary[start:start + view['byteLength']]
        mapping[old] = len(new_views)
        new_views.append(view)
    _remap_buffer_views(doc, mapping)

    names = {}
    for group in groups.values():
        source = images[group['source']]
        name = source.get('name') or 'image_%d' % group['source']
        if names.setdefault(name, group['transfer']) != group['transfer']:
            name += '_' + group['transfer']
        data = encoder.encode(image_data(group['source']), name, group['transfer'], group['channels'])
        new_binary += b'\x00' * (-len(new_binary) % 4)
        new_views.append({'buffer': 0, 'byteOffset': len(new_binary), 'byteLength': len(data)})
        new_binary += data
        doc['images'].append({'name': name, 'mimeType': 'image/ktx2', 'bufferView': len(new_views) - 1})
        for t in group['textures']:
            del textures[t]['source']
            textures[t].setdefault('extensions', {})[EXTENSION] = {'source': len(doc['images']) - 1}
    doc['bufferViews'] = new_views
    doc['buffers'][0]['byteLength'] = len(new_binary)
    for name in ('extensionsUsed', 'extensionsRequired'):
        listed = doc.setdefault(name, [])
        if EXTENSION not in listed:
            listed.append(EXTENSION)
    write_glb(path, doc, new_binary)

    contents = {key[0] for key in groups}
    both = len(groups) - len(contents)
    return ['KTX2    GLB: %d image(s) -> %d KTX2 image(s)%s%s' % (
        len(converted), len(groups),
        ', %d identical cop(ies) stored once' % (len(converted) - len(contents)) if len(converted) > len(contents) else '',
        ', %d image(s) used as colour and as data stored for both' % both if both else '')]