# ##################################################################################
# Installs or updates the HoverHere exporter add-on in Blender. Run by
# WorkflowHelper/3_Install_Or_Update_Blender_Addon.bat:
#   blender -b --python-exit-code 1 -P install_blender_addon.py -- <add-on source folder> <game repository>
# Copies the add-on into the user add-on folder of this Blender version, enables it and saves the
# preferences. Other add-ons and settings are kept.
# ##################################################################################
import os
import re
import shutil
import sys

import addon_utils
import bpy

MODULE = 'io_export_helicopter_pack'


def addon_version(folder):
    try:
        with open(os.path.join(folder, '__init__.py'), encoding='utf-8') as f:
            m = re.search(r'"version"\s*:\s*\((\d+)\s*,\s*(\d+)\s*,\s*(\d+)\)', f.read())
        return '.'.join(m.groups()) if m else None
    except OSError:
        return None


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if len(argv) < 1:
        raise SystemExit('usage: blender -b -P install_blender_addon.py -- <add-on source folder> [<game repository>]')
    source = os.path.abspath(argv[0])
    game = os.path.abspath(argv[1]) if len(argv) > 1 else None
    if not os.path.isfile(os.path.join(source, '__init__.py')):
        raise SystemExit('add-on source not found: ' + source)

    addons = bpy.utils.user_resource('SCRIPTS', path='addons', create=True)
    target = os.path.join(addons, MODULE)
    old = addon_version(target)

    # unload the old version, otherwise Blender keeps using its modules
    addon_utils.disable(MODULE, default_set=True)
    for name in [n for n in sys.modules if n == MODULE or n.startswith(MODULE + '.')]:
        del sys.modules[name]

    if os.path.isdir(target):
        shutil.rmtree(target)
    shutil.copytree(source, target, ignore=shutil.ignore_patterns('__pycache__', '*.pyc'))

    addon_utils.modules_refresh()
    if addon_utils.enable(MODULE, default_set=True, persistent=True, handle_error=None) is None:
        raise SystemExit('the add-on could not be enabled - see the messages above')

    prefs = bpy.context.preferences.addons.get(MODULE)
    loaded = os.path.dirname(os.path.abspath(sys.modules[MODULE].__file__)) if MODULE in sys.modules else None
    if loaded and os.path.normcase(loaded) != os.path.normcase(os.path.abspath(target)):
        print('HH_ADDON_WARNING: Blender loaded another copy of the add-on from %s - remove it, it hides this installation'
              % loaded)
    elif game and prefs is not None and hasattr(prefs.preferences, 'game_folder'):
        current = bpy.path.abspath(prefs.preferences.game_folder) if prefs.preferences.game_folder else ''
        if not current or not os.path.isfile(os.path.join(current, 'HoverHere', 'ProjectSettings', 'ProjectVersion.txt')):
            prefs.preferences.game_folder = game
        print('HH_ADDON_GAME: %s' % prefs.preferences.game_folder)

    bpy.ops.wm.save_userpref()
    print('HH_ADDON_RESULT: %s -> %s in %s' % (old or 'not installed', addon_version(target), target))


main()
