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
## ASCII Text: http://patorjk.com/software/taag/#p=display&f=Slant&t=Import

##    Export helicopter 3d rotor mechanics model to 
##    "HoverHere a Free RC Helicopter Simulator" Unity project

## 2021.08.03 V1.00 Zulu
## 2026.12.18 V2.00 Zulu

#################################################################################
##    ____      ____    
##   /  _/___  / __/___ 
##   / // __ \/ /_/ __ \
## _/ // / / / __/ /_/ /
##/___/_/ /_/_/  \____/ 
##
#################################################################################
################################################################################
## EXPORT ARCHITECTURE & CRITICAL CODE AREAS (TAILROTOR / BLENDER 5.3.1)
################################################################################
##
## Overview:
##   Exports tail-rotor mechanics (.OBJ meshes + .XML kinematic parameters) for
##   the Unity "HoverHere" simulator using the same overall pipeline as the
##   main-rotor exporter:
##     1. Path & prefix resolution (TR_/MR_ lookup, stripped export names).
##     2. Coordinate-frame setup & optional origin/datum handling.
##     3. Geometry export via bpy.ops.wm.obj_export (per-part & collection).
##     4. XML parameter serialization for tail-rotor mechanics.
##
## Key Mechanisms:
##   - Naming helpers: rotor_name(), strip_rotor_prefix(), and
##     get_collection_by_name() normalize scene/collection lookups while keeping
##     exported filenames free of rotor prefixes.
##   - Relative collection export: export_model_relative_to_empty_as_obj()
##     evaluates meshes relative to TR_Empty_O (preferring temporary depsgraph
##     copies/objects removed after export rather than mutating live instances).
##   - Part export: parent2empty_and_export_part() /
##     export_rotor_mechanics_as_obj() temporarily align the target TR_Empty_Axes_*
##     helper to reference_orientation for bpy.ops.wm.obj_export and restore its
##     transform afterward.
##   - Coordinate frames: tail-rotor axis helpers and XML matrices are derived
##     from the TR_Empty_* reference points and orientations.
##
## Critical Areas to Watch:
##   - Shared mesh mutation: any apply_transfrom() or in-place mesh edit on
##     linked duplicates (users > 1) affects all instances unless isolated to
##     temporary data-blocks.
##   - Parenting side effects: parent_set() in part-export helpers can leave
##     modified matrix_parent_inverse offsets on live objects if not scoped or
##     cleaned up.
##   - Operator/context coupling: bpy.ops.object.* and bpy.ops.wm.obj_export
##     depend on active object, selection, and view-layer updates.
##   - Datum & shift consistency: if TR_Empty_O is shifted or rotated relative
##     to the world frame, verify both relative .OBJ exports and XML fields that
##     expect hub-relative vs. fuselage/world coordinates.
##   - Output paths & file handles: confirm XML/log files are written to the
##     intended directory and closed in a finally block on error.
##
################################################################################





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
from bpy.types import Operator
import mathutils
import math 
from mathutils import Matrix
#################################################################################

ROTOR_PREFIX = "TR_"

def strip_rotor_prefix(name):
    if name.startswith("MR_") or name.startswith("TR_"):
        return name[3:]
    return name

def rotor_name(name):
    if name.startswith("MR_") or name.startswith("TR_"):
        return name
    return ROTOR_PREFIX + name

def get_collection_by_name(collection_name):
    if collection_name in bpy.data.collections:
        return bpy.data.collections[collection_name]
    prefixed = rotor_name(collection_name)
    if prefixed in bpy.data.collections:
        return bpy.data.collections[prefixed]
    return None







################################################################################
## XML
################################################################################
def xml_write_scalar_1x1_as_1x1(xml_file, scalar_1x1, element_name):
    xml_file.write('  <'+element_name+'>' + str(scalar_1x1)  +  '</'+element_name+'>' + '\n')

def xml_write_vector_1x3_as_1x3(xml_file, vector_1x3, element_name):
    xml_file.write('  <'+element_name+'>'+ '\n')
    xml_file.write('   <x>'+  str(vector_1x3[0])  + '</x>' + '\n')
    xml_file.write('   <y>'+  str(vector_1x3[1])  + '</y>' + '\n')
    xml_file.write('   <z>'+  str(vector_1x3[2])  + '</z>' + '\n')
    xml_file.write('  </'+element_name+'>' + '\n')
    
def xml_write_matrix_3x3_as_1x9(xml_file, matrix_3x3, element_name):
    xml_file.write('  <'+element_name+'>' + '  <!-- row-major order -->'  +'\n')
    xml_file.write('   <float>'+  str(matrix_3x3[0][0])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[0][1])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[0][2])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[1][0])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[1][1])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[1][2])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[2][0])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[2][1])  + '</float>' + '\n')
    xml_file.write('   <float>'+  str(matrix_3x3[2][2])  + '</float>' + '\n')
    xml_file.write('  </'+element_name+'>' + '\n')

################################################################################
    



###############################################################################  
## EXPORT functionality: export objects
###############################################################################  
def export_objects():

    ######################################################################################
    #target_folder_relative = '//..//..//HoverHere_//Assets//Helicopters_Available//'
    #target_folder_relative = '\\HoverHere\\HoverHere\\Assets\\Helicopters_Available'
    #target_folder_relative = '\\HoverHere\\Git\\HoverHere\\Assets\\Helicopters_Available'
    target_folder_relative = '//..//..//..//HoverHere//Git//HoverHere//Assets//Helicopters_Available'
    scale = 1.0
    ######################################################################################

    ######################################################################################
    ## Get the folder name of this belnder file, because the folder name is and 
    ## has to be the same, as the helicopter's name in unity.
    ######################################################################################
    blend_dir = os.path.dirname(bpy.data.filepath)
    name_in_unity = os.path.basename(blend_dir)
    base_target_folder = os.path.normpath(bpy.path.abspath(target_folder_relative))
    target_folder = os.path.normpath(os.path.join(base_target_folder, name_in_unity))
    print(target_folder)
    ######################################################################################


    
    ######################################################################################
    ## batFINGER
    ## https://blender.stackexchange.com/questions/159538/how-to-apply-all-transformations-to-an-object-at-low-level
    ######################################################################################
    def apply_transfrom(ob):
        mb = ob.matrix_basis
        if hasattr(ob.data, "transform"):
            ob.data.transform(mb)
        for c in ob.children:
            c.matrix_local = mb @ c.matrix_local
            
        ob.matrix_basis.identity()
    ######################################################################################


    ######################################################################################
    ## function to export obj file
    ######################################################################################
    def export_model_as_obj(collection_name, folder_name, object_name, scale):
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        
        ## check, if collection exists
        col = get_collection_by_name(collection_name)
                
        if col is not None:	
            ## select all objects of a collection 
            for obj in col.all_objects:
                apply_transfrom(obj)
                obj.select_set(True)
                
            if len(bpy.context.selected_objects): 
                clean_object_name = strip_rotor_prefix(object_name)
                target_file = os.path.join( target_folder +'\\3D_' + folder_name, name_in_unity + '_' + clean_object_name + '.obj')
                bpy.ops.wm.obj_export(filepath=target_file, check_existing=False, export_selected_objects=True, apply_modifiers=True, export_uv=True, export_normals=True, export_materials=True, global_scale=scale, path_mode='AUTO', forward_axis='Z', up_axis='Y')
    ######################################################################################
    
    
    
    
    ######################################################################################
    ## function to export obj file
    ######################################################################################
    def export_model_relative_to_empty_as_obj(collection_name, folder_name, object_name, empty_name, scale):
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        
        ## check, if collection exists
        col = get_collection_by_name(collection_name)
                
        if col is not None:
            scene_empty_name = rotor_name(empty_name)
        
            ## check, if name exists
            exists = False
            for ob in bpy.context.scene.objects:
                if ob.name == scene_empty_name:
                    exists = True
                    
            if exists:
                
                ## select all objects of a collection and also transform objects relative to empty
                saved_states = []
                empty_ob = bpy.data.objects[scene_empty_name]
                empty_inv = empty_ob.matrix_world.inverted()

                for object in col.all_objects:
                    orig_data = object.data
                    temp_data = None
                    if orig_data is not None and hasattr(orig_data, "copy") and object.type == 'MESH':
                        temp_data = orig_data.copy()
                        object.data = temp_data

                    saved_states.append((
                        object,
                        orig_data,
                        temp_data,
                        object.matrix_world.copy(),
                        object.rotation_mode,
                    ))

                    # Transform into Empty_O's local space without mutating shared mesh instances
                    rel_matrix = empty_inv @ object.matrix_world
                    object.matrix_world = rel_matrix
                    object.select_set(True)

                if len(bpy.context.selected_objects):
                    clean_object_name = strip_rotor_prefix(object_name)
                    target_file = os.path.join(target_folder + '\\3D_' + folder_name, name_in_unity + '_' + clean_object_name + '.obj')
                    bpy.ops.wm.obj_export(filepath=target_file, check_existing=False, export_selected_objects=True, apply_modifiers=True, export_uv=True, export_normals=True, export_materials=True, global_scale=scale, path_mode='AUTO', forward_axis='Y', up_axis='NEGATIVE_Z')

                ## restore original datablocks, transforms, and rotation modes
                for object, orig_data, temp_data, orig_matrix, orig_rot_mode in saved_states:
                    if orig_data is not None and object.data is not orig_data:
                        object.data = orig_data
                    if temp_data is not None and temp_data.users == 0:
                        bpy.data.meshes.remove(temp_data)
                    object.matrix_world = orig_matrix
                    object.rotation_mode = orig_rot_mode

                    
    ######################################################################################
    


 
    ######################################################################################
    ## function to export obj file (must be parented to a Empty)
    ######################################################################################
    def export_rotor_mechanics_as_obj(collection_name, folder_name, object_name, empty_name, scale, ascii_file):
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        
        ## check, if collection exists
        col = get_collection_by_name(collection_name)

        if col is not None:	
            scene_empty_name = rotor_name(empty_name)
        
            ## check, if name exists
            exists = False
            for ob in bpy.context.scene.objects:
                if ob.name == scene_empty_name:
                    exists = True

            if exists:
                # get the object
                object = bpy.data.objects[scene_empty_name]
                object.select_set(True)
                
                # store the current location
                save_location = object.location.copy()
                #save_rotation_euler = object.rotation_euler.copy()
                save_rotation_quaternion = object.matrix_world.to_quaternion().copy()
                
                # coordiante system in blender is different to unity, therefore empty is not rotated to [1,0,0,0], but to [0.707 0.707 0 0]
                reference_orientation = mathutils.Quaternion((0.7071068286895752, 0.7071068286895752, 0.0, 0.0)).copy()
                #difference_orientation = object.matrix_world.to_quaternion().rotation_difference(reference_orientation)
                difference_orientation = reference_orientation.rotation_difference(object.matrix_world.to_quaternion()).copy()
                
                # to_euler() function uses blender's space fixed (extrinsic), right handed x-y-z rotation (S123r)
                # ascii_file.writelines([scene_empty_name + '\n'])
                #ascii_file.writelines(['location, coordiante system blender, right handed, scale 1.0: ' + str(object.location.x) + '    ' + str(object.location.y) + '    ' + str(object.location.z) + '\n'])
                #scale_test = 0.2 # 0.01132
                #ascii_file.writelines(['location, coordiante system untiy, left handed, scale ' + str(scale_test) + ': ' + str(object.location.x*scale_test) + '    ' + str(object.location.z*scale_test) + '    ' + str(-object.location.y*scale_test) + '\n'])
                #ascii_file.writelines(['location, coordiante system untiy, left handed, scale ' + str(1) + ': ' + str(object.location.x*1) + '    ' + str(object.location.z*1) + '    ' + str(-object.location.y*1) + '\n'])
                #ascii_file.writelines(['orientation blenders euler space-fixed xyz, rad: ' + str(difference_orientation.to_euler('XYZ').x) + '    ' + str(difference_orientation.to_euler('XYZ').y) + '    ' + str(difference_orientation.to_euler('XYZ').z) + '\n'])
                #ascii_file.writelines(['orientation blenders euler space-fixed xyz, deg: ' + str(difference_orientation.to_euler('XYZ').x*(180/math.pi)) + '    ' + str(difference_orientation.to_euler('XYZ').y*(180/math.pi)) + '    ' + str(difference_orientation.to_euler('XYZ').z*(180/math.pi)) + '\n'])
                #ascii_file.writelines(['\n'])
                
                # adding adjustment values to the property
                object.location = mathutils.Vector((0.0, 0.0, 0.0))
                object.rotation_mode = 'QUATERNION'
                object.rotation_quaternion = reference_orientation
                
                ## select all objects of a collection 
                #for obj in col.all_objects:
                #    obj.select_set(True)
                
                ## select all chilren objects of empty
                for obj in bpy.data.objects[scene_empty_name].children:
                    obj.select_set(True)
                                    
                object.select_set(True)
                
                clean_object_name = strip_rotor_prefix(object_name)
                out_dir = os.path.normpath(os.path.join(target_folder, '3D_' + folder_name))
                os.makedirs(out_dir, exist_ok=True)
                target_file = os.path.normpath(
                    os.path.join(out_dir, name_in_unity + '_' + folder_name + '_' + clean_object_name + '.obj')
                )
                bpy.ops.wm.obj_export(filepath=target_file, check_existing=False, export_selected_objects=True, apply_modifiers=True, export_uv=True, export_normals=True, export_materials=True, global_scale=scale, path_mode='AUTO', forward_axis='Z', up_axis='Y')
                          
                # restore 
                object.location = save_location
                object.rotation_quaternion = save_rotation_quaternion
                object.rotation_mode = 'XYZ'
    ######################################################################################





    ###############################################################################  
    ## the coordinate systems are set up the way, that they are compatible to unitys "Quaternion.LookRotation()"
    ###############################################################################  
    def create_coordinate_system_from_points(par_blades_count):
                
        # servo arms from A to B
        B = bpy.context.scene.objects[rotor_name("Empty_B")].location   ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))    
        A = bpy.context.scene.objects[rotor_name("Empty_A")].location   ## point in global system (origin)
        A0 = bpy.context.scene.objects[rotor_name("Empty_A0")].location ## creates with Empty_A normal n_{Servo}
        bpy.context.scene.objects[rotor_name("Empty_Axes_A")].matrix_world = create_coordinate_system(B,A,A0)
        print((B-A).length)
          
        # connection rod from B to C
        K = bpy.context.scene.objects[rotor_name("Empty_K")].location   ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))    
        B = bpy.context.scene.objects[rotor_name("Empty_B")].location   ## point in global system (origin)
        C = bpy.context.scene.objects[rotor_name("Empty_C")].location   ## creates with Empty_B normal n  
        bpy.context.scene.objects[rotor_name("Empty_Axes_B")].matrix_world = create_coordinate_system(K,B,C)
        print((C-B).length)
        
        # tail rotor lever from D to C
        C = bpy.context.scene.objects[rotor_name("Empty_C")].location   ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))    
        D = bpy.context.scene.objects[rotor_name("Empty_D")].location   ## point in global system (origin)
        D0 = bpy.context.scene.objects[rotor_name("Empty_D0")].location ## creates with Empty_D normal as rotation axis for lever
        bpy.context.scene.objects[rotor_name("Empty_Axes_D")].matrix_world = create_coordinate_system(C,D,D0)
        print((D-C).length)
        
        # tail rotor sleeve from J to F   (stationary)
        F = bpy.context.scene.objects[rotor_name("Empty_F")].location   ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))    
        K = bpy.context.scene.objects[rotor_name("Empty_K")].location   ## point in global system (origin)
        nK = mathutils.Vector([0.0, 1.0, 0.0])              ## normal will define z-axis 
        bpy.context.scene.objects[rotor_name("Empty_Axes_K")].matrix_world = create_coordinate_system(F,K,(nK+K))  
        print((F-K).length)
        
        # tail rotor pitch plate from K to G  (rotating)
        G0 = bpy.context.scene.objects[rotor_name("Empty_G0")].location ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))    
        J = bpy.context.scene.objects[rotor_name("Empty_J")].location   ## point in global system (origin)
        nJ = mathutils.Vector([0.0, 1.0, 0.0])              ## normal will define z-axis 
        bpy.context.scene.objects[rotor_name("Empty_Axes_J")].matrix_world = create_coordinate_system(G0,J,(nJ+J))
        print((G0-J).length)
            

        for ii in range (0,par_blades_count):   
            # connection hinges from Gi to Hi
            Hi = bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location 
            Gi = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location
            Gi0 = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii)+"0")].location  
            bpy.context.scene.objects[rotor_name("Empty_Axes_G"+str(ii))].matrix_world = create_coordinate_system(Hi,Gi,Gi0)   
            print((Hi-Gi).length)
            
            # blades i
            Hi = bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location
            PR = bpy.context.scene.objects[rotor_name("Empty_PR")].location      ## origin 
            n_blade_i = mathutils.Matrix.Rotation(-ii*math.radians(360/par_blades_count), 3, 'Y') @ mathutils.Vector([1.0, 0.0, 0.0]) 
            bpy.context.scene.objects[rotor_name("Empty_Axes_Blade"+str(ii))].matrix_world = create_coordinate_system(Hi,PR,(n_blade_i+PR))   
            
    ################################################################################  
      
      
      
      
      
    ################################################################################
    ## 
    ################################################################################     
    def create_coordinate_system(M,Start,End):
                
        forward = -(End-Start) # but with negative sign -> at left handed system the z will show in direction of Start->End
        upward = (M-Start) # INFO: the direction "upward" will not be one of the new coordinate system axes, "forward" defines the new -z axis direction
        # build transforamtion matrix (see https://docs.unity3d.com/ScriptReference/Quaternion.LookRotation.html)
        # z = forward              
        # x = cross(upward, forward)
        # y = cross(z, x)
        matrix_ = mathutils.Matrix((  mathutils.Vector.cross(upward,forward).normalized(),     mathutils.Vector.cross(forward, mathutils.Vector.cross(upward,forward)).normalized(),    forward.normalized()  ))

        return mathutils.Matrix.Translation(Start) @ matrix_.to_4x4().transposed()
    ################################################################################



    ################################################################################
    ##
    ################################################################################
    def parent_3d_geometry_to_empty(name_child,name_parent):
        
        a = bpy.data.objects[rotor_name(name_parent)]
        b = bpy.data.objects[rotor_name(name_child)]

        bpy.ops.object.select_all(action='DESELECT') # deselect all object

        a.select_set(True)
        b.select_set(True)     # select the object for the 'parenting'

        bpy.context.view_layer.objects.active = a    # the active object will be the parent of all selected object

        bpy.ops.object.parent_set()
    ################################################################################



    ################################################################################
    ##
    ################################################################################
    def parent2empty_and_export_part(name_part, name_empty, par_scale, file_object):
        
        parent_3d_geometry_to_empty(name_part,name_empty)
        export_rotor_mechanics_as_obj('TAILROTOR_MECHANICS_EXPORT', 'Tailrotor', name_part, name_empty, par_scale, file_object)

    ################################################################################







    ################################################################################
    ## 3D object export (as .OBJ)
    ################################################################################
    print('########################################')
    par_blades_count = 2
    par_scale = 1
    textfile1 = 'rotor_mechanics_export_info.txt'
    ascii_file = open( os.path.dirname(bpy.data.filepath) + '\\' + textfile1 , 'w')
        
    ### correct position of servo arm coordiante system along servo's local z-axis, that xy-plane will go through B 
    #r_BO_O = bpy.context.scene.objects[rotor_name("Empty_B")].location
    #A_AO = bpy.data.objects[rotor_name("Empty_Axes_A")].matrix_world.to_quaternion().to_matrix() 
    #z = A_AO @ mathutils.Vector((0,0,1))
    #r_AO_O = bpy.data.objects[rotor_name("Empty_Axes_A")].location
    #correction_along_A_z = (r_AiO_O - r_BiO_O) @ z
    #bpy.data.objects[rotor_name("Empty_Axes_A")].location = r_AO_O - z.normalized()*correction_along_A_z
    #bpy.data.objects[rotor_name("Empty_A")].location = bpy.data.objects[rotor_name("Empty_Axes_A")].location
        
        
    create_coordinate_system_from_points(par_blades_count)
    
    parent2empty_and_export_part('Servoarm_BA','Empty_Axes_A',par_scale,ascii_file)
    parent2empty_and_export_part('Rod_CB','Empty_Axes_B',par_scale,ascii_file)
    parent2empty_and_export_part('Lever_D','Empty_Axes_D',par_scale,ascii_file)
    parent2empty_and_export_part('Sleeve_K','Empty_Axes_K',par_scale,ascii_file)
    parent2empty_and_export_part('Pitch_Plate_J','Empty_Axes_J',par_scale,ascii_file)

    for ii in range (0,par_blades_count):
        parent2empty_and_export_part('Hinge_H'+str(ii)+'G'+str(ii),'Empty_Axes_G'+str(ii)     ,par_scale,ascii_file)   
        parent2empty_and_export_part('Blade'+str(ii)              ,'Empty_Axes_Blade'+str(ii) ,par_scale,ascii_file)
   
    ##export_model_as_obj('TAILROTOR_MECHANICS_FIXED_EXPORT', 'Tailrotor', 'Tailrotor_Mechanics_Fixed', scale)  ###
    ##export_model_as_obj('TAILROTOR_MECHANICS_ROTATING_EXPORT', 'Tailrotor', 'Tailrotor_Mechanics_Rotating', scale)    ###
    export_model_relative_to_empty_as_obj('TAILROTOR_MECHANICS_FIXED_EXPORT', 'Tailrotor', 'Tailrotor_Mechanics_Fixed', 'Empty_O', scale)  ###
    export_model_relative_to_empty_as_obj('TAILROTOR_MECHANICS_ROTATING_EXPORT', 'Tailrotor', 'Tailrotor_Mechanics_Rotating', 'Empty_O', scale)    ###
    ################################################################################



    ################################################################################
    ## parameter export (as .XML)
    ################################################################################
    with open(   os.path.dirname(bpy.data.filepath) + '\\' +  name_in_unity +'_tailrotor_mechanics.xml'  , "w", encoding="utf-8") as file: 
        file.write('<?xml version="1.0"?>' + '\n')
        file.write('<stru_tailrotor_mechanics xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">'+ '\n')  
        
        xml_write_scalar_1x1_as_1x1(file, par_blades_count , 'blades_count')
       
        reference_coordinate_system_O = bpy.data.objects[rotor_name("Empty_O")].matrix_world.to_quaternion()
       
        #save_r_KO_O = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ bpy.context.scene.objects[rotor_name("Empty_K")].location
        #xml_write_vector_1x3_as_1x3(file, save_r_KO_O , 'r_KO_O')
        
        file.write('<limb_stationary>' + '\n')
        file.write('<!-- ############## STATIONARY LIMB ' + str(ii) + ' ############## -->' + '\n')
        #file.write(' <stru_limb_stationary>' + '\n')
        file.write(' <parameter>' + '\n')
        
        save_A_OLA         = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_A")].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
        save_r_AO_O        = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_A")].location - bpy.context.scene.objects[rotor_name("Empty_O")].location)
        save_r_BA_LA       = (bpy.data.objects[rotor_name("Empty_Axes_A")].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_B")].location - bpy.context.scene.objects[rotor_name("Empty_A")].location) ## TODO transposed???
        save_A_OLD         = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_D")].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
        save_r_DO_O        = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_D")].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) 
        save_r_CD_LD       = (bpy.data.objects[rotor_name("Empty_Axes_D")].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_C")].location - bpy.context.scene.objects[rotor_name("Empty_D")].location) ## TODO transposed???
        save_r_ED_LD       = (bpy.data.objects[rotor_name("Empty_Axes_D")].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_E")].location - bpy.context.scene.objects[rotor_name("Empty_D")].location) ## TODO transposed???
        save_A_OLK         = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_K")].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
        save_r_KO_O        = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_K")].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) 
        save_l_BA          = (bpy.context.scene.objects[rotor_name("Empty_B")].location - bpy.context.scene.objects[rotor_name("Empty_A")].location).length
        save_l_CB          = (bpy.context.scene.objects[rotor_name("Empty_C")].location - bpy.context.scene.objects[rotor_name("Empty_B")].location).length
        save_l_CD          = (bpy.context.scene.objects[rotor_name("Empty_C")].location - bpy.context.scene.objects[rotor_name("Empty_D")].location).length
        save_l_ED          = (bpy.context.scene.objects[rotor_name("Empty_E")].location - bpy.context.scene.objects[rotor_name("Empty_D")].location).length
        
        xml_write_matrix_3x3_as_1x9(file, save_A_OLA, 'A_OLA')
        xml_write_vector_1x3_as_1x3(file, save_r_AO_O, 'r_AO_O')
        xml_write_vector_1x3_as_1x3(file, save_r_BA_LA, 'r_BA_LA') # "LA": local coordinate system of servo
        xml_write_matrix_3x3_as_1x9(file, save_A_OLD, 'A_OLD')
        xml_write_vector_1x3_as_1x3(file, save_r_DO_O, 'r_DO_O')
        xml_write_vector_1x3_as_1x3(file, save_r_CD_LD, 'r_CD_LD') # "LD": local coordinate system of lever
        xml_write_vector_1x3_as_1x3(file, save_r_ED_LD, 'r_ED_LD') # "LD": local coordinate system of lever 
        xml_write_matrix_3x3_as_1x9(file, save_A_OLK, 'A_OLK')
        xml_write_vector_1x3_as_1x3(file, save_r_KO_O, 'r_KO_O')  
        xml_write_scalar_1x1_as_1x1(file, save_l_BA, 'l_BA')
        xml_write_scalar_1x1_as_1x1(file, save_l_CB, 'l_CB')
        xml_write_scalar_1x1_as_1x1(file, save_l_CD, 'l_CD')
        xml_write_scalar_1x1_as_1x1(file, save_l_ED, 'l_ED')
        
        file.write(' </parameter>' + '\n')
        #file.write(' </stru_limb_stationary>' + '\n')
        
        file.write('</limb_stationary>' + '\n')
        file.write('<!-- ############## -->' + '\n')
        file.write('<limb_rotating>' + '\n')
        for ii in range (0,2):
             file.write('<!-- ############## ROTATING LIMB ' + str(ii) + ' ############## -->' + '\n')
             file.write(' <stru_limb_rotating>' + '\n')
             file.write(' <parameter>' + '\n')
             save_A_OLJ         = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_J")].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
             save_r_JO_O        = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_J")].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) 
             save_r_GiJ_LJ      = (bpy.data.objects[rotor_name("Empty_Axes_J")].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_J")].location) ## TODO transposed???
             save_A_OLGi        = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_G"+str(ii))].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
             save_r_GiO_O       = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) 
             save_r_HiO_O       = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) 
             save_A_OLBi        = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_Blade"+str(ii))].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
             save_r_IiO_Bi      = (bpy.data.objects[rotor_name("Empty_Axes_Blade"+str(ii))].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_I"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_O")].location) ## TODO transposed???
             save_l_GiJ         = (bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_J")].location).length
             save_l_HiGi        = (bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location).length
             save_l_HiIi        = (bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_I"+str(ii))].location).length
             
             xml_write_matrix_3x3_as_1x9(file, save_A_OLJ, 'A_OLJ') 
             xml_write_vector_1x3_as_1x3(file, save_r_JO_O, 'r_JO_O')       
             xml_write_vector_1x3_as_1x3(file, save_r_GiJ_LJ, 'r_GiJ_LJ')
             xml_write_matrix_3x3_as_1x9(file, save_A_OLGi, 'A_OLGi') 
             xml_write_vector_1x3_as_1x3(file, save_r_GiO_O, 'r_GiO_O')
             xml_write_vector_1x3_as_1x3(file, save_r_HiO_O, 'r_HiO_O')
             xml_write_matrix_3x3_as_1x9(file, save_A_OLBi, 'A_OLBi')
             xml_write_vector_1x3_as_1x3(file, save_r_IiO_Bi, 'r_IiO_Bi') 
             xml_write_scalar_1x1_as_1x1(file, save_l_GiJ, 'l_GiJ')
             xml_write_scalar_1x1_as_1x1(file, save_l_HiGi, 'l_HiGi')
             xml_write_scalar_1x1_as_1x1(file, save_l_HiIi, 'l_HiIi')
                     
             file.write(' </parameter>' + '\n')
             file.write(' </stru_limb_rotating>' + '\n')
             
        file.write('</limb_rotating>' + '\n')
        file.write('</stru_tailrotor_mechanics>')
    ################################################################################
       
       
   
       
       
        

export_objects()

      
                
                
################################################################################
