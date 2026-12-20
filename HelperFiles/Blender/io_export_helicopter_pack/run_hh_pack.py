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

## Headless entry of the HoverHere pack exporter (the add-on does not have to be installed):
##
##   blender -b <helicopter>.blend -P run_hh_pack.py -- report
##   blender -b <helicopter>.blend -P run_hh_pack.py -- export [--out <pack folder>] [--textures ktx2|original]
##
## "report" only reads the scene. "export" writes the pack; the .blend is never saved. Textures: KTX2 by default (needs the
## KTX-Software tool ktx, see README.md), original = the PNG/JPEG images as Blender exports them.

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import io_export_helicopter_pack as pack  # noqa: E402


def main(argv):
    args = argv[argv.index('--') + 1:] if '--' in argv else []
    command = args[0] if args else 'report'
    out = args[args.index('--out') + 1] if '--out' in args else None
    textures = args[args.index('--textures') + 1] if '--textures' in args else 'ktx2'
    if command == 'report':
        scan = pack.hh_scan.Scan()
        print(scan.report())
        return 1 if scan.issues.has_errors else 0
    if command == 'export':
        if textures not in pack.hh_pack.TEXTURE_FORMATS:
            print("unknown --textures %r (%s)" % (textures, ', '.join(pack.hh_pack.TEXTURE_FORMATS)))
            return 2
        result = pack.export_pack(out, textures=textures)
        print(result.report())
        return 1 if result.failed else 0
    print("unknown command %r (report, export)" % command)
    return 2


if __name__ == '__main__':
    code = main(sys.argv)
    sys.stdout.flush()
    if code:
        sys.exit(code)
