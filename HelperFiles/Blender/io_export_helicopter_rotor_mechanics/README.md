
# Hover Here

## Description

This files export helicopter mainrotor and tailrotor 3d geometry files from Blender to "Hover Here, a Free RC Helicopter Simulator". 

## Status

The helicopter pack exporter (`HelperFiles/Blender/io_export_helicopter_pack/`, module `hh_mechanics.py`) replaced
these scripts: it writes the kinematics XML into the pack, OBJ parts are no longer needed. The target folders below
(`Assets/Helicopters_Available/...`) were removed with the scene helicopter models; the scripts are kept for reference.

## Path setup (historical)

Path of blender file and unity project has to be placed relative to each other as follows:

Source blender file:
**h:\Helikopter\ ..... UNITY\**Work\Helicopter\Logo600SE_V3\Tailrotor_Mechanics\LOGO600SE_V3_Tailrotor_Mechanics_000.blend
Target folder:
**h:\Helikopter\ ..... UNITY\**HoverHere\HoverHere\Assets\Helicopters_Available\Logo600SE_V3\3D_Tailrotor\

Source blender file:
**h:\Helikopter\ ..... UNITY\**Work\Helicopter\Logo600SE_V3\Tailrotor_Mechanics\LOGO600SE_V3_Mainrotor_Mechanics_000.blend
Target folder:
**h:\Helikopter\ ..... UNITY\**HoverHere\HoverHere\Assets\Helicopters_Available\Logo600SE_V3\3D_Mainrotor\


![Image missing](https://github.com/zulugithub/HoverHere/blob/master/HelperFiles/Blender/io_export_helicopter_rotor_mechanics/io_export_tailrotor_mechanics_2_hoverhere.png?raw=true "Title")

![Image missing](https://github.com/zulugithub/HoverHere/blob/master/HelperFiles/Blender/io_export_helicopter_rotor_mechanics/io_export_mainrotor_mechanics_2_hoverhere.png?raw=true "Title")




