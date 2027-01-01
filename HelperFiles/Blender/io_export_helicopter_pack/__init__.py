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

## HoverHere helicopter pack exporter (Blender add-on).
## Specification: HelperFiles/HelicopterPack/HELICOPTER_PACK_SPEC.md
## Install: WorkflowHelper/3_Install_Or_Update_Blender_Addon.bat of the game repository, or zip this folder and use
##          Edit > Preferences > Add-ons > Install from Disk; or run it headless with run_hh_pack.py (see there).

bl_info = {
    "name": "HoverHere Helicopter Pack",
    "author": "Zulu",
    "version": (0, 7, 0),
    "blender": (4, 2, 0),
    "location": "File > Export > HoverHere Pack, View3D > Sidebar > HoverHere",
    "description": "Export a helicopter as HoverHere runtime pack (glTF + manifest + parameter files)",
    "category": "Import-Export",
}

import bpy  # noqa: E402

from . import hh_common, hh_game, hh_gltf, hh_ktx2, hh_manifest, hh_material_switch, hh_mechanics, hh_pack, hh_params, hh_scan  # noqa: E402,F401

export_pack = hh_pack.export_pack

REPORT_TEXT = "HoverHere Report"
POPUP_LINES = 16
LINE_ICONS = (('ERROR', 'CANCEL'), ('WARNING', 'ERROR'), ('OK', 'CHECKMARK'), ('COPIED', 'CHECKMARK'), ('INFO', 'INFO'))
COPY_TARGETS = (('STREAMING', "Game Project (built in)",
                 "<game>/HoverHere/Assets/StreamingAssets/Helicopters/<id>: part of the editor and of every build"),
                ('APPDATA', "Game Data Folder (like a download)",
                 "%USERPROFILE%/AppData/LocalLow/HoverHere/HoverHere/Helicopters/<id>: also used by an already built game"))


def _summary(issues):
    return '%d error(s), %d warning(s)' % (issues.count('ERROR'), issues.count('WARNING'))


def _prefs():
    addon = bpy.context.preferences.addons.get(__name__)
    return addon.preferences if addon else None


def _game_folder():
    prefs = _prefs()
    preferred = bpy.path.abspath(prefs.game_folder) if prefs and prefs.game_folder else ''
    return hh_game.find_game_folder(preferred, hh_common.repository_root())


def _copy_target(context):
    prefs = _prefs()
    if not context.window_manager.hh_pack_copy:
        return 'NONE'
    return prefs.copy_target if prefs else 'STREAMING'


def _show_report(context, title, text, lines, error):
    """The full report goes into the text block REPORT_TEXT, the important lines into a popup."""
    block = bpy.data.texts.get(REPORT_TEXT) or bpy.data.texts.new(REPORT_TEXT)
    block.clear()
    block.write(text)
    if bpy.app.background or not context.window_manager.windows:
        return
    shown = lines[:POPUP_LINES]

    def draw(menu, _context):
        col = menu.layout.column(align=True)
        for line in shown:
            icon = next((i for p, i in LINE_ICONS if line.startswith(p)), 'DOT')
            col.label(text=line if len(line) <= 140 else line[:137] + '...', icon=icon)
        if len(lines) > len(shown):
            col.label(text="... %d more line(s)" % (len(lines) - len(shown)))
        col.separator()
        col.operator(HOVERHERE_OT_show_report.bl_idname, icon='TEXT')

    context.window_manager.popup_menu(draw, title=title, icon='ERROR' if error else 'INFO')


def _issue_lines(scan):
    lines = []
    for level in ('ERROR', 'WARNING'):
        lines += ['%s [%s] %s' % (lv, area, text) for lv, area, text in scan.issues.items if lv == level]
    return lines


class HOVERHERE_AP_preferences(bpy.types.AddonPreferences):
    bl_idname = __name__

    game_folder: bpy.props.StringProperty(
        name="Game Repository", subtype='DIR_PATH', default='',
        description="Folder of the HoverHere game repository (the one that contains HoverHere/Assets). "
                    "Empty: found next to the HoverHere-data folder")
    copy_target: bpy.props.EnumProperty(name="Copy To", items=COPY_TARGETS, default='STREAMING',
                                        description="Where \"Copy to Game\" puts the exported pack")

    def draw(self, context):
        col = self.layout.column()
        col.prop(self, "game_folder")
        game = _game_folder()
        col.label(text="Game used: %s" % (game or "not found"), icon='CHECKMARK' if game else 'ERROR')
        col.prop(self, "copy_target")
        col.label(text="Game data folder: %s" % hh_game.persistent_data_path(game))


class HOVERHERE_OT_show_report(bpy.types.Operator):
    """Open the full report of the last check or export in a new window"""
    bl_idname = "hoverhere.show_report"
    bl_label = "Open Full Report"

    def execute(self, context):
        block = bpy.data.texts.get(REPORT_TEXT)
        if block is None:
            self.report({'ERROR'}, "No report yet - run Check Helicopter or Export HoverHere Pack")
            return {'CANCELLED'}
        before = set(context.window_manager.windows[:])
        bpy.ops.wm.window_new()
        new = [w for w in context.window_manager.windows if w not in before]
        if not new:
            return {'CANCELLED'}
        area = new[0].screen.areas[0]
        area.type = 'TEXT_EDITOR'
        space = area.spaces.active
        space.text = block
        space.top = 0
        space.show_word_wrap = False
        return {'FINISHED'}


class HOVERHERE_OT_pack_scan(bpy.types.Operator):
    """Check the helicopter for the pack export (changes nothing)"""
    bl_idname = "hoverhere.pack_scan"
    bl_label = "Check Helicopter"

    def execute(self, context):
        scan = hh_scan.Scan()
        text = scan.report()
        print(text)
        error = scan.issues.has_errors
        lines = (['ERROR: the export would fail - fix the errors below'] if error else ['OK: ready to export']) + _issue_lines(scan)
        _show_report(context, "Check %s: %s" % (scan.id or '-', _summary(scan.issues)), text, lines, error)
        self.report({'ERROR'} if error else {'INFO'}, _summary(scan.issues) + " - report in the text \"%s\"" % REPORT_TEXT)
        return {'FINISHED'}


class HOVERHERE_OT_pack_export(bpy.types.Operator):
    """Export the helicopter as HoverHere pack (the .blend file is not changed)"""
    bl_idname = "hoverhere.pack_export"
    bl_label = "Export HoverHere Pack"

    directory: bpy.props.StringProperty(name="Pack Folder", subtype='DIR_PATH', default='',
                                        description="Empty: <repository>/004_Pack/<helicopter>")
    textures: bpy.props.EnumProperty(name="Textures", default='KTX2',
                                     items=(('KTX2', "KTX2", "KTX2 / Basis Universal, compressed in the game (needs the KTX-Software tool ktx)"),
                                            ('ORIGINAL', "PNG / JPEG", "The images as Blender exports them, uncompressed in the game")))
    copy_to: bpy.props.EnumProperty(name="Copy to Game", default='NONE',
                                    items=(('NONE', "No", "Only write the pack folder"),) + COPY_TARGETS)

    def execute(self, context):
        if not bpy.data.filepath:
            self.report({'ERROR'}, "Save the .blend file first")
            return {'CANCELLED'}
        result = hh_pack.export_pack(bpy.path.abspath(self.directory) if self.directory else None, textures=self.textures.lower())
        lines = _issue_lines(result.scan) + [m for m in result.messages if not m.startswith('ERROR')]
        if result.failed:
            lines = ['ERROR: export failed'] + [m for m in result.messages if m.startswith('ERROR')] + lines
        else:
            lines = ['OK: pack written to %s' % result.folder] + lines
            if self.copy_to != 'NONE':
                try:
                    dst, warnings = hh_game.copy_pack(result.folder, result.scan.id, self.copy_to, _game_folder())
                    lines.insert(1, 'OK: copied to %s' % dst)
                    lines[2:2] = ['WARNING ' + w for w in warnings]
                    result.note('COPIED  %s' % dst)
                    for w in warnings:
                        result.note('WARNING ' + w)
                except (OSError, RuntimeError) as e:
                    lines.insert(1, 'ERROR: not copied into the game: %s' % e)
                    result.note('ERROR   not copied into the game: %s' % e)
        text = result.report()
        print(text)
        error = result.failed or any(l.startswith('ERROR') for l in lines)
        _show_report(context, "Export %s" % (result.scan.id or '-'), text, lines, error)
        if result.failed:
            self.report({'ERROR'}, "Pack export failed - report in the text \"%s\"" % REPORT_TEXT)
            return {'CANCELLED'}
        self.report({'WARNING'} if error else {'INFO'}, lines[1] if self.copy_to != 'NONE' else lines[0])
        return {'FINISHED'}


class HOVERHERE_OT_material_look(bpy.types.Operator):
    """Show the procedural or the baked look of all materials with HH_Procedural / HH_Baked nodes"""
    bl_idname = "hoverhere.material_look"
    bl_label = "Material Look"
    bl_options = {'REGISTER', 'UNDO'}

    look: bpy.props.EnumProperty(items=(('procedural', "Procedural", ""), ('baked', "Baked", ""), ('toggle', "Toggle", "")),
                                 default='toggle')

    def execute(self, context):
        if self.look == 'toggle':
            look, result = hh_material_switch.toggle_all()
        else:
            look, result = self.look, hh_material_switch.switch_all(self.look)
        self.report({'INFO'}, "%d material(s) -> %s" % (sum(1 for v in result.values() if v == 'switched'), look))
        return {'FINISHED'}


class HOVERHERE_OT_update_mechanics_frames(bpy.types.Operator):
    """Recompute the MR_/TR_Empty_Axes_* empties from the mechanics points (changes the scene)"""
    bl_idname = "hoverhere.update_mechanics_frames"
    bl_label = "Update Mechanics Frames"
    bl_options = {'REGISTER', 'UNDO'}

    def execute(self, context):
        done = []
        for role, prefix, colls in hh_common.MECHANICS:
            if hh_common.collection(colls[0]) is None:
                continue
            try:
                mech = hh_mechanics.compute(role)
            except hh_mechanics.MissingPoint as e:
                self.report({'ERROR'}, "%s: %s is missing" % (role, e))
                return {'CANCELLED'}
            hh_mechanics.update_axes_empties(mech)
            done.append(role)
        self.report({'INFO'}, "Updated: %s" % (', '.join(done) or 'no mechanics in this file'))
        return {'FINISHED'}


class HOVERHERE_PT_pack(bpy.types.Panel):
    bl_label = "HoverHere Pack"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "HoverHere"

    def draw(self, context):
        game = _game_folder()
        newer = hh_game.repository_addon_version(game)
        if newer and newer > bl_info['version']:
            box = self.layout.box()
            box.alert = True
            box.label(text="Add-on update %s available (this is %s)" % ('.'.join(map(str, newer)), '.'.join(map(str, bl_info['version']))),
                      icon='ERROR')
            box.label(text="Close Blender, run WorkflowHelper\\3_Install_Or_Update_Blender_Addon.bat")
        col = self.layout.column(align=True)
        col.label(text="Helicopter: %s" % (hh_common.helicopter_id() or "(save the file)"))
        col.label(text="Scale: %g (scene property hh_scale)" % float(context.scene.get('hh_scale', 1.0)))
        col.label(text="Textures: KTX2" if hh_ktx2.find_tool() else "Textures: PNG/JPEG (KTX-Software tool ktx missing)")
        col.prop(context.window_manager, "hh_pack_ktx2")
        col.label(text="KTX2 encoding takes ~2 min; off = fast PNG/JPEG")
        col.separator()
        col.prop(context.window_manager, "hh_pack_copy")
        if context.window_manager.hh_pack_copy:
            prefs = _prefs()
            if prefs:
                col.prop(prefs, "copy_target", text="")
            if game is None and _copy_target(context) == 'STREAMING':
                col.label(text="Game repository not found: set it in the add-on preferences", icon='ERROR')
            elif game:
                col.label(text="Game: %s" % game)
        col.separator()
        col.operator(HOVERHERE_OT_pack_scan.bl_idname, icon='VIEWZOOM')
        _set_export_options(col.operator(HOVERHERE_OT_pack_export.bl_idname, icon='EXPORT'), context)
        col.operator(HOVERHERE_OT_show_report.bl_idname, icon='TEXT')
        col.separator()
        row = col.row(align=True)
        row.operator(HOVERHERE_OT_material_look.bl_idname, text="Procedural").look = 'procedural'
        row.operator(HOVERHERE_OT_material_look.bl_idname, text="Baked").look = 'baked'
        col.operator(HOVERHERE_OT_update_mechanics_frames.bl_idname, icon='ORIENTATION_GIMBAL')


def _set_export_options(op, context):
    op.textures = 'KTX2' if context.window_manager.hh_pack_ktx2 else 'ORIGINAL'
    op.copy_to = _copy_target(context)


def _menu_export(self, context):
    _set_export_options(self.layout.operator(HOVERHERE_OT_pack_export.bl_idname, text="HoverHere Pack (.glb + manifest)"), context)


CLASSES = (HOVERHERE_AP_preferences, HOVERHERE_OT_show_report, HOVERHERE_OT_pack_scan, HOVERHERE_OT_pack_export,
           HOVERHERE_OT_material_look, HOVERHERE_OT_update_mechanics_frames, HOVERHERE_PT_pack)


def register():
    for cls in CLASSES:
        bpy.utils.register_class(cls)
    bpy.types.WindowManager.hh_pack_ktx2 = bpy.props.BoolProperty(
        name="KTX2 Textures (~2 min)", default=True,
        description="Encode textures as KTX2 (takes about 2 minutes); off exports PNG/JPEG for fast test exports")
    bpy.types.WindowManager.hh_pack_copy = bpy.props.BoolProperty(
        name="Copy to Game", default=True,
        description="After the export, copy the pack into the game (destination below, game folder in the add-on preferences)")
    bpy.types.TOPBAR_MT_file_export.append(_menu_export)


def unregister():
    bpy.types.TOPBAR_MT_file_export.remove(_menu_export)
    del bpy.types.WindowManager.hh_pack_copy
    del bpy.types.WindowManager.hh_pack_ktx2
    for cls in reversed(CLASSES):
        bpy.utils.unregister_class(cls)
