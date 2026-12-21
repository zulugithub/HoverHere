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
## Install: zip this folder and use Edit > Preferences > Add-ons > Install from Disk,
##          or run it headless with run_hh_pack.py (see there).

bl_info = {
    "name": "HoverHere Helicopter Pack",
    "author": "Zulu",
    "version": (0, 5, 0),
    "blender": (4, 2, 0),
    "location": "File > Export > HoverHere Pack, View3D > Sidebar > HoverHere",
    "description": "Export a helicopter as HoverHere runtime pack (glTF + manifest + parameter files)",
    "category": "Import-Export",
}

import bpy  # noqa: E402

from . import hh_common, hh_gltf, hh_ktx2, hh_manifest, hh_material_switch, hh_mechanics, hh_pack, hh_params, hh_scan  # noqa: E402,F401

export_pack = hh_pack.export_pack


def _summary(issues):
    return '%d error(s), %d warning(s) - details in the system console' % (issues.count('ERROR'), issues.count('WARNING'))


class HOVERHERE_OT_pack_scan(bpy.types.Operator):
    """Check the helicopter for the pack export (changes nothing)"""
    bl_idname = "hoverhere.pack_scan"
    bl_label = "Check Helicopter"

    def execute(self, context):
        scan = hh_scan.Scan()
        print(scan.report())
        self.report({'ERROR'} if scan.issues.has_errors else {'INFO'}, _summary(scan.issues))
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

    def execute(self, context):
        if not bpy.data.filepath:
            self.report({'ERROR'}, "Save the .blend file first")
            return {'CANCELLED'}
        result = hh_pack.export_pack(bpy.path.abspath(self.directory) if self.directory else None, textures=self.textures.lower())
        print(result.report())
        if result.failed:
            self.report({'ERROR'}, "Pack export failed - details in the system console")
            return {'CANCELLED'}
        self.report({'INFO'}, "Pack written to %s" % result.folder)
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
        col = self.layout.column(align=True)
        col.label(text="Helicopter: %s" % (hh_common.helicopter_id() or "(save the file)"))
        col.label(text="Scale: %g (scene property hh_scale)" % float(context.scene.get('hh_scale', 1.0)))
        col.label(text="Textures: KTX2" if hh_ktx2.find_tool() else "Textures: PNG/JPEG (KTX-Software tool ktx missing)")
        col.prop(context.window_manager, "hh_pack_ktx2")
        col.label(text="KTX2 encoding takes ~2 min; off = fast PNG/JPEG")
        col.separator()
        col.operator(HOVERHERE_OT_pack_scan.bl_idname, icon='VIEWZOOM')
        export = col.operator(HOVERHERE_OT_pack_export.bl_idname, icon='EXPORT')
        export.textures = 'KTX2' if context.window_manager.hh_pack_ktx2 else 'ORIGINAL'
        col.separator()
        row = col.row(align=True)
        row.operator(HOVERHERE_OT_material_look.bl_idname, text="Procedural").look = 'procedural'
        row.operator(HOVERHERE_OT_material_look.bl_idname, text="Baked").look = 'baked'
        col.operator(HOVERHERE_OT_update_mechanics_frames.bl_idname, icon='ORIENTATION_GIMBAL')


def _menu_export(self, context):
    self.layout.operator(HOVERHERE_OT_pack_export.bl_idname, text="HoverHere Pack (.glb + manifest)")


CLASSES = (HOVERHERE_OT_pack_scan, HOVERHERE_OT_pack_export, HOVERHERE_OT_material_look,
           HOVERHERE_OT_update_mechanics_frames, HOVERHERE_PT_pack)


def register():
    for cls in CLASSES:
        bpy.utils.register_class(cls)
    bpy.types.WindowManager.hh_pack_ktx2 = bpy.props.BoolProperty(
        name="KTX2 Textures (~2 min)", default=True,
        description="Encode textures as KTX2 (takes about 2 minutes); off exports PNG/JPEG for fast test exports")
    bpy.types.TOPBAR_MT_file_export.append(_menu_export)


def unregister():
    bpy.types.TOPBAR_MT_file_export.remove(_menu_export)
    del bpy.types.WindowManager.hh_pack_ktx2
    for cls in reversed(CLASSES):
        bpy.utils.unregister_class(cls)
