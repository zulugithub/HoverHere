# HoverHere Helicopter Pack exporter

Blender add-on that exports a helicopter `.blend` as a HoverHere runtime pack: one GLB, a manifest, the geometry and
mechanics parameter files, the parameter sets, setup textures, sounds, preview and licence.
Conventions and file formats: [HELICOPTER_PACK_SPEC.md](../../HelicopterPack/HELICOPTER_PACK_SPEC.md).

Tested with Blender 5.3.1. The `.blend` file is never saved by the exporter.

## Install

Double-click `WorkflowHelper\3_Install_Or_Update_Blender_Addon.bat` in the game repository (close Blender first): it
copies the add-on into Blender, enables it, sets the game folder in the add-on preferences and saves the preferences.
By hand: zip the folder `io_export_helicopter_pack` and install it with *Edit > Preferences > Add-ons > Install from Disk*.
Blender copies the add-on into its user folder (Windows: `%APPDATA%\Blender Foundation\Blender\<version>\scripts\addons`),
so after an update of the repository install it again (the version is shown in the add-on list and in the
`<generator>` line of every manifest). The sidebar shows a notice when the add-on in the game repository is newer.
The add-on adds *File > Export > HoverHere Pack* and the sidebar tab *HoverHere* in the 3D viewport:

| Button | What it does |
|---|---|
| Check Helicopter | Read-only scan; a popup lists the errors and warnings, the full report goes into the text block `HoverHere Report` (and the system console) |
| Copy to Game | Checkbox (on by default): after the export, copy the pack into the game. Below it: *Game Project (built in)* = `<game>/HoverHere/Assets/StreamingAssets/Helicopters/<id>/`, or *Game Data Folder (like a download)* = `%USERPROFILE%\AppData\LocalLow\HoverHere\HoverHere\Helicopters\<id>\` |
| Export HoverHere Pack | Writes the pack to `<repository>/004_Pack/<helicopter>/` (textures as KTX2, see below), copies it if *Copy to Game* is ticked, then shows the result like *Check Helicopter* |
| Open Full Report | Opens the last report in a new window |
| Procedural / Baked | Switches all materials with `HH_Procedural` / `HH_Baked` nodes |
| Update Mechanics Frames | Recomputes the `MR_`/`TR_Empty_Axes_*` empties from the mechanics points (changes the scene) |

**Game folder** (add-on preferences, *Game Repository*): the game repository, the folder that contains
`HoverHere/Assets`. Empty: the add-on looks next to `HoverHere-data` (`<root>/HoverHere-data/HoverHere-Heli-<id>` →
`<root>/*`). The copy keeps Unity's `.meta` files and never overwrites a non-empty folder without `<id>_pack.xml`. The
game prefers the downloaded copy in the game data folder unless the built-in one has a newer `<version>`
(HELICOPTER_PACK_SPEC.md chapter 3); the report warns if the copied pack is hidden by the other one.

## Headless

```
blender -b Logo600SE_V3.blend -P HelperFiles/Blender/io_export_helicopter_pack/run_hh_pack.py -- report
blender -b Logo600SE_V3.blend -P HelperFiles/Blender/io_export_helicopter_pack/run_hh_pack.py -- export [--out <folder>] [--textures ktx2|original]
blender -b Logo600SE_V3.blend -P HelperFiles/Blender/io_export_helicopter_pack/hh_material_switch.py -- baked|procedural|toggle|report [--save]
```

The exit code is 1 if the scan found errors or the export failed. Headless exports don't copy into the game
(`WorkflowHelper\5_Export_All_Helicopters.bat` copies afterwards).

## KTX2 textures

By default the pack textures are written as KTX2 / Basis Universal (`hh_ktx2.py`): the images of the GLB (glTF extension
`KHR_texture_basisu`, required) and the setup textures (`setups/nnn/*.ktx2`). The game transcodes them to GPU block
compression (desktop: BC7, `HelicopterPackTextures.cs`) instead of keeping them as uncompressed RGBA - Logo600SE_V3: 94 MB
instead of 646 MB on the GPU.

- Tool: `ktx` of [KTX-Software](https://github.com/KhronosGroup/KTX-Software/releases) 4.3 or newer (Windows installer
  `KTX-Software-<version>-Windows-x64.exe`). Found through the environment variable `HH_KTX` (the executable or its
  folder), `PATH` or `C:\Program Files\KTX-Software\bin`. The sidebar panel shows whether it was found. Without it the
  export writes PNG/JPEG with a warning; `--textures original` (headless) or the operator option *Textures* do that on
  purpose.
- Encoding: UASTC (quality 3, no RDO: RDO saves ~1 % and costs quality) + Zstandard 18, full mip chain, every file checked with
  `ktx validate --gltf-basisu`. Colour maps (base colour, emissive) sRGB, all others linear; RGB, or RGBA for a base
  colour with alpha on a transparent material (setup colour maps: a transparent canopy material of the slot), red only
  for a standalone occlusion map. Sizes are resampled to a multiple of 4 (5462² → 5464²); 16-bit PNGs become 8 bit.
- Byte-identical images used the same way are stored once (Blender writes an image once per datablock); an image used
  as colour and as data is stored twice.
- Logo600SE_V3: 21 files in about 2 minutes, GLB 32.9 → 22.5 MB.

KTX2 keeps the glTF orientation (top row first); glTFast shows such textures through a flipped texture transform. Setup
textures and GLB images must therefore be of the same kind - export the whole pack again instead of exchanging single
files.

## Repository layout the exporter expects

```
HoverHere-Heli-<id>/
  002_3D_Model/<id>.blend      the file name is the helicopter id (case-sensitive), textures next to it
  003_Audio/<id>_*.wav|ogg     optional
  005_Parameter/               <id>_parameter_file*.xml, <id>_information_file.xml, <id>_preview_image.jpg
  004_Pack/<id>/               output (git-ignored)
  LICENSE.txt, CREDITS.md      copied into the pack
HoverHere-Heli-Common/         shared parts linked with relative paths (clone side by side)
```

`<id>_information_file.xml` gives the manifest `name`, `author`, `date`, `version`, `info` and the optional
`homepagelink` / `downloadlink`; the game's helicopter selection shows them with `<id>_preview_image.jpg` of the pack.

## Setup textures

Next to the `.blend`: `<id>_Canopy_<nnn>_<slot>` (colour), `<id>_Canopy_AO_<nnn>_<slot>` (occlusion),
`<id>_Canopy_Roughness_<nnn>_<slot>` and `<id>_Canopy_Metallic_<nnn>_<slot>` (grayscale; `.png`, `.jpg` or `.tga`;
slot `A` … `F` = material `Canopy_A` … `Canopy_F`). The game swaps them into the canopy materials when setup `nnn` is
selected (`T` key). Roughness and metallic of a slot are written as one linear texture
`setups/nnn/<id>_Canopy_RoughnessMetallic_<nnn>_<slot>` (map `roughness_metallic`), packed like glTF's
`metallicRoughnessTexture`: G = roughness, B = metallic (each the red channel of its map), R = white; a missing map is
white, so the material's factor applies. The GLB keeps a constant *Metallic* / *Roughness* socket as factor, and the
game multiplies the map with it: for a setup metallic map link a metallic texture in the canopy material (or set
*Metallic* to 1), otherwise the map has no effect.

## Tag collections

`MAINROTOR_BLUR_LOW_RPM_OBJECTS_LIST`, `TAILROTOR_BLUR_LOW_RPM_OBJECTS_LIST`, `PROPELLER_BLUR_LOW_RPM_OBJECTS_LIST`: the objects that are visible at low
rotor rpm and replaced by the rotor blur at speed (blades, pitch links, rotating swashplate, …). Link the objects into
the tag collection (*Object > Collection > Link to Collection*), do not move them: they are exported by their own
collection and only listed as `<low_rpm>` of the blur group in the manifest. The scan warns about tagged objects that
are in no exported collection and about collections with `LOW_RPM` in the name that it does not recognise (a typo
leaves the blur without low-rpm objects).

## Properties

| Property | On | Meaning |
|---|---|---|
| `hh_scale` | scene | export scale (default 1; OH-6: 0.2) |
| `hh_name` | scene | helicopter id if the file name cannot be used |
| `hh_clip_<kind>` | armature | action to use for a clip kind (`transition`, `transition_rear`, `deflection`, `rolling`, `steering`, `stick_forward`, …); an action that is not assigned to the armature is exported as well (temporary NLA track). Needed when one object has two actions of a kind; actions of one kind on different objects of a channel need no property and play together |
| `hh_speed`, `hh_speed_reverse` | action | playback speed of a transition (gear, doors, speed brake, special) from the first to the last frame and back, default 1 (Logo600SE_V3 retractable skid: 3 / 3); the manifest `<clip>` gets `speed` / `speed_reverse` |
| `hh_audio`, `hh_light`, `hh_fx_trigger`, `hh_material` | object / material | anchors for the game (specification chapter 5.3) |
| `hh_audio_clip` | empty with `hh_audio` | sound file in `003_Audio` if it is not called `<id>_<role>` (OH-6: `OH-6_rotor.wav` for `mainrotor`) |
| `hh_light_range`, `hh_light_intensity` | light | Unity range and intensity of the light (the scan reports lights without them) |
| `hh_light_color_mirrored` | light in a mirrored channel | colour of the light on the mirrored side (3 numbers, linear like the light colour), e.g. a red skid light that is green on the right skid |
| `hh_fx` | empty | game effect placed at the empty: `heatwave` (+Y = flow direction, +Z = up, scale = size), `afterburner`, `smoke` (specification chapter 5.11) |
| `hh_collider` | empty (display type Cube) | `rotor_strike` (in the rotor collection, below the rotor empty), `fuselage_strike`: trigger box that ends the flight on contact; the manifest gets the edge length as `hh_collider_size` |

A light that moves with an animation (e.g. on a skid) is parented to the animated object or bone (*Parent > Bone*);
in a mirrored channel the game copies it with the channel. Lights and effects are exported with the collection they
are in: a light in a setup collection exists only in that setup.

## Animations

- Channels of one role that share objects (an armature linked into the collections of several setups) are exported
  as one channel; objects that are not in all of these collections become parts that the game shows only in their
  setups. The report lists them below the channel.
- Bones that are posed by hand but not keyed by every action (e.g. a seated pilot) keep their pose: the export adds
  temporary keys with it (the first frame of an action that keys the bone, else the current pose) and removes them
  afterwards. Without them the glTF exporter would put these bones into their rest pose.
