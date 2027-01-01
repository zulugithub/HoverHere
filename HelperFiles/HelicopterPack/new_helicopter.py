"""Creates the sources of a new helicopter as a copy of an existing one (HELICOPTER_PACK_SPEC.md chapter 10.5).

The new folder HoverHere-data/HoverHere-Heli-<new id> gets
1. the standard files of HoverHere-Heli-TEMPLATE (README.md, .gitignore, 001_Documents, 006_Measurements; from the
   base helicopter if the TEMPLATE folder is missing) and CREDITS.md and LICENSE.txt of the base helicopter (the
   copied parts keep their origin and licence; a warning asks to adapt the README licence section if it differs),
2. 002_3D_Model, 003_Audio and 005_Parameter of the base helicopter; every file named <base id>_* or <base id>.<ext> is
   renamed to <new id>_* / <new id>.<ext> (the .blend file becomes <new id>.blend, so the pack id is <new id>),
3. a new 005_Parameter/<new id>_information_file.xml (name, author, today's date, version 1.0) and the README header
   with the preview image (create_repositories.py).
Then headless Blender points the images of <new id>.blend to the renamed textures and saves it (compression kept).
Photoshop archives (*.psd.7z*) and unzip_psds.bat are not copied: unpack them in the base folder first to copy the .psd.

The new id must follow the pack rules (A-Z a-z 0-9 _ -) and must not be used by a source folder, a pack in the game,
a downloaded pack or the download catalog. If a step fails, the new folder is removed again.

Usage (Python 3.8+, Blender 4.2+):
    python new_helicopter.py MyHeli --base Logo600SE_V3 --blender C:/.../blender.exe
    python new_helicopter.py MyHeli --base Tron5p5 --name "My Heli 700" --author zulu --blender ...
    python new_helicopter.py MyHeli --base Tron5p5 --dry-run            only show what would be done
Default data folder: HoverHere-data next to the HoverHere repository.
"""

import argparse
import datetime
import fnmatch
import glob
import os
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

HERE = os.path.dirname(os.path.abspath(__file__))
ID_RE = re.compile(r'^[A-Za-z0-9_\-]+$')
RESERVED = {'common', 'template'}
COPY_FOLDERS = ['002_3D_Model', '003_Audio', '005_Parameter']
TEMPLATE_FILES = ['README.md', '.gitignore', '001_Documents/SOURCES.md', '006_Measurements/README.md']
SKIP_PATTERNS = ['*.blend1', '*.blend2', '*.blend@', '*_backup_*.blend', 'quit.blend', '*.psd.7z', '*.psd.7z.*',
                 'unzip_psds.bat', 'thumbs.db', 'desktop.ini', '.ds_store']


# ##################################################################################
# Blender part: runs inside Blender (blender -b <new>.blend -P new_helicopter.py -- --blender-remap <base> <new> <0|1>)
# ##################################################################################
def renamed(name, base, new):
    """<base>_x / <base>.ext -> <new>_x / <new>.ext (case-insensitive), None for other names."""
    low, b = name.lower(), base.lower()
    if low.startswith(b + '_') or os.path.splitext(low)[0] == b:
        return new + name[len(base):]
    return None


def blender_remap(base, new, compress):
    import bpy
    if tuple(bpy.data.version[:2]) > tuple(bpy.app.version[:2]):
        print('HH_ERROR the file was saved by Blender %d.%d, this Blender is %d.%d: use the newer Blender'
              % (bpy.data.version[:2] + bpy.app.version[:2]))
        return 1
    changed = 0
    for im in bpy.data.images:
        if im.library is not None:
            continue
        r = renamed(im.name, base, new)
        if r:
            im.name = r
        if im.packed_file is not None or im.source not in {'FILE', 'SEQUENCE', 'TILED'} or not im.filepath:
            continue
        path = im.filepath
        cut = max(path.rfind('/'), path.rfind('\\')) + 1
        r = renamed(path[cut:], base, new)
        if r:
            im.filepath = path[:cut] + r
            changed += 1
            path = im.filepath
        if not path.startswith('//'):
            print('HH_WARN image %s has an absolute path: %s' % (im.name, path))
        elif not os.path.isfile(bpy.path.abspath(path)):
            print('HH_WARN image %s: file not found: %s' % (im.name, path))
    marker = ('hoverhere-heli-' + base).lower()
    for lib in bpy.data.libraries:
        path = lib.filepath
        if not path.startswith('//'):
            print('HH_WARN library %s has an absolute path: %s' % (lib.name, path))
        if marker in path.replace('\\', '/').lower().split('/'):
            print('HH_WARN library %s links into the base helicopter (%s): make it local or move it to '
                  'HoverHere-Heli-Common' % (lib.name, path))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_mainfile(compress=compress)
    print('HH_REMAP %d image paths renamed' % changed)
    return 0


def run_in_blender():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if len(argv) != 4 or argv[0] != '--blender-remap':
        print('HH_ERROR usage: blender -b <file> -P new_helicopter.py -- --blender-remap <base> <new> <0|1>')
        sys.exit(1)
    sys.exit(blender_remap(argv[1], argv[2], argv[3] == '1'))


# ##################################################################################
# file part: plain Python
# ##################################################################################
class Failure(Exception):
    pass


def skipped(name):
    low = name.lower()
    return any(fnmatch.fnmatch(low, p) for p in SKIP_PATTERNS)


def is_compressed(blend):
    """True for a zstd (Blender 3.0+) or gzip compressed .blend file."""
    with open(blend, 'rb') as f:
        magic = f.read(4)
    return magic == b'\x28\xb5\x2f\xfd' or magic[:2] == b'\x1f\x8b'


def read_info(path):
    info = {}
    try:
        root = ET.parse(path).getroot()
        for tag in ('name', 'author'):
            e = root.find(tag)
            info[tag] = ' '.join(e.text.split()) if e is not None and e.text else ''
    except (ET.ParseError, OSError):
        pass
    return info


def info_xml(name, author, date, text):
    return ('<?xml version="1.0"?>\n'
            '<stru_selection_content xmlns:xsd="http://www.w3.org/2001/XMLSchema" '
            'xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">\n'
            '  <name>%s</name>\n  <author>%s</author>\n  <date>%s</date>\n  <version>1.0</version>\n'
            '  <info>%s</info>\n</stru_selection_content>\n') % (escape(name), escape(author), date, escape(text))


class Creator:
    def __init__(self, o):
        self.o = o
        self.data = os.path.abspath(o.data)
        self.dry = o.dry_run
        self.cr = None
        self.warnings = []

    def say(self, text):
        print('  %s%s' % ('would ' if self.dry else '', text))

    def warn(self, text):
        self.warnings.append(text)
        print('  WARNING: ' + text)

    def repos(self):
        import create_repositories as cr
        self.cr = cr
        found = {}
        for name in sorted(os.listdir(self.data)):
            if name.startswith(cr.PREFIX) and os.path.isdir(os.path.join(self.data, name)):
                repo = cr.Repo(self.data, name)
                found[repo.id.lower()] = repo
                found.setdefault(repo.suffix.lower(), repo)
        return found

    def check(self, repos):
        new, base = self.o.new_id, self.o.base
        if not ID_RE.match(new):
            raise Failure('the id %r may only contain A-Z a-z 0-9 _ - (no spaces)' % new)
        if new.lower() in RESERVED:
            raise Failure('the id %s is reserved' % new)
        if new.lower() in repos or os.path.exists(os.path.join(self.data, self.cr.PREFIX + new)):
            raise Failure('the helicopter %s exists already in %s' % (new, self.data))
        game = os.path.join(HERE, '..', '..', 'HoverHere', 'Assets', 'StreamingAssets', 'Helicopters')
        if os.path.isdir(os.path.join(game, new)):
            raise Failure('the game has a pack %s already (%s)' % (new, os.path.abspath(os.path.join(game, new))))
        catalog = os.path.join(game, 'catalog.xml')
        if os.path.isfile(catalog):
            import create_releases
            if new.lower() in (i.lower() for i in create_releases.read_catalog(catalog)):
                raise Failure('the download catalog lists a helicopter %s already' % new)
        if self.o.game_data and os.path.isdir(os.path.join(self.o.game_data, 'Helicopters', new)):
            raise Failure('a downloaded pack %s exists (%s)' % (new, os.path.join(self.o.game_data, 'Helicopters', new)))
        repo = repos.get(base.lower())
        if repo is None or repo.common or base.lower() in RESERVED:
            raise Failure('base helicopter %s not found in %s' % (base, self.data))
        blend = os.path.join(repo.folder, '002_3D_Model', repo.id + '.blend')
        if not os.path.isfile(blend):
            raise Failure('the base helicopter has no 002_3D_Model/%s.blend' % repo.id)
        if not self.dry and not (self.o.blender and os.path.isfile(self.o.blender)):
            raise Failure('Blender not found (--blender <blender.exe>)')
        return repo, blend

    def copy(self, src, dst):
        self.say('copy %s -> %s' % (os.path.relpath(src, self.data), os.path.relpath(dst, self.data)))
        if not self.dry:
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy2(src, dst)

    def copy_tree(self, base_repo, rel, target):
        src_root = os.path.join(base_repo.folder, rel)
        if not os.path.isdir(src_root):
            return
        info_name = (base_repo.id + '_information_file.xml').lower()
        for dirpath, dirnames, files in os.walk(src_root):
            dirnames[:] = [d for d in dirnames if d != '.git']
            for f in sorted(files):
                if skipped(f):
                    low = f.lower()
                    psd = f[:low.index('.psd.7z') + 4] if '.psd.7z' in low else None
                    if psd and low.endswith(('.psd.7z', '.psd.7z.001')) and not os.path.isfile(os.path.join(dirpath, psd)):
                        self.warn('%s not copied: run unzip_psds.bat in %s first to copy the .psd file'
                                  % (os.path.normpath(os.path.join(rel, os.path.relpath(dirpath, src_root), f)),
                                     base_repo.repo_name))
                    continue
                if f.lower() == info_name:
                    continue
                sub = os.path.relpath(dirpath, src_root)
                name = renamed(f, base_repo.id, self.o.new_id) or f
                self.copy(os.path.join(dirpath, f), os.path.normpath(os.path.join(target, rel, sub, name)))

    def remap_blend(self, blend, compress):
        script = os.path.abspath(__file__)
        args = [self.o.blender, '-b', '--factory-startup', blend, '--python-exit-code', '3', '-P', script, '--',
                '--blender-remap', self.o.base_id, self.o.new_id, '1' if compress else '0']
        p = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        out = p.stdout.decode('utf-8', 'replace')
        lines = [l for l in out.splitlines() if l.startswith('HH_')]
        for l in lines:
            if l.startswith('HH_WARN '):
                self.warn(l[8:])
            elif l.startswith('HH_REMAP '):
                print('  ' + l[9:])
        error = [l[9:] for l in lines if l.startswith('HH_ERROR ')]
        if p.returncode != 0 or error or not any(l.startswith('HH_REMAP') for l in lines):
            tail = '\n'.join(out.splitlines()[-15:])
            raise Failure('Blender failed (%d): %s' % (p.returncode, error[0] if error else tail))
        for extra in glob.glob(glob.escape(blend) + '[12@]'):
            os.remove(extra)

    def create(self):
        if not os.path.isdir(self.data):
            raise Failure('data folder %s not found' % self.data)
        repos = self.repos()
        base_repo, base_blend = self.check(repos)
        self.o.base_id = base_repo.id
        new = self.o.new_id
        target = os.path.join(self.data, self.cr.PREFIX + new)
        base_info = read_info(os.path.join(base_repo.folder, '005_Parameter', base_repo.id + '_information_file.xml'))
        name = self.o.name or new
        author = self.o.author or base_info.get('author') or 'unknown'
        print('%s: new helicopter %s ("%s", author %s) from %s' % ('DRY RUN' if self.dry else 'CREATE', new, name,
                                                                  author, base_repo.repo_name))
        template = repos.get('template')
        if template is None:
            self.warn('no HoverHere-Heli-TEMPLATE folder: the standard files come from %s' % base_repo.repo_name)
        if not self.dry:
            os.makedirs(target)
        try:
            for rel in TEMPLATE_FILES:
                src = os.path.join(template.folder if template else base_repo.folder, rel)
                if template is None and rel.endswith(('SOURCES.md', '006_Measurements/README.md')):
                    src = None
                if src and os.path.isfile(src):
                    self.copy(src, os.path.join(target, rel))
                else:
                    self.say('write empty ' + rel)
                    if not self.dry:
                        os.makedirs(os.path.dirname(os.path.join(target, rel)) or target, exist_ok=True)
                        open(os.path.join(target, rel), 'w').close()
            # the copied parts keep the origin and licence of the base helicopter (e.g. CC BY-NC-SA for Animium models)
            for f in ('CREDITS.md', 'LICENSE.txt'):
                src = os.path.join(base_repo.folder, f)
                if not os.path.isfile(src) and template:
                    src = os.path.join(template.folder, f)
                if os.path.isfile(src):
                    self.copy(src, os.path.join(target, f))
            if template and os.path.isfile(os.path.join(base_repo.folder, 'LICENSE.txt')) and os.path.isfile(
                    os.path.join(template.folder, 'LICENSE.txt')):
                with open(os.path.join(base_repo.folder, 'LICENSE.txt'), 'rb') as a, \
                        open(os.path.join(template.folder, 'LICENSE.txt'), 'rb') as b:
                    if a.read() != b.read():
                        self.warn('%s has another licence than the template: LICENSE.txt is taken from it, adapt '
                                  'the licence section of README.md' % base_repo.repo_name)
            for rel in COPY_FOLDERS:
                self.copy_tree(base_repo, rel, target)
            info = os.path.join(target, '005_Parameter', new + '_information_file.xml')
            today = datetime.date.today().strftime('%d.%m.%Y')
            text = self.o.info or 'Based on %s.' % (base_info.get('name') or base_repo.id)
            self.say('write 005_Parameter/%s_information_file.xml' % new)
            if not self.dry:
                os.makedirs(os.path.dirname(info), exist_ok=True)
                with open(info, 'w', encoding='utf-8', newline='\n') as f:
                    f.write(info_xml(name, author, today, text))
            if self.dry:
                self.say('write the README.md header')
            else:
                runner = self.cr.Runner(argparse.Namespace(execute=True))
                runner.update_readme(self.cr.Repo(self.data, os.path.basename(target)), False)
            blend = os.path.join(target, '002_3D_Model', new + '.blend')
            self.say('point the images of %s.blend to the renamed textures (Blender)' % new)
            if not self.dry:
                self.remap_blend(blend, is_compressed(base_blend))
        except BaseException:
            if not self.dry and os.path.isdir(target):
                shutil.rmtree(target, ignore_errors=True)
                print('  the unfinished folder %s was removed' % target)
            raise
        print('\n%s %s%s' % ('Would create' if self.dry else 'Created', target,
                             ' with %d warnings' % len(self.warnings) if self.warnings else ''))
        if not self.dry:
            print('Next steps:\n'
                  '  1. open 002_3D_Model\\%s.blend in Blender and change the model, the textures %s_* and the setups\n'
                  '  2. replace 005_Parameter\\%s_preview_image.jpg, the sounds in 003_Audio and tune the parameters\n'
                  '  3. export: Blender panel "HoverHere Pack" or WorkflowHelper\\5_Export_All_Helicopters.bat --only %s'
                  % (new, new, new, new))
        return 0


def parse(argv):
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('new_id', help='id of the new helicopter (file and folder names, A-Z a-z 0-9 _ -)')
    p.add_argument('--base', required=True, help='id of the helicopter to copy (e.g. Logo600SE_V3)')
    p.add_argument('--name', default='', help='name shown in the game (default: the id)')
    p.add_argument('--author', default='', help='author in the information file (default: author of the base)')
    p.add_argument('--info', default='', help='description in the information file (default: "Based on <base>.")')
    p.add_argument('--data', default=os.path.join(HERE, '..', '..', '..', 'HoverHere-data'),
                   help='folder with the HoverHere-Heli-* folders (default: HoverHere-data next to the repository)')
    p.add_argument('--blender', default=os.environ.get('HH_BLENDER', ''), help='blender.exe (default: HH_BLENDER)')
    p.add_argument('--game-data', default='', help='persistentDataPath of the game (checks downloaded packs)')
    p.add_argument('--dry-run', action='store_true', help='only show what would be done')
    return p.parse_args(argv)


def main(argv):
    sys.path.insert(0, HERE)
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(errors='replace')
    try:
        return Creator(parse(argv)).create()
    except Failure as e:
        print('ERROR: %s' % e)
        return 1


if __name__ == '__main__':
    try:
        import bpy  # noqa: F401  (inside Blender)
        in_blender = True
    except ImportError:
        in_blender = False
    if in_blender:
        run_in_blender()
    else:
        sys.exit(main(sys.argv[1:]))
