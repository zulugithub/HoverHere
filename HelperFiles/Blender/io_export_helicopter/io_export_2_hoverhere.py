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
##  You should have received a copy of the GNU General Public License
##  along with this program; if not, write to the Free Software Foundation,
##  Inc., 51 Franklin Street, Fifth Floor, Boston, MA 02110-1301, USA.
##
## ##### END GPL LICENSE BLOCK #####
## ASCII Text: https://patorjk.com/software/taag/#p=display&f=Slant&t=Export&x=none&v=4&h=4&w=80&we=false

## Export helicopter 3d model to "Free RC Helicopter Simulator" Unity project

## 2020.11.13 V1.00 Zulu
## 2020.12.25 V1.01 
## 2021.04.18 V1.02
## 2021.09.12 V1.03
## 2022.06.25 V1.04
## 2023.05.18 V1.05 use new obj exporter
## 2024.04.05 V1.06 Blender 4.1
## 2026.12.16 V1.07 Blender 5.3 

#################################################################################
##    ____      ____    
##   /  _/___  / __/___ 
##   / // __ \/ /_/ __ \
## _/ // / / / __/ /_/ /
##/___/_/ /_/_/  \____/ 
##
#################################################################################
#################################################################################
## 
#################################################################################
bl_info = {
    "name": "Export Blender Helicopter Model to HoverHere",
    "author": "Zulu",
    "version": (1, 0, 7),
    "blender": (5, 3, 0),
    "location": "File > Export > HoverHere",
    "description": "Export helicopter models to HoverHere Unity project",
    "category": "Import-Export",
}
#################################################################################





#################################################################################
##    ____                           __ 
##   /  _/___ ___  ____  ____  _____/ /_
##   / // __ `__ \/ __ \/ __ \/ ___/ __/
## _/ // / / / / / /_/ / /_/ / /  / /_  
##/___/_/ /_/ /_/ .___/\____/_/   \__/  
##             /_/       
##
#################################################################################
## 
#################################################################################
import bpy
import os
import math
import traceback
from pathlib import Path
from mathutils import Quaternion, Vector
from bpy.types import Operator
#################################################################################









#################################################################################
##    ______                      __ 
##   / ____/  ______  ____  _____/ /_
##  / __/ | |/_/ __ \/ __ \/ ___/ __/
## / /____>  </ /_/ / /_/ / /  / /_  
##/_____/_/|_/ .___/\____/_/   \__/  
##          /_/    
#################################################################################

#################################################################################
# CONFIGURATION
#################################################################################
UNITY_PROJECT_RELATIVE = Path("HoverHere") / "Git" / "HoverHere" / "Assets" / "Helicopters_Available"

EXPORT_SCALE = 1.0

# Retain original OBJ coordinate settings.
OBJ_FORWARD_AXIS = 'Z'
OBJ_UP_AXIS = 'Y'

FBX_FORWARD_AXIS = '-Z'
FBX_UP_AXIS = 'Y'

SETUP_COUNT = 9

#################################################################################
# GENERAL HELPERS
#################################################################################
def log(message):
    print("[HoverHere Export] " + str(message))


def get_helicopter_name():
    if not bpy.data.filepath:
        raise RuntimeError("Save the Blender file before exporting.")
    return Path(bpy.data.filepath).parent.name


def get_target_folder():
    blend_path = Path(bpy.data.filepath).resolve()
    if len(blend_path.parents) < 4:
        raise RuntimeError("Cannot determine Unity project root.")
    return blend_path.parents[3] / UNITY_PROJECT_RELATIVE / get_helicopter_name()


def ensure_directory(directory):
    directory = Path(directory)
    directory.mkdir(parents=True, exist_ok=True)
    return directory


def set_object_mode():
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')


def deselect_all_objects():
    set_object_mode()
    bpy.ops.object.select_all(action='DESELECT')


def get_collection(name):
    return bpy.data.collections.get(name)


def get_layer_collection(layer_collection, name):
    if layer_collection.name == name:
        return layer_collection

    for child in layer_collection.children:
        result = get_layer_collection(child, name)
        if result:
            return result

    return None


#################################################################################
# SAVE AND RESTORE SELECTION
#################################################################################
class ExportState:

    def __init__(self):
        self.selected = list(bpy.context.selected_objects)
        self.active = bpy.context.view_layer.objects.active
        self.layer = bpy.context.view_layer.active_layer_collection

    def restore(self):
        set_object_mode()
        bpy.ops.object.select_all(action='DESELECT')

        for obj in self.selected:
            if obj.name in bpy.context.view_layer.objects:
                try:
                    obj.select_set(True)
                except RuntimeError:
                    pass

        if self.active and self.active.name in bpy.context.view_layer.objects:
            bpy.context.view_layer.objects.active = self.active

        if self.layer:
            bpy.context.view_layer.active_layer_collection = self.layer
            

#################################################################################
# GLTF 2.0 EXPORT
#################################################################################
def export_gltf(filepath):
    bpy.ops.export_scene.gltf(
        filepath=str(filepath),
        export_format='GLB',
        use_selection=True
    )

#################################################################################
# OBJ EXPORT
#################################################################################
def export_obj(filepath, scale):
    bpy.ops.wm.obj_export(
        filepath=str(filepath), check_existing=False,
        forward_axis=OBJ_FORWARD_AXIS, up_axis=OBJ_UP_AXIS,
        global_scale=scale, apply_modifiers=True,
        export_eval_mode='DAG_EVAL_VIEWPORT',
        export_selected_objects=True,
        export_uv=True, export_normals=True,
        export_colors=False, export_materials=True,
        export_pbr_extensions=False, path_mode='AUTO',
        export_triangulated_mesh=False,
        export_curves_as_nurbs=False,
        export_object_groups=False,
        export_material_groups=True,
        export_vertex_groups=False,
        export_smooth_groups=False,
        smooth_group_bitflags=False
    )


def export_model_as_obj(collection_name, object_name, scale):
    collection = get_collection(collection_name)
    if collection is None:
        log("OBJ collection not found: " + collection_name)
        return False

    state = ExportState()
    try:
        deselect_all_objects()
        for obj in collection.all_objects:
            obj.select_set(True)
        if not bpy.context.selected_objects:
            log("Empty collection: " + collection_name)
            return False

        folder = ensure_directory(get_target_folder() / ("3D_" + object_name))
        filepath = folder / (get_helicopter_name() + "_" + object_name + ".obj")
        log("Exporting OBJ: " + str(filepath))
        export_obj(filepath, scale)
        log("OBJ export successful: " + object_name)
        return True

    except Exception as error:
        log("OBJ export failed: " + str(error))
        traceback.print_exc()
        return False

    finally:
        state.restore()


#################################################################################
# ROTOR EXPORT AND INFORMATION
#################################################################################
def export_rotor_as_obj(collection_name, folder_name, object_name, empty_name, scale, ascii_file):
    collection = get_collection(collection_name)
    if collection is None:
        log("Rotor collection not found: " + collection_name)
        return False

    obj = bpy.context.scene.objects.get(empty_name)
    if obj is None:
        log("Rotor Empty not found: " + empty_name)
        return False

    state = ExportState()
    original_matrix = obj.matrix_basis.copy()
    original_rotation_mode = obj.rotation_mode

    try:
        deselect_all_objects()

        reference = Quaternion((0.7071068286895752, 0.7071068286895752, 0.0, 0.0))
        world_orientation = obj.matrix_world.to_quaternion().copy()
        difference = reference.rotation_difference(world_orientation)
        location = obj.location.copy()

        # Write rotor location.
        ascii_file.write(empty_name + '\n')
        ascii_file.write("location, blender, right handed, scale 1.0: " + str(location.x) + "    " + str(location.y) + "    " + str(location.z) + '\n')
        ascii_file.write("location, unity, left handed, scale 0.2: " + str(location.x * 0.2) + "    " + str(location.z * 0.2) + "    " + str(-location.y * 0.2) + '\n')
        ascii_file.write("location, unity, left handed, scale 1.0: " + str(location.x) + "    " + str(location.z) + "    " + str(-location.y) + '\n')

        # Write rotor orientation.
        euler = difference.to_euler('XYZ')
        ascii_file.write("orientation blender euler space-fixed xyz, rad: " + str(euler.x) + "    " + str(euler.y) + "    " + str(euler.z) + '\n')
        ascii_file.write("orientation blender euler space-fixed xyz, deg: " + str(math.degrees(euler.x)) + "    " + str(math.degrees(euler.y)) + "    " + str(math.degrees(euler.z)) + '\n\n')

        # Temporarily adjust Empty for export.
        obj.rotation_mode = 'QUATERNION'
        obj.location = Vector((0.0, 0.0, 0.0))
        obj.rotation_quaternion = reference

        # Select collection objects and Empty.
        for child in collection.all_objects:
            child.select_set(True)
        obj.select_set(True)

        # Export OBJ.
        folder = ensure_directory(get_target_folder() / ("3D_" + folder_name))
        filepath = folder / (get_helicopter_name() + "_" + object_name + ".obj")
        log("Exporting rotor OBJ: " + str(filepath))
        export_obj(filepath, scale)
        log("Rotor export successful: " + object_name)
        return True

    except Exception as error:
        log("Rotor export failed: " + str(error))
        traceback.print_exc()
        return False

    finally:
        # Restore original Empty transform.
        obj.rotation_mode = original_rotation_mode
        obj.matrix_basis = original_matrix
        state.restore()


#################################################################################
# ROTOR GLTF EXPORT
#################################################################################
def export_rotor_as_gltf(collection_name, folder_name, object_name, empty_name, ascii_file):
    collection = get_collection(collection_name)

    if collection is None:
        log("Rotor glTF collection not found: " + collection_name)
        return False

    obj = bpy.context.scene.objects.get(empty_name)

    if obj is None:
        log("Rotor Empty not found: " + empty_name)
        return False

    state = ExportState()
    original_matrix = obj.matrix_basis.copy()
    original_rotation_mode = obj.rotation_mode

    try:
        deselect_all_objects()

        reference = Quaternion((0.7071068286895752, 0.7071068286895752, 0.0, 0.0))
        world_orientation = obj.matrix_world.to_quaternion().copy()
        difference = reference.rotation_difference(world_orientation)
        location = obj.location.copy()

        # Write rotor location.
        ascii_file.write(empty_name + '\n')
        ascii_file.write("location, blender, right handed, scale 1.0: " + str(location.x) + "    " + str(location.y) + "    " + str(location.z) + '\n')
        ascii_file.write("location, unity, left handed, scale 0.2: " + str(location.x * 0.2) + "    " + str(location.z * 0.2) + "    " + str(-location.y * 0.2) + '\n')
        ascii_file.write("location, unity, left handed, scale 1.0: " + str(location.x) + "    " + str(location.z) + "    " + str(-location.y) + '\n')

        euler = difference.to_euler('XYZ')
        ascii_file.write("orientation blender euler space-fixed xyz, rad: " + str(euler.x) + "    " + str(euler.y) + "    " + str(euler.z) + '\n')
        ascii_file.write("orientation blender euler space-fixed xyz, deg: " + str(math.degrees(euler.x)) + "    " + str(math.degrees(euler.y)) + "    " + str(math.degrees(euler.z)) + '\n\n')

        # Temporarily adjust Empty for export.
        obj.rotation_mode = 'QUATERNION'
        obj.location = Vector((0.0, 0.0, 0.0))
        obj.rotation_quaternion = reference

        # Select collection objects and Empty.
        for child in collection.all_objects:
            child.select_set(True)

        obj.select_set(True)

        # Export GLB.
        folder = ensure_directory(get_target_folder() / ("3D_" + folder_name))
        filepath = folder / (get_helicopter_name() + "_" + object_name + ".glb")

        log("Exporting GLB: " + str(filepath))
        export_gltf(filepath)
        log("GLB export successful: " + object_name)

        return True

    except Exception as error:
        log("GLB export failed: " + str(error))
        traceback.print_exc()
        return False

    finally:
        obj.rotation_mode = original_rotation_mode
        obj.matrix_basis = original_matrix
        state.restore()

#################################################################################
# FBX EXPORT
#################################################################################
def export_model_as_fbx(collection_name, object_name, scale):
    log("FBX export: " + object_name)
    collection = get_collection(collection_name)

    if collection is None:
        log("FBX collection not found: " + collection_name)
        return False

    layer = get_layer_collection(bpy.context.view_layer.layer_collection, collection_name)
    if layer is None or layer.exclude:
        log("Layer collection missing or excluded: " + collection_name)
        return False

    if not collection.all_objects:
        log("Empty FBX collection: " + collection_name)
        return False

    state = ExportState()
    try:
        set_object_mode()
        bpy.context.view_layer.active_layer_collection = layer

        relative_path = Path(object_name.lstrip("\\/"))
        filepath = (get_target_folder() / relative_path).resolve()
        ensure_directory(filepath.parent)

        bpy.ops.export_scene.fbx(
            filepath=str(filepath), check_existing=False,
            use_selection=False, use_active_collection=True,
            global_scale=scale, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_NONE',
            bake_space_transform=False,
            object_types={'ARMATURE', 'EMPTY', 'MESH', 'OTHER'},
            use_mesh_modifiers=True, use_mesh_modifiers_render=True,
            mesh_smooth_type='OFF', use_subsurf=False,
            use_mesh_edges=False, use_tspace=False,
            use_custom_props=False, add_leaf_bones=True,
            primary_bone_axis='Y', secondary_bone_axis='X',
            use_armature_deform_only=False, armature_nodetype='NULL',
            bake_anim=True, bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_actions=True,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0, bake_anim_simplify_factor=1.0,
            path_mode='STRIP', embed_textures=False,
            batch_mode='OFF', use_metadata=True,
            axis_forward=FBX_FORWARD_AXIS, axis_up=FBX_UP_AXIS
        )

        log("FBX export successful: " + str(filepath))
        return True

    except Exception as error:
        log("FBX export failed: " + str(error))
        traceback.print_exc()
        return False

    finally:
        state.restore()


#################################################################################
# MAIN HELICOPTER EXPORT
#################################################################################
def export_objects():
    name = get_helicopter_name()
    target = get_target_folder()
    ensure_directory(target)
    scale = EXPORT_SCALE

    log("=" * 60)
    log("Starting HoverHere export: " + name)
    log("Target: " + str(target))
    log("=" * 60)

    # Fuselage OBJ.
    export_model_as_obj('FUSELAGE_EXPORT', 'Fuselage', scale)

    # Rotor OBJ exports and information.
    info_file = Path(bpy.data.filepath).parent / 'rotor_export_info.txt'

    rotor_exports = [
        ('MAINROTOR_EXPORT',            'Mainrotor',    'Mainrotor',        'Empty_Mainrotor'),
        ('MAINGEAR_EXPORT',             'Maingear',     'Maingear',         'Empty_Maingear'),
        ('TAILROTOR_EXPORT',            'Tailrotor',    'Tailrotor',        'Empty_Tailrotor'),
        ('PROPELLER_EXPORT',            'Propeller',    'Propeller',        'Empty_Propeller'),
        ('MOTOR_EXPORT',                'Motor',        'Motor',            'Empty_Motor'),
    ]

    with open(info_file, 'w', encoding='utf-8') as file:
        file.write('Info: Blender rotation sequence is space-fixed 123 (S123), not body-fixed 123.\n\n')
        for collection, folder, obj_name, empty in rotor_exports:
            export_rotor_as_obj(collection, folder, obj_name, empty, scale, file)

    # Blur rotors: export as glTF 2.0 (GLB).
    blur_exports = [
        ('MAINROTOR_BLUR_EXPORT', 'Mainrotor', 'Mainrotor_Blur', 'Empty_Mainrotor_Blur'),
        ('TAILROTOR_BLUR_EXPORT', 'Tailrotor', 'Tailrotor_Blur', 'Empty_Tailrotor_Blur'),
        ('PROPELLER_BLUR_EXPORT', 'Propeller', 'Propeller_Blur', 'Empty_Propeller_Blur'),
    ]

    with open(info_file, 'a', encoding='utf-8') as file:
        for collection, folder, obj_name, empty in blur_exports:
            export_rotor_as_gltf( collection, folder, obj_name, empty, file )
			
    # Nine setup prefabs and door animations.
    for i in range(9):
        num = str(i).zfill(3)
        base = '\\Resources\\' + name + '_Setup_' + num + '\\Prefabs\\'
        export_model_as_fbx( 'SETUP_' + num + '_EXPORT', base + name + '_setup_' + num + '.fbx', scale )
        export_model_as_fbx( 'ANIMATION_DOORS_SETUP_' + num + '_EXPORT', base + name + '_setup_' + num + '_Doors_Animation.fbx', scale )

    # Wheel and skid animations.
    wheel_exports = [
        ('WHEEL_LEFT_EXPORT',               'Gear_Or_Skid_Animation_Left'),
        ('WHEEL_RIGHT_EXPORT',              'Gear_Or_Skid_Animation_Right'),
        ('WHEEL_STEERING_CENTER_EXPORT',    'Gear_Or_Support_Animation_Steering_Center'),
        ('WHEEL_STEERING_RIGHT_EXPORT',     'Gear_Or_Support_Animation_Steering_Right'),
        ('WHEEL_STEERING_LEFT_EXPORT',      'Gear_Or_Support_Animation_Steering_Left'),
        ('SKIDS_LEFT_EXPORT',               'Gear_Or_Skid_Animation_Left'),
        ('SKIDS_RIGHT_EXPORT',              'Gear_Or_Skid_Animation_Right'),
    ]

    for collection, suffix in wheel_exports:
        export_model_as_fbx( collection, '\\Animation\\' + name + '_' + suffix + '.fbx', scale )

    # Setup-specific skid, steering and special animations.
    for i in range(9):
        num = str(i).zfill(3)
        base = '\\Resources\\' + name + '_Setup_' + num + '\\Prefabs\\'

        exports = [
            ('SKIDS_LEFT_SETUP_',               '_Gear_Or_Skid_Animation_Left.fbx'),
            ('SKIDS_RIGHT_SETUP_',              '_Gear_Or_Skid_Animation_Right.fbx'),
            ('WHEEL_STEERING_CENTER_SETUP_',    '_Gear_Or_Support_Animation_Steering_Center.fbx'),
            ('ANIMATION_SPECIAL_SETUP_',        '_Special_Animation.fbx'),
        ]

        for prefix, suffix in exports:
            export_model_as_fbx( prefix + num + '_EXPORT', base + name + '_setup_' + num + suffix, scale )

    # General animations.
    general_exports = [
        ('ANIMATION_DOORS_EXPORT',  'Doors_Animation'),
        ('SPEED_BRAKE_EXPORT',      'Speed_Brake_Animation'),
        ('ANIMATION_PILOT_EXPORT',  'Pilot_Animation'),
    ]

    for collection, suffix in general_exports:
        export_model_as_fbx( collection, '\\Animation\\' + name + '_' + suffix + '.fbx', scale )

    log("=" * 60)
    log("HoverHere export finished: " + name)
    log("=" * 60)


#################################################################################
##    ______                      __     ________               
##   / ____/  ______  ____  _____/ /_   / ____/ /___ ___________
##  / __/ | |/_/ __ \/ __ \/ ___/ __/  / /   / / __ `/ ___/ ___/
## / /____>  </ /_/ / /_/ / /  / /_   / /___/ / /_/ (__  |__  ) 
##/_____/_/|_/ .___/\____/_/   \__/   \____/_/\__,_/____/____/  
##          /_/      
#################################################################################
# BLENDER OPERATOR
#################################################################################

class EXPORT_HOVER_HERE_OT_objects(Operator):
    """Export HoverHere helicopter objects"""

    bl_idname = "export_hover_here.objects"
    bl_label = "Export HoverHere Helicopter"
    bl_options = {'REGISTER', 'UNDO'}

    def execute(self, context):
        try:
            context.scene.frame_set(0)
            export_objects()
            self.report({'INFO'}, "HoverHere export finished. Check console.")
            return {'FINISHED'}

        except Exception as error:
            traceback.print_exc()
            self.report({'ERROR'}, "Export failed: " + str(error))
            return {'CANCELLED'}


#################################################################################
# MENU
#################################################################################
def export_hover_here_objects_button(self, context):
    self.layout.operator(
        EXPORT_HOVER_HERE_OT_objects.bl_idname,
        text="Export HoverHere Helicopter",
        icon='IMAGE_DATA'
    )
                  

#################################################################################
##    ____             _      __           
##   / __ \___  ____ _(_)____/ /____  _____
##  / /_/ / _ \/ __ `/ / ___/ __/ _ \/ ___/
## / _, _/  __/ /_/ / (__  ) /_/  __/ /    
##/_/ |_|\___/\__, /_/____/\__/\___/_/     
##           /____/     
#################################################################################
# REGISTRATION
#################################################################################
classes = (
    EXPORT_HOVER_HERE_OT_objects,
)

MENU_TAG = "hoverhere_export_menu"


def export_hover_here_objects_button(self, context):
    self.layout.operator(
        EXPORT_HOVER_HERE_OT_objects.bl_idname,
        text="Export HoverHere Helicopter",
        icon='IMAGE_DATA'
    )


def register():
    # Register operator.
    for cls in classes:
        try:
            bpy.utils.register_class(cls)
        except ValueError:
            pass

    # Store callback on bpy.types so it survives script re-execution.
    menu = bpy.types.TOPBAR_MT_file_export

    old_callback = getattr(bpy.types, MENU_TAG, None)

    if old_callback is not None:
        try:
            menu.remove(old_callback)
        except ValueError:
            pass

    # Store the new callback.
    setattr(bpy.types, MENU_TAG, export_hover_here_objects_button)

    # Add exactly one menu entry.
    menu.append(export_hover_here_objects_button)

    log("HoverHere exporter registered.")


def unregister():
    menu = bpy.types.TOPBAR_MT_file_export
    callback = getattr(bpy.types, MENU_TAG, None)

    if callback is not None:
        try:
            menu.remove(callback)
        except ValueError:
            pass

        delattr(bpy.types, MENU_TAG)

    for cls in reversed(classes):
        try:
            bpy.utils.unregister_class(cls)
        except (RuntimeError, ValueError):
            pass

    log("HoverHere exporter unregistered.")


if __name__ == "__main__":
    register()
