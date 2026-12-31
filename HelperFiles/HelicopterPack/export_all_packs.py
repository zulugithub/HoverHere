"""Exports the HoverHere pack of every helicopter in HoverHere-data with headless Blender.

For each folder HoverHere-Heli-<repo> the helicopter id comes from 005_Parameter/<id>_information_file.xml (the folder name
may differ, e.g. HoverHere-Heli-Belll222 -> Bell222); the .blend is 002_3D_Model/<id>.blend. The exporter is the one of
this repository (HelperFiles/Blender/io_export_helicopter_pack/run_hh_pack.py, the installed add-on is not used); it
writes <repo folder>/004_Pack/<id>/ and never saves the .blend. The whole Blender output of each helicopter is written
to <repo folder>/004_Pack/export.log (outside the pack folder, so copy_packed_from_HoverHere_data.bat does not copy it).

    python export_all_packs.py                       export all (KTX2 textures)
    python export_all_packs.py --report              only scan the scenes, write nothing
    python export_all_packs.py --only Bell222 BO105  only these ids
    python export_all_packs.py --textures original   PNG/JPEG instead of KTX2

Blender: --blender, environment variable HH_BLENDER, `blender` on PATH or the newest
"C:/Program Files/Blender Foundation/*/blender.exe". With KTX2 a missing KTX-Software tool counts as failure
(the exporter would silently fall back to PNG/JPEG); --allow-png accepts it.
"""
import argparse
import glob
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
RUN_HH_PACK = os.path.join(HERE, '..', 'Blender', 'io_export_helicopter_pack', 'run_hh_pack.py')
DEFAULT_EXCLUDE = ['TEMPLATE', 'Common', 'RAH66_Comanche']
NO_KTX = 'textures stay PNG/JPEG'


def find_blender(option):
    for c in (option, os.environ.get('HH_BLENDER'), shutil.which('blender')):
        if c and os.path.isfile(c):
            return c
    found = sorted(glob.glob(r'C:\Program Files\Blender Foundation\*\blender.exe'))
    return found[-1] if found else None


def helicopter_id(folder):
    infos = glob.glob(os.path.join(folder, '005_Parameter', '*_information_file.xml'))
    if len(infos) == 1:
        return os.path.basename(infos[0])[:-len('_information_file.xml')]
    return os.path.basename(folder)[len('HoverHere-Heli-'):]


def summary_lines(out):
    keep = [l for l in out.splitlines()
            if l.startswith(('ERROR', 'FAILED', 'WARNING textures')) or 'error(s)' in l or 'written' in l.lower()]
    return keep[-8:]


def main():
    p = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    p.add_argument('--data', default=os.path.join(HERE, '..', '..', '..', 'HoverHere-data'),
                   help='folder with the HoverHere-Heli-* folders (default: HoverHere-data next to the repository)')
    p.add_argument('--blender', help='path of blender.exe')
    p.add_argument('--only', nargs='+', default=[], metavar='ID')
    p.add_argument('--exclude', nargs='+', default=DEFAULT_EXCLUDE, metavar='ID',
                   help='ids to skip (default: %s)' % ' '.join(DEFAULT_EXCLUDE))
    p.add_argument('--textures', choices=['ktx2', 'original'], default='ktx2')
    p.add_argument('--allow-png', action='store_true', help='with ktx2: accept PNG/JPEG if the ktx tool is missing')
    p.add_argument('--report', action='store_true', help='only scan the scenes (nothing is written)')
    o = p.parse_args()

    data = os.path.abspath(o.data)
    blender = find_blender(o.blender)
    if not os.path.isdir(data):
        sys.exit('data folder not found: %s (use --data)' % data)
    if not blender:
        sys.exit('blender.exe not found (use --blender or set HH_BLENDER)')
    if not os.path.isfile(RUN_HH_PACK):
        sys.exit('exporter not found: %s' % RUN_HH_PACK)
    only = {i.lower() for i in o.only}
    exclude = {i.lower() for i in o.exclude}
    print('%s with %s\ndata %s, textures %s\n' % ('REPORT' if o.report else 'EXPORT', blender, data, o.textures))

    results = []
    for folder in sorted(glob.glob(os.path.join(data, 'HoverHere-Heli-*'))):
        if not os.path.isdir(folder):
            continue
        hid = helicopter_id(folder)
        keys = {hid.lower(), os.path.basename(folder)[len('HoverHere-Heli-'):].lower()}
        if keys & exclude or (only and not keys & only):
            continue
        blend = os.path.join(folder, '002_3D_Model', hid + '.blend')
        if not os.path.isfile(blend):
            print('%-24s MISSING %s' % (hid, blend))
            results.append((hid, 'missing .blend'))
            continue
        cmd = [blender, '-b', '--factory-startup', blend, '--python-exit-code', '3', '-P', RUN_HH_PACK, '--',
               'report' if o.report else 'export', '--textures', o.textures]
        print('%-24s %s ...' % (hid, 'scanning' if o.report else 'exporting'), end='', flush=True)
        start = time.time()
        proc = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace')
        out = proc.stdout
        if not o.report:
            os.makedirs(os.path.join(folder, '004_Pack'), exist_ok=True)
            with open(os.path.join(folder, '004_Pack', 'export.log'), 'w', encoding='utf-8') as f:
                f.write(' '.join(cmd) + '\n\n' + out)
        if proc.returncode == 3:
            status = 'FAILED (Python error in Blender)'
        elif proc.returncode:
            status = 'FAILED (exit code %d)' % proc.returncode
        elif o.textures == 'ktx2' and NO_KTX in out and not (o.report or o.allow_png):
            status = 'FAILED (no KTX2: ktx tool missing, the pack has PNG/JPEG textures)'
        else:
            status = 'ok'
        print(' %s (%.0f s)' % (status, time.time() - start))
        if status != 'ok' or o.report:
            lines = out.splitlines()[-25:] if proc.returncode == 3 else summary_lines(out)
            for line in lines or out.splitlines()[-10:]:
                print('    ' + line)
        results.append((hid, status))

    print('\nSummary:')
    for hid, status in results:
        print('  %-24s %s' % (hid, status))
    if not o.report:
        print('\nFull Blender output: <repository folder>\\004_Pack\\export.log')
    sys.exit(1 if any(s != 'ok' for _, s in results) else 0)


if __name__ == '__main__':
    main()
