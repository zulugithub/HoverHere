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

## The game side of the exporter: finds the game repository, copies an exported pack into the game
## (HELICOPTER_PACK_SPEC.md chapter 3: built-in packs in StreamingAssets, downloaded packs in the game data folder) and
## tells which copy the game will use (HelicopterPackLocator.cs: the downloaded pack, unless the built-in one has a newer
## manifest version).

import os
import re
import shutil
import sys
import time
import xml.etree.ElementTree as ET

ADDON_DIR = os.path.dirname(os.path.abspath(__file__))
ADDON_MODULE = os.path.basename(ADDON_DIR)
GAME_MARKER = os.path.join('HoverHere', 'ProjectSettings', 'ProjectVersion.txt')
STREAMING_HELICOPTERS = os.path.join('HoverHere', 'Assets', 'StreamingAssets', 'Helicopters')
ADDON_IN_GAME = os.path.join('HelperFiles', 'Blender', ADDON_MODULE)
TARGETS = ('STREAMING', 'APPDATA')

_cache = {}


def _cached(key, seconds, compute):
    """The panel is redrawn often: keep file system lookups for a few seconds."""
    now = time.monotonic()
    hit = _cache.get(key)
    if hit and now - hit[0] < seconds:
        return hit[1]
    value = compute()
    _cache[key] = (now, value)
    return value


def is_game_folder(path):
    return bool(path) and os.path.isfile(os.path.join(path, GAME_MARKER))


def game_candidates(preferred='', repo=None):
    """Game repositories, the preferred first: the add-on preference, the repository this add-on runs from, then the
    folders next to HoverHere-data (<root>/HoverHere-data/HoverHere-Heli-<id> -> <root>/*)."""
    def compute():
        paths = []
        if preferred:
            paths.append(preferred)
        paths.append(os.path.join(ADDON_DIR, '..', '..', '..'))
        if repo:
            root = os.path.dirname(os.path.dirname(os.path.abspath(repo)))
            try:
                paths += [os.path.join(root, n) for n in sorted(os.listdir(root))]
            except OSError:
                pass
        found, seen = [], set()
        for p in paths:
            p = os.path.abspath(p)
            key = os.path.normcase(p)
            if key not in seen and is_game_folder(p):
                seen.add(key)
                found.append(p)
        return found
    return _cached(('games', preferred, repo), 5.0, compute)


def find_game_folder(preferred='', repo=None):
    found = game_candidates(preferred, repo)
    return found[0] if found else None


def persistent_data_path(game=None):
    """Application.persistentDataPath of the game (company and product name from ProjectSettings.asset)."""
    company, product = 'HoverHere', 'HoverHere'
    if game:
        try:
            with open(os.path.join(game, 'HoverHere', 'ProjectSettings', 'ProjectSettings.asset'), encoding='utf-8') as f:
                text = f.read()
            m = re.search(r'^\s*companyName:\s*(.+?)\s*$', text, re.M)
            company = m.group(1) if m else company
            m = re.search(r'^\s*productName:\s*(.+?)\s*$', text, re.M)
            product = m.group(1) if m else product
        except OSError:
            pass
    if sys.platform == 'win32':
        return os.path.join(os.path.expanduser('~'), 'AppData', 'LocalLow', company, product)
    if sys.platform == 'darwin':
        return os.path.join(os.path.expanduser('~'), 'Library', 'Application Support', company, product)
    return os.path.join(os.path.expanduser('~'), '.config', 'unity3d', company, product)


def target_root(target, game):
    """Folder that receives <id>/ for a copy target, None if the game repository is needed but unknown."""
    if target == 'STREAMING':
        return os.path.join(game, STREAMING_HELICOPTERS) if game else None
    return os.path.join(persistent_data_path(game), 'Helicopters')


def manifest_version(pack_folder, pack_id):
    """<version> of the pack manifest, None without a readable manifest."""
    try:
        e = ET.parse(os.path.join(pack_folder, pack_id + '_pack.xml')).getroot().find('version')
        return (e.text or '').strip() if e is not None else ''
    except (OSError, ET.ParseError):
        return None


def compare_versions(a, b):
    """Like HelicopterPackCatalog.Compare_Versions: -1, 0 or 1."""
    def parts(v):
        v = (v or '').strip()
        if v[:1] in ('v', 'V'):
            v = v[1:]
        return re.split(r'[.\-_ ]', v) if v else []
    pa, pb = parts(a), parts(b)
    for i in range(max(len(pa), len(pb))):
        x = pa[i] if i < len(pa) else '0'
        y = pb[i] if i < len(pb) else '0'
        if x.isdigit() and y.isdigit():
            r = (int(x) > int(y)) - (int(x) < int(y))
        else:
            r = (x > y) - (x < y)
        if r:
            return r
    return 0


def _mirror(src, dst):
    """Makes dst a copy of src; Unity's .meta files in dst are kept (like robocopy /MIR /XF *.meta)."""
    os.makedirs(dst, exist_ok=True)
    names = set(os.listdir(src))
    for name in os.listdir(dst):
        if name.endswith('.meta'):
            continue
        d = os.path.join(dst, name)
        s = os.path.join(src, name)
        if name not in names or os.path.isdir(d) != os.path.isdir(s):
            if os.path.isdir(d):
                shutil.rmtree(d)
            else:
                os.remove(d)
    for name in names:
        s = os.path.join(src, name)
        d = os.path.join(dst, name)
        if os.path.isdir(s):
            _mirror(s, d)
        else:
            shutil.copy2(s, d)


def copy_pack(pack_folder, pack_id, target, game):
    """Copies the pack into the game. Returns (destination, [warnings]); raises RuntimeError if it cannot copy."""
    root = target_root(target, game)
    if root is None:
        raise RuntimeError('game repository not found - set it in Edit > Preferences > Add-ons > HoverHere Helicopter Pack')
    if target == 'STREAMING' and not os.path.isdir(os.path.dirname(root)):
        raise RuntimeError('%s not found' % os.path.dirname(root))
    dst = os.path.join(root, pack_id)
    if os.path.normcase(os.path.abspath(dst)) == os.path.normcase(os.path.abspath(pack_folder)):
        return dst, []
    if os.path.isdir(dst) and any(not n.endswith('.meta') for n in os.listdir(dst)) \
            and not os.path.exists(os.path.join(dst, pack_id + '_pack.xml')):
        raise RuntimeError('%s exists but holds no %s_pack.xml - not overwritten' % (dst, pack_id))
    _mirror(pack_folder, dst)
    return dst, hidden_warnings(pack_id, target, game)


def hidden_warnings(pack_id, target, game):
    """Warnings if the game will use another copy of this helicopter than the one just copied."""
    built_in = target_root('STREAMING', game)
    built_in = os.path.join(built_in, pack_id) if built_in else None
    downloaded = os.path.join(target_root('APPDATA', game), pack_id)
    v_built_in = manifest_version(built_in, pack_id) if built_in else None
    v_downloaded = manifest_version(downloaded, pack_id)
    if v_built_in is None or v_downloaded is None:
        return []
    if target == 'STREAMING' and compare_versions(v_built_in, v_downloaded) <= 0:
        return ['the game uses the downloaded copy (version %s) in %s instead - delete it, or raise <version> in the '
                'information file' % (v_downloaded or '-', downloaded)]
    if target == 'APPDATA' and compare_versions(v_built_in, v_downloaded) > 0:
        return ['the game uses the built-in copy (newer version %s) in %s instead' % (v_built_in, built_in)]
    return []


def addon_version_in(folder):
    """bl_info version of the add-on source in a folder, None if missing."""
    try:
        with open(os.path.join(folder, '__init__.py'), encoding='utf-8') as f:
            m = re.search(r'"version"\s*:\s*\((\d+)\s*,\s*(\d+)\s*,\s*(\d+)\)', f.read())
        return tuple(int(x) for x in m.groups()) if m else None
    except OSError:
        return None


def repository_addon_version(game):
    """Version of the add-on in the game repository (to tell that the installed one is outdated)."""
    if not game:
        return None
    return _cached(('addon', game), 10.0, lambda: addon_version_in(os.path.join(game, ADDON_IN_GAME)))
