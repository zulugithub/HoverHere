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
## EXPORT ARCHITECTURE & CRITICAL CODE AREAS (BLENDER 5.3.1 / HOVERHERE)
################################################################################
##
## Overview:
##   Exports main-rotor mechanics (.OBJ meshes + .XML kinematic parameters) for
##   the Unity "HoverHere" simulator in four stages:
##     1. Path & prefix resolution (MR_/TR_ lookup, stripped export names).
##     2. Temporary MR_Empty_O origin shift (unparented MR_ roots only).
##     3. Geometry export via bpy.ops.wm.obj_export (per-part & collection).
##     4. XML parameter serialization (<stru_mainrotor_mechanics>).
##
##   A try/finally guard closes ascii_file and reverses shift_mr_objects() so
##   the temporary translation offset is removed even if an error occurs.
##
## Key Mechanisms:
##   - Naming helpers: rotor_name(), strip_rotor_prefix(), and
##     get_collection_by_name() normalize scene access while keeping exported
##     filenames free of rotor prefixes.
##   - Relative collection export: export_model_relative_to_empty_as_obj()
##     evaluates each mesh via the depsgraph, bakes empty_inv @ src.matrix_world
##     into a temporary mesh copy, links temporary objects for export
##     (apply_modifiers=False), and deletes them in finally. This avoids
##     mutating instanced scene objects in place.
##   - Part export: parent2empty_and_export_part() calls parent_set() and
##     export_rotor_mechanics_as_obj(), which temporarily moves/rotates the
##     target Empty_Axes_* helper to reference_orientation and restores its
##     location, quaternion, and rotation_mode after exporting.
##   - Coordinate frames: create_coordinate_system_from_points() and
##     create_coordinate_system() align servo frames and build Unity-compatible
##     bases; the XML writer uses Empty_O as the reference quaternion.
##
## Critical Areas to Watch:
##   - Shared mesh mutation: apply_transfrom() mutates ob.data in place for
##     single-user meshes and skips baking matrix_basis on linked instances
##     (users > 1), so unapplied instance transforms are not baked in
##     export_model_as_obj().
##   - Parenting side effects: parent_3d_geometry_to_empty() modifies live
##     parenting and matrix_parent_inverse during the loop; finally only
##     undoes shift_mr_objects(), not hierarchy edits.
##   - Operator/context coupling: bpy.ops.object.* and bpy.ops.wm.obj_export
##     depend on active object, selection, and view-layer state (sensitive to
##     hidden/locked collections or headless runs).
##   - Translation-only shift: shift_mr_objects() does not counter-rotate
##     MR_Empty_O; non-identity Empty_O rotation can diverge from relative
##     matrix math or XML expectations.
##   - XML datum & loop bounds: several XML fields (e.g., r_KO_O, r_AiO_O,
##     r_EiO_O, l_EiO, r_FiO_O) read raw locations without subtracting Empty_O,
##     and limb/driver loops use hardcoded counts (3 and 2).
##   - Output paths & unused handle: XML and ascii_file are written next to the
##     .blend file rather than target_folder, and ascii_file is opened without
##     active writes.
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
#################################################################################

ROTOR_PREFIX = "MR_"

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
    ## Temporarily shift MR_ root objects so MR_Empty_O sits at world origin (0,0,0)
    ######################################################################################
    def shift_mr_objects(offset):
        if offset.length == 0.0:
            return
        for ob in bpy.data.objects:
            # Only shift unparented MR_ objects so parented children inherit the offset once
            if ob.name.startswith("MR_") and ob.parent is None:
                ob.location = ob.location + offset
        bpy.context.view_layer.update()
    ######################################################################################

    ######################################################################################
    ## batFINGER
    ## https://blender.stackexchange.com/questions/159538/how-to-apply-all-transformations-to-an-object-at-low-level
    ######################################################################################
    def apply_transfrom(ob):
        mb = ob.matrix_basis
        if hasattr(ob.data, "transform"):
            # Only bake into mesh data if single-user; linked instances share ob.data
            if getattr(ob.data, "users", 1) == 1:
                ob.data.transform(mb)
            else:
                for c in ob.children:
                    c.matrix_local = mb @ c.matrix_local
                ob.matrix_basis.identity()
                return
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
                out_dir = os.path.normpath(os.path.join(target_folder, '3D_' + folder_name))
                os.makedirs(out_dir, exist_ok=True)
                target_file = os.path.normpath(os.path.join(out_dir, name_in_unity + '_' + clean_object_name + '.obj'))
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
                temp_objs = []
                empty_ob = bpy.data.objects[scene_empty_name]
                empty_inv = empty_ob.matrix_world.inverted()
                depsgraph = bpy.context.evaluated_depsgraph_get()

                for src in col.all_objects:
                    if src.type != 'MESH' or src.data is None:
                        continue
                    eval_ob = src.evaluated_get(depsgraph)
                    mesh_tmp = bpy.data.meshes.new_from_object(eval_ob)
                    mesh_tmp.transform(empty_inv @ src.matrix_world)
                    ob_tmp = bpy.data.objects.new(src.name + "_TMP_EXPORT", mesh_tmp)
                    bpy.context.collection.objects.link(ob_tmp)
                    ob_tmp.select_set(True)
                    temp_objs.append((ob_tmp, mesh_tmp))

                try:
                    if temp_objs:
                        clean_object_name = strip_rotor_prefix(object_name)
                        out_dir = os.path.normpath(os.path.join(target_folder, '3D_' + folder_name))
                        os.makedirs(out_dir, exist_ok=True)
                        target_file = os.path.normpath(os.path.join(out_dir, name_in_unity + '_' + clean_object_name + '.obj'))
                        bpy.ops.wm.obj_export(
                            filepath=target_file,
                            check_existing=False,
                            export_selected_objects=True,
                            apply_modifiers=False,
                            export_uv=True,
                            export_normals=True,
                            export_materials=True,
                            global_scale=scale,
                            path_mode='AUTO',
                            forward_axis='Y',
                            up_axis='NEGATIVE_Z',
                        )
                finally:
                    bpy.ops.object.select_all(action='DESELECT')
                    for ob_tmp, mesh_tmp in temp_objs:
                        bpy.data.objects.remove(ob_tmp, do_unlink=True)
                        if mesh_tmp.users == 0:
                            bpy.data.meshes.remove(mesh_tmp)
                    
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
        
        # swashplate stationary
        C0 = bpy.context.scene.objects[rotor_name("Empty_C0")].location  ## point in global system (the resulting coordinate system's y-axis will NOT hit this point (or only in special case))
        Mj = bpy.context.scene.objects[rotor_name("Empty_K")].location   ## point in global system (origin)
        nj = mathutils.Vector([0.0, 0.0, 1.0])               ## direction in global system  
        bpy.context.scene.objects[rotor_name("Empty_Axes_Swashplate_Stationary")].matrix_world = create_coordinate_system(C0,Mj,(nj-Mj)) ## TODO should be (nj+Mj) ????
        
        # swashplate rotating
        D0 = bpy.context.scene.objects[rotor_name("Empty_D0")].location
        Mj = bpy.context.scene.objects[rotor_name("Empty_K")].location
        nj = mathutils.Vector([0.0, 0.0, 1.0])     
        bpy.context.scene.objects[rotor_name("Empty_Axes_Swashplate_Rotating")].matrix_world = create_coordinate_system(D0,Mj,(nj-Mj)) ## TODO should be (nj+Mj) ????
        
        for ii in range (0,3):
            # servo arms from Ai to Bi
            Bi = bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location    
            Ai = bpy.context.scene.objects[rotor_name("Empty_A"+str(ii))].location
            A0i = bpy.context.scene.objects[rotor_name("Empty_A"+str(ii)+"0")].location    ## creates with Empty_A i normal n_{Servoi}
            bpy.context.scene.objects[rotor_name("Empty_Axes_A"+str(ii))].matrix_world = create_coordinate_system(Bi,Ai,A0i)
            print((Bi-Ai).length)
              
            # connection rods from Bi to Ci
            Mj = bpy.context.scene.objects[rotor_name("Empty_K")].location
            Bi = bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location
            Ci = bpy.context.scene.objects[rotor_name("Empty_C"+str(ii))].location    
            bpy.context.scene.objects[rotor_name("Empty_Axes_B"+str(ii))].matrix_world = create_coordinate_system(Mj,Bi,Ci)
            print((Ci-Bi).length)
            
        for ii in range (0,par_blades_count):   
            # connection rods from Di to Ei
            Mj = bpy.context.scene.objects[rotor_name("Empty_K")].location
            Di = bpy.context.scene.objects[rotor_name("Empty_D"+str(ii))].location
            Ei = bpy.context.scene.objects[rotor_name("Empty_E"+str(ii))].location  
            bpy.context.scene.objects[rotor_name("Empty_Axes_D"+str(ii))].matrix_world = create_coordinate_system(Mj,Di,Ei)   
            print((Ei-Di).length)
            # blades i
            Ei = bpy.context.scene.objects[rotor_name("Empty_E"+str(ii))].location
            Bi = mathutils.Vector([0.0, 0.0, 0.0])
            n_blade_i = mathutils.Matrix.Rotation(-ii*math.radians(360/par_blades_count), 3, 'Z') @ mathutils.Vector([1.0, 0.0, 0.0]) 
            bpy.context.scene.objects[rotor_name("Empty_Axes_Blade"+str(ii))].matrix_world = create_coordinate_system(Ei,Bi,n_blade_i)   
            
        ii=0
        Fi = bpy.context.scene.objects[rotor_name("Empty_F"+str(ii))].location
        Gi = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location
        n = mathutils.Vector([0.0, 1.0, 0.0])
        bpy.context.scene.objects[rotor_name("Empty_Axes_F"+str(ii))].matrix_world = create_coordinate_system(Gi,Fi,(n+Fi)) 
        Gi = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location
        Hi = bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location
        n = mathutils.Vector([0.0, 1.0, 0.0])
        bpy.context.scene.objects[rotor_name("Empty_Axes_G"+str(ii))].matrix_world = create_coordinate_system(Hi,Gi,(n+Gi))   
        
        ii=1
        Fi = bpy.context.scene.objects[rotor_name("Empty_F"+str(ii))].location
        Gi = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location
        n = mathutils.Vector([0.0, -1.0, 0.0])
        bpy.context.scene.objects[rotor_name("Empty_Axes_F"+str(ii))].matrix_world = create_coordinate_system(Gi,Fi,(n+Fi))  
        Gi = bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location
        Hi = bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location
        n = mathutils.Vector([0.0, -1.0, 0.0])
        bpy.context.scene.objects[rotor_name("Empty_Axes_G"+str(ii))].matrix_world = create_coordinate_system(Hi,Gi,(n+Gi)) 
    ################################################################################  
      
      
      
      
      
    ################################################################################
    ## 
    ################################################################################     
    def create_coordinate_system(M,Start,End):
                
        forward = -(End-Start) # but with negative sign -> at left handed system the z will show in direction of Start->End
        upward = (M-Start)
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
        export_rotor_mechanics_as_obj('MAINROTOR_MECHANICS_EXPORT', 'Mainrotor', name_part, name_empty, par_scale, file_object)

    ################################################################################







    ################################################################################
    ## 3D object export (as .OBJ)
    ################################################################################
    empty_o = bpy.data.objects.get(rotor_name("Empty_O"))
    shift_offset = -empty_o.matrix_world.translation.copy() if empty_o is not None else mathutils.Vector((0.0, 0.0, 0.0))
    shift_mr_objects(shift_offset)
    ascii_file = None

    try:
        print('########################################')
        par_blades_count = 2
        par_scale = 1
        textfile1 = 'mainrotor_mechanics_export_info.txt'
        ascii_file = open( os.path.dirname(bpy.data.filepath) + '\\' + textfile1 , 'w')
        
        for ii in range (0,3): 
            ## correct position of servo arm coordiante system along servo's local z-axis, that xy-plane will go through Bi
            r_BiO_O = bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location
            A_AiO = bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].matrix_world.to_quaternion().to_matrix() 
            z = A_AiO @ mathutils.Vector((0,0,1))
            r_AiO_O = bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].location
            correction_along_Ai_z = (r_AiO_O - r_BiO_O) @ z
            bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].location = r_AiO_O - z. normalized()*correction_along_Ai_z
            bpy.data.objects[rotor_name("Empty_A"+str(ii))].location = bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].location
            
        create_coordinate_system_from_points(par_blades_count)
        
        parent2empty_and_export_part('Rod_C0B0','Empty_Axes_B0',par_scale,ascii_file)
        parent2empty_and_export_part('Rod_C1B1','Empty_Axes_B1',par_scale,ascii_file)
        parent2empty_and_export_part('Rod_C2B2','Empty_Axes_B2',par_scale,ascii_file)

        parent2empty_and_export_part('Servoarm_B0A0','Empty_Axes_A0',par_scale,ascii_file)
        parent2empty_and_export_part('Servoarm_B1A1','Empty_Axes_A1',par_scale,ascii_file)
        parent2empty_and_export_part('Servoarm_B2A2','Empty_Axes_A2',par_scale,ascii_file)

        parent2empty_and_export_part('Swashpalte_Stationary','Empty_Axes_Swashplate_Stationary',par_scale,ascii_file)
        parent2empty_and_export_part('Swashpalte_Rotating','Empty_Axes_Swashplate_Rotating',par_scale,ascii_file)

        for ii in range (0,par_blades_count):   
            parent2empty_and_export_part('Rod_E'+str(ii)+'D'+str(ii),'Empty_Axes_D'+str(ii)    ,par_scale,ascii_file)
            parent2empty_and_export_part('Blade'+str(ii)            ,'Empty_Axes_Blade'+str(ii),par_scale,ascii_file)
       
        ##export_model_as_obj('MAINROTOR_MECHANICS_FIXED_EXPORT', 'Mainrotor', 'Mainrotor_Mechanics_Fixed', scale)
        ##export_model_as_obj('MAINROTOR_MECHANICS_ROTATING_EXPORT', 'Mainrotor', 'Mainrotor_Mechanics_Rotating', scale)   
        export_model_relative_to_empty_as_obj('MAINROTOR_MECHANICS_FIXED_EXPORT', 'Mainrotor', 'Mainrotor_Mechanics_Fixed', 'Empty_O', scale)  ###
        export_model_relative_to_empty_as_obj('MAINROTOR_MECHANICS_ROTATING_EXPORT', 'Mainrotor', 'Mainrotor_Mechanics_Rotating', 'Empty_O', scale)    ###

        parent2empty_and_export_part('Ball','Empty_Axes_Ball',par_scale,ascii_file)
       
        parent2empty_and_export_part('Swashplate_Driver_F0G0','Empty_Axes_F0',par_scale,ascii_file) 
        parent2empty_and_export_part('Swashplate_Driver_G0H0','Empty_Axes_G0',par_scale,ascii_file) 
        parent2empty_and_export_part('Swashplate_Driver_F1G1','Empty_Axes_F1',par_scale,ascii_file) 
        parent2empty_and_export_part('Swashplate_Driver_G1H1','Empty_Axes_G1',par_scale,ascii_file) 
        ################################################################################




        ################################################################################
        ## parameter export (as .XML)
        ################################################################################
        with open(   os.path.dirname(bpy.data.filepath) + '\\' +  name_in_unity +'_mainrotor_mechanics.xml'  , "w", encoding="utf-8") as file: 
            file.write('<?xml version="1.0"?>' + '\n')
            file.write('<stru_mainrotor_mechanics xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">'+ '\n')  
            reference_coordinate_system_O = bpy.data.objects[rotor_name("Empty_O")].matrix_world.to_quaternion()
            xml_write_scalar_1x1_as_1x1(file, par_blades_count , 'blades_count')
            save_r_KO_O = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ bpy.context.scene.objects[rotor_name("Empty_K")].location
            xml_write_vector_1x3_as_1x3(file, save_r_KO_O , 'r_KO_O')
            file.write('<limb_stationary>' + '\n')
            for ii in range (0,3):
                file.write('<!-- ############## STATIONARY LIMB ' + str(ii) + ' ############## -->' + '\n')
                file.write(' <stru_limb_stationary>' + '\n')
                file.write(' <parameter>' + '\n')
                save_A_OLAi         = mathutils.Quaternion(reference_coordinate_system_O).rotation_difference(bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].matrix_world.to_quaternion()).to_matrix() # get rotation matrix A_RL (local --> reference) relative to reference coordinate system
                save_r_AiO_O        = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ bpy.context.scene.objects[rotor_name("Empty_A"+str(ii))].location 
                save_r_BiAi_LAi     = (bpy.data.objects[rotor_name("Empty_Axes_A"+str(ii))].matrix_world.to_quaternion()).to_matrix().transposed()  @ (bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_A"+str(ii))].location) ## TODO transposed???
                save_r_CiK_LK       = mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_C"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_K")].location)
                save_l_BiAi         = (bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_A"+str(ii))].location).length
                save_l_CiBi         = (bpy.context.scene.objects[rotor_name("Empty_C"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_B"+str(ii))].location).length
                xml_write_matrix_3x3_as_1x9(file, save_A_OLAi, 'A_OLAi')
                xml_write_vector_1x3_as_1x3(file, save_r_AiO_O, 'r_AiO_O')
                xml_write_vector_1x3_as_1x3(file, save_r_BiAi_LAi, 'r_BiAi_LAi') # "LAi": local coordinate system of servo-i
                xml_write_vector_1x3_as_1x3(file, save_r_CiK_LK, 'r_CiK_LK') # "LC": local coordinate system of stationary swashpalte == O == R
                xml_write_scalar_1x1_as_1x1(file, save_l_BiAi, 'l_BiAi')
                xml_write_scalar_1x1_as_1x1(file, save_l_CiBi, 'l_CiBi')
                file.write(' </parameter>' + '\n')
                file.write(' </stru_limb_stationary>' + '\n')
            file.write('</limb_stationary>' + '\n')
            file.write('<!-- ############## -->' + '\n')
            file.write('<limb_rotating>' + '\n')
            for ii in range (0,2):
                 file.write('<!-- ############## ROTATING LIMB ' + str(ii) + ' ############## -->' + '\n')
                 file.write(' <stru_limb_rotating>' + '\n')
                 file.write(' <parameter>' + '\n')
                 save_r_DiJ_LJ      =  mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_D"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_K")].location)
                 save_r_EiO_O       =  mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_E"+str(ii))].location)
                 save_l_DiJ         = (bpy.context.scene.objects[rotor_name("Empty_D"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_J")].location).length
                 save_l_EiDi        = (bpy.context.scene.objects[rotor_name("Empty_E"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_D"+str(ii))].location).length
                 save_l_EiO         = (bpy.context.scene.objects[rotor_name("Empty_E"+str(ii))].location).length
                 xml_write_vector_1x3_as_1x3(file, save_r_DiJ_LJ, 'r_DiJ_LJ')
                 xml_write_vector_1x3_as_1x3(file, save_r_EiO_O, 'r_EiO_O')
                 xml_write_scalar_1x1_as_1x1(file, save_l_DiJ, 'l_DiJ')
                 xml_write_scalar_1x1_as_1x1(file, save_l_EiDi, 'l_EiDi')
                 xml_write_scalar_1x1_as_1x1(file, save_l_EiO, 'l_EiO')
                 file.write(' </parameter>' + '\n')
                 file.write(' </stru_limb_rotating>' + '\n')
            file.write('</limb_rotating>' + '\n')
            file.write('<!-- ############## -->' + '\n')
            file.write('<driver_rotating>' + '\n')
            for ii in range (0,2):
                 file.write('<!-- ############## ROTATING SWAHPLATE DRIVE ' + str(ii) + ' ############## -->' + '\n')
                 file.write(' <stru_driver_rotating>' + '\n')
                 file.write(' <parameter>' + '\n')
                 save_r_F1O_O      =  mathutils.Quaternion(reference_coordinate_system_O).to_matrix().transposed() @ (bpy.context.scene.objects[rotor_name("Empty_F"+str(ii))].location)
                 save_l_G1F1       = (bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_F"+str(ii))].location).length      
                 save_l_H1G1       = (bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_G"+str(ii))].location).length
                 save_l_H1J        = (bpy.context.scene.objects[rotor_name("Empty_H"+str(ii))].location - bpy.context.scene.objects[rotor_name("Empty_J")].location).length
                 xml_write_vector_1x3_as_1x3(file, save_r_F1O_O, 'r_FiO_O')
                 xml_write_scalar_1x1_as_1x1(file, save_l_G1F1, 'l_GiFi')
                 xml_write_scalar_1x1_as_1x1(file, save_l_H1G1, 'l_HiGi')
                 xml_write_scalar_1x1_as_1x1(file, save_l_H1J, 'l_HiJ')
                 file.write(' </parameter>' + '\n')
                 file.write(' </stru_driver_rotating>' + '\n')
            file.write('</driver_rotating>' + '\n')
            file.write('</stru_mainrotor_mechanics>')
        ################################################################################
    finally:
        if ascii_file is not None and not ascii_file.closed:
            ascii_file.close()
        shift_mr_objects(-shift_offset)
        

export_objects()

      
                
                
################################################################################
