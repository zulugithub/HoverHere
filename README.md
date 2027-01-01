

# Hover Here, a Free RC Helicopter Simulator

![Alt text](https://github.com/zulugithub/HoverHere/blob/master/HoverHere/Assets/Images/SikorskyS61_3.jpg?raw=true "Title")

## Introduction

This Unity project is a simulator of RC controlled model helicopter. It is intended to be used for training purposes but also should give the interested reader through the open source code the insight how the helicopter dynamics can be modeled. Indeed the motivation for developing this project was the 

* curiosity about how the controller of a RC-helicopter works 
* and in a far future create a more realistic flight model with a less artificial/clean flight dynamics behavior then available games offer.

In focus is the authors RC helicopter LOGO 600 SE V3. It is possible to use several other helicopter models and to load different environments (Skymaps with collision objects). The environments are stored in the `\HoverHere\Assets\StreamingAssets\Skymaps\` folder and can always be changed. Helicopters are runtime packs (glTF model, parameters, textures, sounds) exported from Blender with the add-on in `HelperFiles\Blender\io_export_helicopter_pack\`; the format is described in `HelperFiles\HelicopterPack\HELICOPTER_PACK_SPEC.md`. Building a new helicopter does not require Unity.

**Due to limited space on git this repository contains only the LOGO 600 SE V3 pack (`\HoverHere\Assets\StreamingAssets\Helicopters\Logo600SE_V3\`). Further helicopter packs are placed into `StreamingAssets\Helicopters\` (built-in) or `Application.persistentDataPath\Helicopters\` (downloaded); the game lists every pack it finds there. The hierarchy object `Helicopters_Available` in `Main.unity` stays empty, its slots are created at start-up.**

## Physical Theories 

The physics related code is mostly oriented on following documents:

**Helicopter**

* [Unmanned Rotorcraft Systems](https://www.springer.com/de/book/9780857296344) - Chapter 6: Flight Dynamics Modeling
* [Autonomous Aerobatic Maneuvering of Miniature Helicopters](https://core.ac.uk/download/pdf/4385472.pdf) -  Chapter 3.4: Component forces and moments
* [Modelling and control of a hexarotor UAV](http://liu.diva-portal.org/smash/get/diva2:821251/FULLTEXT01.pdf) - Chapter 4.2: States, ...  Chapter 4.5: The complete non-linear dynamic mode
* [Study of helicopterroll control effectiveness criteria](https://ntrs.nasa.gov/archive/nasa/casi.ntrs.nasa.gov/19870015897.pdf) 

**Brushless Motor**

* [Modeling of DC Motor](http://ocw.nctu.edu.tw/course/dssi032/DSSI_2.pdf)  - Equation 2-14

**Unity**

* [Solving ODEs in Unity](https://joinerda.github.io/Solving-ODEs-in-Unity/) 


## Game Details

All parameter are stored in a large structure. The user can modify these and store copies in Unity's "Application.persistentDataPath". The parameter menu is built automatically from the parameter structure. That means changing the structure in c# does not require manual updating the UI.

Collisions are detected between the blades and the 3D collision object 'collision_object.obj' and they lead to resetting the model to the initial conditions. Therefore the built in routines from Unity are used. The detection runs with the frame rate.


## Code Details

The main coordinate system is a right-handed system, in contrast to Unity's left handed coordinate system. This makes transformations, and caution while using Unity's methods necessary.  

Following calculations are done in a separate thread with a high update frequency:

### Calculation Kernel 

The core of the code are the ordinary differential equations (ODE) of a rigid body, see [Phyiscs Readme](HoverHerePhysics/README.md). The use of quaternions for the orientations result in thirteen first order ODEs. Additional differential equations arise from the main rotor flapping dynamics, the dynamics of the rotating parts (brushless motor, shafts and blades) and from the control routines of the flybareless-, gyro and governor controllers. This results in sum in over 30 ODEs.

This coupled ordinary differential equations are solved with an explicit Runge�Kutta method which preserves the quaternion unit norm sufficiently.

While the rigid body dynamics equations are relative simple, the main difficulty is to describe the flightdynamics adequate in a realtime application.

Another challenge is to find the correct model parameter.

A simple contact detection routine detects collision between the landing skids (represented as points) and a 3D collision object 'collision_landing_object.obj' (represented as triangles). It is used to calculate the contact forces and torques during landing. Axis-aligned bounding boxes (AABB) are utilized to speed up the calculation. To avoid rare 'falling throug gaps problem' in the concave mesh every collision point has a copy close to it.

## Building and Contributing

This is the author's first Unity project, therefore thre is no claim to having found in every detail of the code the best solution. 

* Therefore critical reviews are welcome. 
* Also contributions to model the aerodynamics and air dynamics 
* sensor and flybareless controller detailing
* or in UI design are welcome.

To build this game you need at least a free version of Unity (https://store.unity.com/download). 
After downloading and installing Unity and the latest files from this repository you can open Unity Hub and browse for the project files. Opening the project the first time takes a while. Then you have to go to "File" -> "Open Scene" -> select "Scenes"-folder -> select "Main.unity" -> klick Open. To run the game in the Unity editor klick the "play" button in the top middle of the screen.

The latest release uses Unity 6000.5.6f1 / URP

The physics runs in a native library, `hoverhere.dll` (C++20, source in [HoverHerePhysics](HoverHerePhysics/README.md)). The built Windows x64 library is part of the repository (`HoverHere/Assets/Plugins/x86_64/hoverhere.dll`, no extra runtime needed), so opening the project and pressing play works without building anything. You only have to rebuild it after a change of the C++ code or of the parameter schema (`HoverHerePhysics/schema/parameters.yaml`); see the [Physics Readme](HoverHerePhysics/README.md#build-and-test). Close Unity before copying a new DLL, the Editor keeps the loaded one locked. If the DLL is missing or was built from another schema, the game shows a red error message and the physics does not run. Linux and macOS are not supported yet.

## VR Mode

Tested with Pimax 8K (RTX 3080 Ti) at 90Hz 
* PiTool: Native 90Hz, Fixed Foveated Rendering Maximum, Smarth Smoothing On, Vertical Sync Off
* OpenComposite Runtime (OpenXR): set to OpenComposite
* PimaxXR RUNTIME v0.4.4: default settings
* OpenXRToolkit 1.3.2: Default settings
* In Game OpenXR Toolit Menu (v1.3.2): Turbo mode (Experimantal) On
* In Game Parameter Simulation Graphic Quality VR: rotor_disk_complexity off, quality_setting_VR Very High
 
## Credits

Some of the code is based on different sources from the internet recherches. Please reffer to the links given in the soure code.

The pilot figure "Claudia" of the full-scale helicopters is made with [MakeHuman](http://www.makehumancommunity.org) (CC0).
Her jeans (`punkduck_female_tight_jeans`, [node 391](http://www.makehumancommunity.org/node/391)) and boots
(`punkduck_riding_boots`, [node 1566](http://www.makehumancommunity.org/node/1566)) are by punkduck, her earrings
(`elvs_twisty_hoops1`, [node 1442](http://www.makehumancommunity.org/node/1442)) by Elvaerwyn, all licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Each helicopter pack lists its third-party items in its `CREDITS.md`.

## License

This software is licensed under the GPLv3 license. A copy of the license can
be found in `LICENSE.txt`


