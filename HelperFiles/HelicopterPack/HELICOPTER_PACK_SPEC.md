# HoverHere Helicopter Pack – Specification

Status: **0.6** (decisions of 2026-12-19 included, chapter 13) – implemented so far: the material
switch (chapter 5.7), the Blender exporter (chapter 8, KTX2 textures) and the Unity loader (chapter 9:
loading, compatibility hierarchy, rotor blur, lights, audio, strike boxes, setups with canopy textures,
animations with mirrored channels, parameters from the pack, player build checks, KTX2 textures, release of unselected
packs, effects); the lights, strike boxes, effects, sounds and transition speeds of the scene models of Logo600SE_V3 and
OH-6 are transferred into their `.blend` files (step 2d, 2026-12-21). Since step 6 (2027-01-01) every helicopter comes
from its pack: `Main.unity` has no helicopter models any more and the old path (scene models, `Resources` files, the
`helicopter_packs` switch, OBJ/FBX exports, the old exporter `io_export_helicopter`) is removed. Step 5 (2027-01-02):
releases (`create_releases.py`), `catalog.xml` and the download and update of packs in the game (chapter 10).
Decisions: helicopters become **runtime packs** (option B), loaded with **Unity glTFast**.

This document fixes the contract between the Blender exporter, the pack files and the Unity loader. Names, counts and
values quoted from `Logo600SE_V3.blend`, `OH-6.blend`, `Main.unity` and `parameters.yaml` were read from those files
(state 2026-12-19); items marked **[Vn]** must be verified on the Logo600SE_V3 pilot (chapter 12), items marked
**[Qn]** are open questions (chapter 13).

## 1 Goals and non-goals

Goals

- One helicopter = one pack (a folder, distributed as a zip). The game loads it at runtime. No helicopter lives in
  `Main.unity` any more and no per-helicopter work in the Unity editor is needed.
- The `.blend` file is the single source of truth for geometry, setups, animations, lights, sound and effect positions
  and the rotor geometry parameters of the physics.
- Existing Blender conventions stay as they are (`*_EXPORT` collections, `Empty_*` objects, `MR_`/`TR_` mechanics).
  New conventions are only added where Unity has something Blender has not.
- The same pack works on PC and VR and does not depend on the Unity version.
- Logo600SE_V3 ships with the game; all other helicopters are downloadable like sceneries.

Non-goals (for now)

- Packs bring no code, no shaders and no particle systems of their own. They use what the game provides (chapter 5.11).
- Multiplayer and replays. The loader is designed so that several helicopters can be instantiated later.

## 2 Terms

| Term | Meaning |
|---|---|
| Pack | Folder with the GLB, manifest, parameter files, setup textures, audio, preview, license |
| Manifest | `<Name>_pack.xml`: the wiring list of the pack, written by the exporter (chapter 6) |
| Role | Meaning of a node for the game, e.g. `mainrotor`, `audio:motor`, `light:position_blinking` |
| Setup | One appearance variant of a helicopter, switched with the `T` key (`SETUP_nnn_EXPORT`) |
| Channel | One animated part of the helicopter with its clips, e.g. the left skid or the pilot |
| Toggle clip | Clip played forward or backward between two end states (gear retract, doors) |
| Driven clip | Clip whose time is set every frame from a game value (wheel deflection, rolling, pilot stick) |
| Compatibility hierarchy | GameObject names the loader creates so that the existing scripts find their objects |

## 3 Pack layout

```
Logo600SE_V3/
  Logo600SE_V3_pack.xml                       manifest (generated)
  Logo600SE_V3.glb                            geometry, materials, embedded KTX2 textures, animations, lights, anchors (generated)
  Logo600SE_V3_parameter_file.xml             hand-tuned physics overlays, copied from 005_Parameter
  Logo600SE_V3_parameter_file_12S_Setup.xml   (the manifest marks <id>_parameter_file.xml as default)
  Logo600SE_V3_geometry_parameter.xml         rotor positions/orientations from Blender (generated)
  Logo600SE_V3_mainrotor_mechanics.xml        kinematics (generated, if the .blend has mechanics)
  Logo600SE_V3_tailrotor_mechanics.xml        kinematics (generated, if the .blend has mechanics)
  setups/000/Logo600SE_V3_Canopy_000_A.ktx2   per-setup swap textures, loaded when the setup is selected (.png without KTX2)
  audio/Logo600SE_V3_motor.ogg                sounds from 003_Audio (wav or ogg)
  Logo600SE_V3_preview_image.jpg              from 005_Parameter
  LICENSE.txt
  CREDITS.md                                  origin of every texture and sound
```

Name, author, version, date and info of the manifest come from `005_Parameter/<id>_information_file.xml` (today's
information file of the game), with its optional `homepagelink` and `downloadlink`. The game's helicopter selection
reads this information file and the preview image directly from the pack folder (`HelicopterPackLocator`;
`Helicopter_Packs_Selection_Info`), so no editor asset is needed for the selection.

- `<Name>` is the helicopter id used today (`helicopter_name`, PlayerPrefs keys like
  `SavedSetting____Logo600SE_V3____...`). It must never change.
- The id is the file name of the `.blend` without extension, case-sensitive: `Logo600SE_V3.blend` → `Logo600SE_V3`,
  `OH-6.blend` → `OH-6`. The scene custom property `hh_name` overrides it, if ever needed.
- Built-in packs live in `StreamingAssets/Helicopters/<Name>/`, downloaded packs in
  `<persistentDataPath>/Helicopters/<Name>/`. Only `StreamingAssets/Helicopters/Logo600SE_V3/` is part of the game
  repository; the other folders there are git-ignored copies (`copy_packed_from_HoverHere_data.bat`, chapter 9).
  If both folders hold a pack of the same id, the one with the newer manifest `<version>` is used (the downloaded one
  if they are equal), so an update downloaded for a built-in helicopter wins, and a newer game build with a newer
  built-in pack wins over an old download (`HelicopterPackLocator.Find_Pack_Folder`).

## 4 Coordinate frames (verified)

| Frame | Handed | Forward | Up | Third axis |
|---|---|---|---|---|
| Blender world | right | +X | +Z | +Y = left |
| Physics (`posLH`, `oriLH` in `parameters.yaml`) | right | +X | +Y | +Z = right |
| Unity, helicopter local | left | +X | +Y | +Z = left |
| glTF file (Blender exporter, "+Y up") | right | +X | +Y | +Z = right (same as physics) |

- The Blender world origin is the helicopter reference point (centre of gravity). The exporter moves nothing.
- Physics position: `posLH = (bx, bz, -by)`. Unity position: `(bx, bz, by)` = `Helper.ConvertRightHandedToLeftHandedVector(posLH)`.
- Rotor orientation: `oriLH` = Euler XYZ (space fixed S123, degrees) of `q_ref.rotation_difference(q_empty_world)`
  with `q_ref = (w 0.7071068, x 0.7071068, 0, 0)` – the formula of the current exporter.
- glTFast converts right- to left-handed by mirroring the x axis. The loader compensates with one fixed rotation of the
  pack root: 180° about Unity Y (verified **[V1]**). The shaft of a rotor empty (its Blender local Y) is the local −Z
  axis of the node in Unity.
- Note: the line "location, unity, left handed" in today's `rotor_export_info.txt` actually contains the physics
  (right-handed) value; that is the value that was copied into `posLH`.
- Scale: some `.blend` files are modelled larger than the game uses them (OH-6: 5×, the old "scale 0.2"). The scene
  property `hh_scale` (default 1) holds the factor. The GLB stays in Blender units and the manifest carries `<scale>`
  for the loader's root node; `posLH` and the mechanics positions and lengths are multiplied by it. Verified with
  `OH-6.blend` (`hh_scale = 0.2`): main rotor (0, 0.189, 0) and tail rotor oriLH (-90, 0, 0) equal
  `OH-6_parameter_file.xml`.

Example, computed from `Logo600SE_V3.blend`:

| Empty | Blender world | computed `posLH` | computed `oriLH` | `parameters.yaml` default |
|---|---|---|---|---|
| `Empty_Mainrotor` | (0, 0, 0.182387) | (0, 0.182387, 0) | (0, 0, 0) | same |
| `Empty_Tailrotor` | (-0.900597, -0.053341, -0.010549) | (-0.900597, -0.010549, 0.053341) | (90, 0, 0) | same |

## 5 Blender conventions

### 5.1 Collections (unchanged names)

Objects are taken from `collection.all_objects`, i.e. child collections (`WORK`, `Wires`, `FUSELAGE`,
`SETUP_000_FUSELAGE_FIN_TYPE_A`, …) are included. An object linked into several collections is exported once.

| Collection | Content / role | Unity node today (compatibility hierarchy) |
|---|---|---|
| `FUSELAGE_EXPORT` | always visible body | `Helicopter_Model/<child>` |
| `MAINROTOR_EXPORT` + `Empty_Mainrotor` | main rotor (shaft = empty Y axis); with mechanics collections only the empty (see below) | `Mainrotor_Model` |
| `TAILROTOR_EXPORT` + `Empty_Tailrotor` | tail rotor, or rear rotor of a tandem; with mechanics collections only the empty | `Tailrotor_Model` |
| `PROPELLER_EXPORT` + `Empty_Propeller` | pusher propeller (AH56 Cheyenne) | `Propeller_Model` |
| `*_BLUR_EXPORT` + `Empty_*_Blur` | rotor blur geometry | `<Rotor>_Blur` (+ `RotorBlurController`) |
| `MAINROTOR_BLUR_LOW_RPM_OBJECTS_LIST`, `TAILROTOR_BLUR_LOW_RPM_OBJECTS_LIST`, `PROPELLER_BLUR_LOW_RPM_OBJECTS_LIST` | tag collection: objects shown at low rpm and replaced by the blur at speed, linked additionally (they stay in their own collection) | `lowRpmObjects` of the `RotorBlurController` |
| `MOTOR_EXPORT` + `Empty_Motor` | motor | `Motor_Model` |
| `MAINGEAR_EXPORT` + `Empty_Maingear` | main gear | `Maingear_Model` |
| `MAINROTOR_MECHANICS_EXPORT`, `…_OBJECTS`, `…_FIXED_EXPORT`, `…_ROTATING_EXPORT` + `MR_Empty_O` | swashplate mechanics | `Mainrotor_Mechanics_Model` |
| `TAILROTOR_MECHANICS_EXPORT`, … + `TR_Empty_O` | tail rotor mechanics | `Tailrotor_Mechanics_Model` |
| `SETUP_nnn_EXPORT` | objects of setup nnn | instantiated setup prefab today |
| `SKIDS_LEFT_EXPORT`, `SKIDS_RIGHT_EXPORT`, `WHEEL_LEFT_EXPORT`, `WHEEL_RIGHT_EXPORT`, `WHEEL_STEERING_CENTER/LEFT/RIGHT_EXPORT` | gear channels | `Animation_Wheels/<Name>_Gear_Or_Skid_Animation_Left`, … |
| `SKIDS_LEFT_SETUP_nnn_EXPORT`, `SKIDS_RIGHT_SETUP_nnn_EXPORT`, `WHEEL_STEERING_CENTER_SETUP_nnn_EXPORT` | setup-specific gear channels (replace the general one) | setup gear prefabs today |
| `ANIMATION_DOORS_EXPORT`, `ANIMATION_DOORS_SETUP_nnn_EXPORT` | doors | `Animation_Doors/<Name>_Doors_Animation` |
| `SPEED_BRAKE_EXPORT` | speed brake (Sikorsky S67) | `Animation_Speed_Brake/<Name>_Speed_Brake_Animation` |
| `ANIMATION_PILOT_EXPORT` | pilot figure | `Animation_Pilot/<Name>_Pilot_Animation` |
| `ANIMATION_SPECIAL_SETUP_nnn_EXPORT` | special animation of a setup | setup special prefab today |

Skipped by the exporter (nothing is deleted from the `.blend`):

- objects named `DUMMY_PLANE*` (only needed for the FBX export), cameras;
- everything outside `*_EXPORT` collections (e.g. `Images`, `HIDDEN`, `Temp`) and objects in no collection at all
  (e.g. `Armature_WELLE` in Logo600SE_V3, not needed);
- the point empties of the mechanics (`Points`, `Points.001`): used only to compute the kinematics XML;
- actions that are not mapped to a channel (e.g. `ConnectorAction`, `Controller_ROTORAction.001` in Logo600SE_V3).

Visibility in Blender does not matter: helper objects (e.g. the `Controller_*` objects of Logo600SE_V3) are kept out
of the export by not linking them into an `*_EXPORT` collection. **[Q10]** The same holds for the simple rotor model
of a helicopter with mechanics collections: the mechanics show blades and head, so `MAINROTOR_EXPORT` /
`TAILROTOR_EXPORT` hold only the rotor empty (the scene model had the simple tail rotor switched off by hand;
Logo600SE_V3: the objects `Mainrotor` and `Tailrotor` were deleted from the `.blend` on 2026-12-19). Helicopters
without mechanics keep their rotor models there.

Collection instances (e.g. the NexusXR receiver linked from `HoverHere-Heli-Common`) are exported as real objects below
their instancing empty. The sub-collections `MAINROTOR_MECHANICS_FIXED_EXPORT` / `…_ROTATING_EXPORT` (and the tail
rotor ones) are listed in the manifest as `fixed` / `rotating` parts of the mechanics group. A collection whose name
contains `EXPORT` but matches no rule (e.g. `ANIMATION_DOORS_SETUP_001_EXPORT.` with a trailing dot in `OH-6.blend`)
is reported.

Curves with geometry (wires, antennas) are exported as meshes (verified: 24 curves of `Logo600SE_V3.blend`; the bevel
profile `BezierCircle_Wire` has no geometry of its own and stays an empty).

### 5.2 Compatibility hierarchy

At start-up the game creates one empty, inactive slot `Helicopters_Available/<Name>` per pack found
(`Helicopter_Packs_Create_Slots`; the selection order keeps the former scene order, further packs follow
alphabetically). The loader (`HelicopterPackSlot`) builds the pack into the slot of the selected helicopter with the
GameObject names the current scripts search for (table 5.1), so that `Helicopter_Main`, `Helicopter_Rotor` and the
mechanics scripts keep working unchanged:

| Node | Content |
|---|---|
| `Helicopter_Model/<Name>_Fuselage` | the fuselage group and the roots of all setups and channels (the setup decides what is visible) |
| `<Rotor>_Model/<Name>_<Rotor>` | rotor group; the only child, because `Helicopter_Rotor` uses `GetChild(0)` |
| `Motor_Model/<Name>_Motor`, `Maingear_Model/<Name>_Maingear` | motor, main gear |
| `<Rotor>_Mechanics_Model/<Name>_<Rotor>_<Part>` | one node per mechanics part, named after the mesh child of its axes empty: `MR_<Part>` → `<Name>_Mainrotor_<Part>`, `TR_<Part>` → `<Name>_Tailrotor_<Part>` (e.g. `MR_Servoarm_B0A0` → `Logo600SE_V3_Mainrotor_Servoarm_B0A0`, the name `Helicopter_Mainrotor_Mechanics.cs` looks for) |
| `<Rotor>_Mechanics_Model/<Name>_<Rotor>_Mechanics_Fixed`, `…_Mechanics_Rotating` | the `fixed` / `rotating` parts of the mechanics group |

- The containers (`Mainrotor_Model`, …) are created in the empty slot. (Until step 6 the slot was the scene model:
  its containers were kept with their components and their old children waited in the inactive node
  `Scene_Model_Replaced_By_Pack`; `HelicopterPackSlot` still handles existing containers that way. The mentions of
  the scene model in this chapter and in chapter 9 describe that time and the comparisons made with it.)
- The pack nodes keep their place: they are re-parented while their container is in its rest pose (rotors and
  mechanics at `posLH`/`oriLH` of the parameters, motor at its fixed 180° about z, main gear at the main rotor
  orientation); the scripts move the containers from that pose.
- A mechanics part node is its axes empty turned by a fixed 180° about (0, 1, −1)/√2: the old OBJ parts were exported
  in the frame of their axes empty (Blender (x, y, z) → Unity (x, y, −z)), glTF and glTFast give (−x, z, −y). The mesh
  stays its child. **[V3]**
- Nodes without a place yet (none since the blur, see below) stay in the inactive glTF scene root `Pack_Source`.
- `<Rotor>_Blur`: the scene model's blur (controller and geometry) waits in the holder. A `RotorBlurController` from
  the game template `Resources/HelicopterPack/Rotor_Blur` (blur and dither materials, tuned defaults) is configured
  while inactive: the blur meshes of the group go below it (Blender's `.001` suffix dropped, the controller finds
  `Rotor_Blade`, `Rotor_Blade_Bound`, `Rotor_Hub`, `Rotor_Hub_Bound` by name), the `low_rpm` nodes of the manifest
  become its low-rpm objects (`SetLowRpmObjects`), then it is put into the slot and initializes itself. The
  controller applies flapping tilt, cone and pitch in the frame of these meshes and was tuned with blur meshes
  imported by UnityGLTF (z mirrored); glTFast mirrors x, i.e. the same mesh turned by 180° about the shaft, so the
  loader turns the blur meshes back by 180° about the blur root's +Y (the blur content moves by half a revolution,
  which is invisible). The meshes are placed relative to `Empty_<Rotor>_Blur` (else `Empty_<Rotor>`), not to the
  rotor's rest pose, so that empty may be oriented freely in Blender: only its local +Y (the shaft) matters, it
  becomes the blur root's +Y and the axis the controller turns the meshes about. The meshes need no manual rotation:
  whatever pose they have relative to the empty is kept (a pose the controller cannot use as it is — it turns a
  mesh about the mesh's own +Y — is baked into a copy of the mesh vertices at load time). Verified: source meshes equal the old ones (0.000 mm main, 0.489 mm tail = offset in the
  `.blend`), the deformed blade bound (cone 4°, pitch 10°, flapping 3°/−2°) has its highest and lowest point at the
  same place as the old one. **[V3]**

`Animator` calls in `Helicopter_Main.cs` go through a small adapter (`HelicopterAnimator`) with the same parameter
names (`Wheel_Status`, `Wheel_Deflection`, `Wheel_Rolling`, `Wheel_Steering`, `DoorsStatus`, `DoorsRearStatus`,
`Speed_Brake_Status`, `stick_forward`, …), because glTFast creates legacy `Animation` clips instead of Animator
controllers (chapter 5.6). Later the `GameObject.Find` lookups are replaced by one component per helicopter instance
(needed for several helicopters at once).

### 5.3 New: anchors via custom properties `hh_*`

Custom properties on objects are exported as glTF `extras` and read by the loader. Existing empties are reused; a new
empty is only added where Blender has nothing yet. An anchor inside a `SETUP_nnn_EXPORT` collection exists only in
that setup (this replaces e.g. the hard-coded "afterburner only in setup 0" in `Helicopter_Main.cs`).

| Property | On | Values | Replaces in Unity |
|---|---|---|---|
| `hh_audio` | empty | `motor`, `mainrotor`, `tailrotor`, `propeller`, `servo_0`…`servo_3`, `booster`, `booster_continuous` (the former spelling `booster_continous` is accepted; no stall source: the stall sound is not played by the scripts) | `Audio Source …` objects |
| `hh_audio_clip` | same | file name in `audio/`, with or without extension (default `<Name>_<role>`, servos fall back to `<Name>_servo`; OH-6: `OH-6_rotor.wav` for `mainrotor`) | clip assigned in the inspector |
| `hh_light` | Blender light (point/spot) | `position_blinking` (0.5 s on / 1.0 s off), `landing`; may be parented to an animated object or bone (it follows the animation) | `Point Light …` + `Blinking.cs`, `Landing_Lights.cs` |
| `hh_light_range`, `hh_light_intensity` | same | Unity range [m] and intensity of today's scene light (default per role: blinking 0.02 / 300, landing point 0.013 / 100, landing spot 10 / 7) | the inspector values of the scene light |
| `hh_light_color_mirrored` | light in a mirrored channel | colour of the mirrored copy (3 numbers, linear like the light colour); default: the light's own colour | the light colour of the `…_Right Variant` prefab (OH-6 skid light: red left, green right) |
| `hh_collider` | empty, display type Cube | `rotor_strike` (in the rotor collection, below the rotor empty, turns with the rotor), `fuselage_strike`: trigger box that ends the flight on contact; size = cube × object scale (the manifest gets the edge length as `hh_collider_size`) | `BoxCollider` + kinematic `Rigidbody` + `Helicopter_CollisionDetection` on `Mainrotor_Model`, `Tailrotor_Model`, `Helicopter_Model` |
| `hh_fx` | empty | game effect prefab (chapter 5.11): `heatwave` (+Y = flow direction, +Z = up, object scale = size), `afterburner` (+Y = exhaust direction), `smoke` (+Y = exhaust direction) | `Heatwave` particle systems of the scene models, `Booster/Afterburner_Left/Right` particle systems, `Smoke/SmokeEffect…` particle systems |
| `hh_fx_trigger` | same | `booster` (the effect is off until the booster is switched on) | code that switches the afterburner on |
| `hh_material` | material | `rotor_disk_top`, `rotor_disk_bottom`, `rotor_blades`, `rotor_blur` | special shaders/materials (chapter 5.7) |
| `hh_clip_<kind>` | armature | action name | explicit clip choice (kinds: `transition`, `deflection`, `rolling`, `steering`, `transition_rear`, `stick_forward`, …, `collective`) |
| `hh_speed`, `hh_speed_reverse` | action (transition) | playback speed first → last frame and last → first frame, default 1 | the state speeds of the Animator controllers (e.g. Logo600SE_V3 retractable skid ±3, Bell222 gear 1.6 / 1.8) |
| `hh_scale` | scene | factor, default 1 | the old export scale (chapter 4) |
| `hh_name` | scene | helicopter id | only if the file name cannot be the id (chapter 3) |

The right skid / gear is no longer modelled or marked: if a channel `gear_left` (or `gear_steering_left`) has no
`gear_right` counterpart, the manifest declares the right side as mirror of the left one (chapter 5.6).

Defaults that make most anchors unnecessary:

- Audio without `hh_audio` empty: `motor` at `Empty_Motor`, `<rotor>` at `Empty_<Rotor>`, servos 0–2 at the main rotor
  servo arms, servo 3 at the tail rotor servo arm. The sounds come from `003_Audio` (`<Name>_motor`, `_mainrotor`,
  `_tailrotor`, `_servo`; Logo600SE_V3 since 2026-12-19). Their 3D settings are helicopter parameters (chapter 7). An
  empty is only needed for another place or file name: OH-6 has `Audio_Mainrotor` at `Empty_Mainrotor` with
  `hh_audio_clip = OH-6_rotor.wav` (its sound file is not called `_mainrotor`).
- Rotor strike trigger boxes (today `BoxCollider` + `Helicopter_CollisionDetection` on `Mainrotor_Model` and
  `Tailrotor_Model`, e.g. 1.3 × 0.02 × 0.129 m; 13 helicopters also have a fuselage box on `Helicopter_Model`) are
  hand-tuned (Logo600SE_V3: 1.30 m, the blades span 1.55 m), so they are not generated: they become cube empties with
  `hh_collider` (decision 2026-12-19), transferred from the scene in step 2d (`Strike_Box_Mainrotor` below
  `Empty_Mainrotor`, `Strike_Box_Tailrotor` below `Empty_Tailrotor`, OH-6 also `Strike_Box_Fuselage`; display size
  0.5, so the edge length is 1 and the object scale is the box size). A pack without boxes keeps the scene boxes.
- Missile pylons keep their names `missile_pylon_000` … inside the setup collection.

Lights: the Unity lights of `Main.unity` were transferred into the `.blend` files by script (step 2d, 2026-12-21):
OH-6 has 10 Blender lights (position, beacon, tail and landing lights, the landing lights of setups 000–005 and of
setup 006 separately), the Logo600SE_V3 scene model has none. The scene lights are small glow lights (range
0.009–0.03 m, intensity 1–500; landing spots 10 m / 7 / 30°) that no physical light unit describes, so the Unity
values travel as `hh_light_range` / `hh_light_intensity`. From the Blender light the loader takes type, colour and
spot angle (glTFast creates the `Light`; for a spot on a child `<node>_Orientation`). glTFast converts the colour with
`.gamma`, so the transfer writes the scene colour linearised.

A light that moves with an animation is parented to the animated object or bone, e.g. the OH-6 skid light
`Light_Skid` to `Bone.001` of `Setup_000_Armature_Skid_Left` (*Parent > Bone*, placed against the rest pose): glTF
exports it as a child of the bone node, so it follows deflection and retraction without loader code. In a mirrored
channel (chapter 5.6) the loader's copy contains the light as well; `hh_light_color_mirrored` gives it the colour of
the other side.

### 5.4 Setups (`T` key)

- Setup ids come from `SETUP_nnn_EXPORT`. Visible in setup nnn: all always-visible collections plus the objects of
  `SETUP_nnn_EXPORT` and of every `*_SETUP_nnn_EXPORT` collection.
- A setup-specific channel (e.g. `SKIDS_LEFT_SETUP_003_EXPORT`, retractable skid) replaces the general channel
  (`SKIDS_LEFT_EXPORT`) while that setup is active – the same rule as today.
- Optional collection properties, copied into the manifest: `hh_setup_name` (shown in the UI) and
  `hh_gear_fixed_lowered` (replaces the Animator parameter `Wheel_Only_Allowed_Lowered`).
- Canopy texture swap: materials named `Canopy_A` … `Canopy_F` (a Blender suffix `.001` is ignored), also on rotors,
  get the files `setups/nnn/<Name>_Canopy_nnn_X.png` (map `color`), `_Canopy_AO_nnn_X` (`ao`) and
  `_Canopy_RoughnessMetallic_nnn_X` (`roughness_metallic`; the exporter packs `<Name>_Canopy_Roughness_nnn_X` and
  `_Canopy_Metallic_nnn_X` next to the `.blend` like glTF's `metallicRoughnessTexture`: G = roughness, B = metallic,
  R and a missing map white, so the material factor applies - the GLB keeps a constant socket as factor, which
  multiplies the map). The exporter writes them as `.ktx2` (chapter 8). A missing
  file keeps the texture embedded in the GLB. This also replaces the EC135 / AH56 special case in
  `Load_Helicopter_Different_Setups`. **[V2]**
- Setup-specific objects with their own material (e.g. `Canopy_NEW` in setup 003) carry their textures in the GLB.
- Loader: the manifest lists the canopy materials with their slot (`<canopy_materials>`). When a setup is selected
  its files are read asynchronously (`.ktx2`: KTX for Unity, transcoded in a job with the file's mip chain; `.png`:
  `UnityWebRequestTexture`, decoded off the main thread, with mipmaps; `color` in sRGB, `ao` and `roughness_metallic`
  linear) and, once all are loaded, put into `baseColorTexture` / `occlusionTexture` / `metallicRoughnessTexture` of the
  glTFast materials. The setup appears together
  with its textures: until they are loaded the previous setup stays visible as it is (objects, channels, textures),
  then textures, objects and channels change in one frame and the animators are bound to the new channels; a quicker
  `T` press drops the older request. The first setup after a load is shown at once (before it, all setups of the GLB
  are visible) and together with its textures: the stored setup's files are read while the pack loads, before the
  helicopter appears (`HelicopterPackSlot.Load_Setup_Textures_Async`). KTX2 files keep the glTF orientation (top
  row first), which glTFast shows through a flipped texture transform of the material: setup files and GLB images must
  be of the same kind (a mix is reported once, the texture would be upside down). A slot
  without a file in the selected setup shows the embedded texture again; a slot without a material in the pack is
  skipped (setup 003 `B`: its canopy `Canopy_NEW` has its own material). The maps `roughness` / `metallic` of packs
  written before add-on 0.6.0 are skipped with one warning (export the pack again). Bell222 setups 000/001 have
  roughness maps (tested 2026-12-31: PNG and KTX2/BC7, the `T` key swaps colour, AO and roughness); no Logo600SE_V3
  setup has them. The low-rpm dither copies of the blur (5.2) are made again after a change.
- Logo600SE_V3: setups 000–003 have `A` files; setup 004 has none and shows the embedded texture (the GLB embeds
  `002_A`, which the setup 004 prefab also uses for the fins). The Unity project's `00n_B` files (except `003_B`) and
  `004_A` are not used by the Logo600SE_V3 setup prefabs and are not needed in the pack.

### 5.5 Rotors, propeller, tandem

- Physics slots stay fixed: `mainrotor`, `tailrotor` (also the rear rotor of a tandem), `propeller` (pusher). The
  pusher propeller of the AH56 Cheyenne is therefore a normal rotor with `PROPELLER_EXPORT`, `Empty_Propeller`,
  `PROPELLER_BLUR_EXPORT` and `Empty_Propeller_Blur` – nothing special for the pack.
- The exporter writes `posLH`/`oriLH` of the three rotors into `<Name>_geometry_parameter.xml` (chapter 7).

### 5.6 Animations

Both kinds use the structure of today's Animator controllers: the first layer overrides, all further layers are
**additive** (relative to the first frame of the clip). That is why a wheel can roll while it is deflected and while
it retracts, and why the pilot can push the stick forward and the pedal at the same time.

| Channel | Clip (Blender action name rule) | Kind | Game value (as in `Helicopter_Main.cs` today) |
|---|---|---|---|
| gear / skid | `…_Transition` (+ end poses `…_Opened`, `…_Closed`) | toggle, override layer | `Wheel_Status` (raise / lower) |
| gear / skid | `…_Deflection` | driven, additive | `Wheel_Deflection` = \|F_y\| / stiffness, filtered, clamped 0…1 |
| wheel | `…_Rolling` / `…_Rotation` | driven, additive | `Wheel_Rolling` = rolling distance / (2πr) mod 1 |
| steering wheel | `…_Steering` | driven, additive | `Wheel_Steering`, 0…1 = full turn |
| doors | `Doors_Transition`, `DoorsRear_Transition` | toggle | `DoorsStatus`, `DoorsRearStatus` |
| speed brake | `…_Transition` | toggle | `Speed_Brake_Status` |
| special | `…_Transition` | toggle | `Status` |
| pilot | `Stick_Forward` (override), `Stick_Backward`, `Stick_Left`, `Stick_Right`, `Yaw_Left`, `Yaw_Right`, `Stick_Collective` (additive) | driven | `stick_forward`, …, `collective` |

- Candidate actions of a channel: the active actions and NLA strips (also stashed actions) of its objects; further
  actions only via `hh_clip_<kind>` (an action that is not assigned is pushed into a temporary NLA track for the export).
  The kind comes from the action name (`transition`, `deflection`, `rolling` /
  `rotation`, `steering`, `doorsrear…transition`; pilot: `stick_forward` … `collective`; `opened` / `closed` are end
  poses and not used). The existing names already follow the rule (`Setup_001_Armature_Skid_Left_Deflection`,
  `Setup_003_Armature_Skid_Left_Transition`, `Stick_*`, `Yaw_*`). Actions of the same kind on **different objects** of
  a channel are all exported and play together (same input, same layer; the clips of one kind animate different
  nodes): Bell222 `special` channel, `Weapons_Transition` on `Animation_Weapons_Left` / `_Right` and
  `Weapons_Rockets_Transition` on `Animation_Weapons_Rockets`, all driven by `Status`. Two actions of the same kind
  on the **same** object stop the export until `hh_clip_<kind>` decides; `hh_clip_<kind>` on one or more armatures
  replaces all candidates of that kind with the named actions. OH-6 doors: `Doors_Transition` (front doors, unassigned) and
  `Doors_Transition_002` (rear doors, active action) do not follow the rule, so the armature `Animation_Doors` has
  `hh_clip_transition = Doors_Transition` and `hh_clip_transition_rear = Doors_Transition_002`. **[Q2]**
- An action stashed twice in the NLA (OH-6: `Stick_Forward`) is reported; the exporter removes the duplicate glTF
  channels. A pilot clip that exists in the file but not on the pilot armature (OH-6: `Stick_Right`, active action of
  the mesh `Skids.003`) is reported as well.
- Channels of one role whose collections share objects (an armature linked into the collections of several setups,
  e.g. the OH-6 skid armature in `SKIDS_LEFT_SETUP_000…006_EXPORT`) become one channel: the GLB has every object only
  once. Objects that are not in all of the merged collections become **parts** (`<part setups="…">node</part>` in the
  manifest), shown only in their setups, also in the mirrored copy (OH-6: the sensor `USNTPS_Sensor` on the skid in
  setups 002/003, the door variants of the doors channel). Objects of a collection without setup are always shown, and
  the merged channel stays general then. A part below another part with the same setups follows its parent. Channels
  of several setups without common objects stay separate channels with their setup lists.
- Base pose: the glTF exporter (option `export_reset_pose_bones`) puts all bones into their rest pose before it
  samples an action, so a bone channel that an action does not key is exported at rest - an armature posed by hand
  (the seated OH-6 pilot: the stick and pedal clips key only some of her bones, the seated pose of the others is set
  by hand) would be shifted in the game. Before the export the exporter therefore adds temporary constant keys for
  every posed channel that an action does not key: the first frame (neutral pose) of another action that keys it,
  else the current pose; keys and pose are restored afterwards, nothing in the `.blend` changes. The scan reports the
  bones concerned (info).
- Mirroring: the loader builds the right side from the left channel at load time - a copy of the left channel node
  with its local z scale negated (the glTF model frame has Blender y as its −z axis), i.e. mirrored at the Blender
  XZ plane like today's `…_Right Variant.prefab` (scale z −1, rotation 180°). In Blender only the left side and one
  animation are maintained. **[V9]**
- Unity side: glTFast creates legacy `Animation` clips at runtime (Mecanim clips cannot be built at runtime). Each
  channel gets a node in the frame of the glTF model below `<Name>_Fuselage`, which holds the channel's roots (and a
  copy of their glTF parent chain, if any), so that the curve paths of the clips resolve from it, and a
  `HelicopterPackChannel` with its own `Animation`: layers via `AnimationState.layer`, additive via
  `AnimationState.blendMode` (relative to the first frame, as the additive layers of the controllers), driven clips
  with `speed = 0` and `normalizedTime` = input clamped to 0…1 (the Motion Time of the controllers), toggles moved
  towards their end with `speed` / `speed_reverse` of the manifest (Blender action properties `hh_speed` /
  `hh_speed_reverse`, default 1; `landing_gear_main_transition_time_*` stays for the collision detection only).
  Convention of all helicopter controllers of the game: `Wheel_Status` true (lowered) is the first frame of its
  transition, `DoorsStatus`, `DoorsRearStatus`, `Speed_Brake_Status` and `Status` true (open) the last frame. The
  end-pose actions (`…_Opened`, `…_Closed`) are not used. **[V4]**
- `Helicopter_Main` keeps its calls: the fields `animator_wheels_*`, `animator_pilot`, `animator_doors`,
  `animator_speed_brake`, `animator_special_animation` are `HelicopterAnimator` adapters with the Animator members
  used today (`parameters`, `SetTrigger`, `ResetTrigger`, `SetFloat`, `Play`); a scene model's `Animator` converts
  implicitly, a pack channel gives its own. `Play` finishes the transitions of the layer at once (the scripts always
  set the trigger before they jump to the matching end state). The standing pilot with transmitter is no helicopter
  animation and stays an `Animator`.

### 5.7 Materials

- Principled BSDF with image textures becomes glTF PBR (metallic-roughness). The look changes slightly against the
  current URP/Lit specular-setup materials; Blender becomes the reference.
- Not exportable: procedural nodes (Bevel, Noise, Bump from noise, Checker, Color Ramp, Mix Shader). The exporter
  only looks at the nodes that feed the Material Output: in `Logo600SE_V3.blend` 8 of 76 materials
  (`Hobbywing`, `Hobbywing_Metallic`, `Kugelgelenk`, `Kunstoff_Schwarz.001`, `Kunstoff_Schwarz.005`, `Messing_Motor`,
  `Schrauben_Schwarz`, `Zahnrad`). Options: bake them (`HelperFiles/Blender/bake_maps/bake.py`) or accept the
  simplified look. The exporter lists them.
- Switch between procedural and baked look (tested, `HelperFiles/Blender/io_export_helicopter_pack/hh_material_switch.py`):
  a material that has both looks contains two shader nodes whose node name or label is `HH_Procedural` (any shader
  node, e.g. a Principled BSDF or a Mix Shader) and `HH_Baked` (a Principled BSDF with the baked textures). The script
  connects one of them to the Surface input of the active Material Output, for all materials of the file at once
  (`baked`, `procedural`, `toggle`, `report`; Text Editor or headless). Materials without these nodes are not
  touched. The exporter shows the baked look during the glTF export (the glTF exporter only understands a Principled
  BSDF directly at the Material Output) and restores the previous connections afterwards.
- Materials that need a game shader are marked with `hh_material` (table 5.3); the loader takes the game's material
  template and copies the textures/colours of the glTF material into it.
- Transparent parts (canopy glass, blades, blur) use glTF `alphaMode BLEND`. **[V5]**

### 5.8 Mechanics

- The two mechanics exporters (`io_export_mainrotor_mechanics_2_hoverhere.py`, `io_export_tailrotor_…`) became the
  module `hh_mechanics.py` of the pack exporter: it computes the axes frames from the point empties and writes the
  kinematics XML (format: `HoverHerePhysics/schema/mechanics.yaml`) in memory. Dropped: one OBJ per part,
  re-parenting, applying transforms.
- Verified with `Logo600SE_V3.blend`: the computed frames equal the stored `*_Empty_Axes_*` empties (0.0000 mm,
  0.0000°); the main rotor XML equals the output of the old script on the same file (positions/lengths within
  4.4e-7 m, rotation matrices within 2.3e-5, the remainder is float32 rounding of the old script); the tail rotor XML
  equals the committed `Logo600SE_V3_tailrotor_mechanics.xml` (within 4e-7). The formerly committed
  `Logo600SE_V3_mainrotor_mechanics.xml` was outdated for servo 3 (0.6° arm orientation, 0.03 mm); since step 6 the
  repository has the exported file of the Logo600SE_V3 pack (the `HoverHerePhysics` tests read it).
- The export itself is read-only. "Update Mechanics Frames" (add-on button) writes the computed frames into the
  `*_Empty_Axes_*` empties; the scan warns when they differ from the points.
- The mechanics nodes are placed below `Mainrotor_Mechanics_Model` / `Tailrotor_Mechanics_Model` at their place in the
  `.blend` (chapter 5.2); the scripts position that node with `posLH`/`oriLH` and move the parts with the kinematics
  XML of the pack as today. The old OBJ export put `MR_Empty_O` at `posLH`, so the fixed and rotating mechanics of the
  pack sit 0.39 mm lower than the old ones, i.e. where they are in the `.blend`.
- Consistency check: the rotor empties are authoritative (`Empty_Mainrotor`, z = 0.182387, as in `parameters.yaml`).
  `MR_Empty_O` (z = 0.182) is 0.39 mm lower; the exporter warns when `MR_Empty_O` / `TR_Empty_O` differ from
  `Empty_Mainrotor` / `Empty_Tailrotor` by more than 0.1 mm, so the mechanics origin can be corrected in Blender. It
  does not move anything itself.
- Without mechanics collections the BEMT model uses the default kinematics (Logo600SE_V3) as today.

### 5.9 Pilot figure

- Armature + skinned mesh in `ANIMATION_PILOT_EXPORT` below `Empty_Animation_Pilot`; clips as in table 5.6. Her
  seated pose is kept by the base pose keys of the export (5.6).
- The figure "Claudia" is a MakeHuman figure in `HoverHere-Heli-Common/001_3D_Model/Claudia/Claudia.blend`. Every
  full-scale helicopter links it (File → Link, relative path `//..\..\HoverHere-Heli-Common\…`, so the Common
  repository must lie next to the helicopter repository): armature `Animation_Pilot` (151 bones), meshes `Human`,
  `Human.high-poly` (eyes), `Human.eyebrow008`, `Human.eyelashes04`, `Human.elvs_crude_t-shirt_male`,
  `Human.punkduck_female_tight_jeans`, `Human.punkduck_riding_boots`, in some helicopters also the hair
  `Human.ponytail01` and the earrings `Human.elvs_twisty_hoops1` (e.g. Bell206, not Bell222).
- glTF allows 4 bone influences per vertex; the exporter keeps the 4 strongest and normalizes. **[V6]**
- License (no legal advice): body, skin, eyes, hair and T-shirt are CC0; jeans and boots (by punkduck) and earrings
  (by Elvaerwyn) are CC BY 4.0, so the figure may be part of the public `.blend` files and the packs, with
  attribution: the `CREDITS.md` of Common and of every helicopter with the pilot names them, and the exporter copies
  `CREDITS.md` into the pack **[Q1]**. The former RenderPeople figure *rp_claudia_rigged_002* (passing on the 3D data
  forbidden) is no longer used.

### 5.10 Booster / afterburner (Bell222 "Airwolf")

- The two afterburner particle systems become one game prefab `afterburner`. The pack places it with two empties
  (`hh_fx = afterburner`, `hh_fx_trigger = booster`) in the setup collection that has the booster. The loader creates
  these instances switched off; `Helicopter_Main.Booster_Set_Effects` switches them with the booster (up arrow on,
  left / right arrow off, only in setup 000 as before), `HelicopterPackSlot.Set_Booster`.
- Booster sounds: `hh_audio = booster` (played once) / `booster_continuous` (loop). The empties can be the afterburner
  empties; a role on several empties is placed in their middle. A pack with a booster (`hh_fx_trigger = booster` or a
  booster sound) puts the scene model's `Booster` node into the holder and creates its own `Booster` node with the
  sources `Audio Source Booster` / `Audio Source Booster Continous` (the names `Helicopter_Main` looks for, no play on
  awake, 3D settings of the motor). Missing or deactivated booster objects only mean no booster effects or sounds.
- Bell222 (2026-12-31): the empties `FX_Afterburner_Left/Right` (scale 1, i.e. 0.2 m with `hh_scale` 0.2) give
  twice the flame of the scene model; scale 0.5 matches it.
- `booster.posLH`/`oriLH` of the physics can be written from an empty in the same way as the rotors.

### 5.11 Effects provided by the game

The game owns a small effect library: prefabs `Resources/HelicopterPack/Effects/<hh_fx>` with the component
`HelicopterPackEffect` on their root, referenced by `hh_fx` (table 5.3). The loader puts one instance at every `hh_fx`
empty (also into a mirrored channel's copy); while a pack has `hh_fx` empties the particle systems of the scene model
wait in the holder (5.2), otherwise they stay. A prefab is made for a unit empty in Unity metres: +Y of the Blender
empty (local −z after glTFast) is the flow direction, the empty's scale (with `hh_scale`) sizes it, so its particle
systems use the scaling mode *Hierarchy*. An unknown name or `hh_fx` on another object type is a scan warning, a
missing prefab a loader warning.

- `heatwave` (since 2026-12-21): the heat distortion behind the exhaust of the scene models (particle system with
  `Heat_Distortion.mat`, which distorts the camera's opaque texture). That texture holds no transparent objects, so the
  shader draws before all other transparents (render queue `Transparent-100`, renderer sorting order 0); otherwise it
  would erase the rotor blur behind it. Screen-space effects are wrong in stereo, so
  `HelicopterPackEffect` hides their renderers while XR is on, as `Helicopter_Main` does with the scene models'
  particle systems. OH-6: `FX_Heatwave` (size 0.3 × 1.0 × 0.6 m: side, flow, up).
- `afterburner` (since 2026-12-31): `Booster/Afterburner_Left` of the Bell222 scene model (additive flame particles,
  simulation space local). Unit empty: the scene's flame is an empty of 0.1 m (0.1 × 0.1 × 0.1 m). Usually with
  `hh_fx_trigger = booster` (5.10).
- `smoke` (since 2026-12-31): the engine smoke `SmokeEffect` of the scene models (`Assets/Smoke`, simulation space world,
  so the smoke stays behind in flight; the disabled light and embers of the scene prefab are left out). Unit empty:
  SikorskyS48 0.1 m, Bell61 0.2 m (one empty per exhaust).

The vortex ring state particles are dropped (their code in `Helicopter_Main.cs` is removed since step 6).

## 6 Manifest

XML, like the existing `*_information_file.xml`. Excerpt of the generated `Logo600SE_V3_pack.xml` (264 lines):

```xml
<?xml version="1.0"?>
<stru_helicopter_pack format_version="1">
  <id>Logo600SE_V3</id>
  <name>Mikado Logo 600 V3 (6S)</name>
  <author>zulu</author>
  <version>2.0</version>
  <date>31.01.2020</date>
  <info>Updated 01.09.2021. The LOGO 600 SE is a special version of the LOGO 600 series with a longer tail boom. …</info>
  <!-- optional <homepagelink>, <downloadlink> from the information file (exporter 0.6.1) -->
  <license>CC-BY-NC-4.0</license>  <!-- from LICENSE.txt: CC-BY-NC-4.0 or CC-BY-NC-SA-4.0 (exporter 0.6.2) -->
  <generator>HoverHere pack exporter 0.1.0, Blender 5.3.1, 2026-12-19</generator>
  <source>Logo600SE_V3.blend</source>
  <scale>1.0</scale>
  <parameter_schema_version>1</parameter_schema_version>
  <model>Logo600SE_V3.glb</model>
  <preview>Logo600SE_V3_preview_image.jpg</preview>
  <parameter_files>
    <file default="true">Logo600SE_V3_parameter_file.xml</file>
    <file>Logo600SE_V3_parameter_file_12S_Setup.xml</file>
  </parameter_files>
  <geometry_parameter>Logo600SE_V3_geometry_parameter.xml</geometry_parameter>
  <groups>                                   <!-- always visible; root = top node of the group in the GLB -->
    <group role="fuselage" collection="FUSELAGE_EXPORT"> <root>Empty_Hull</root> … </group>
    <group role="mainrotor" collection="MAINROTOR_EXPORT" origin="Empty_Mainrotor"> <root>Empty_Mainrotor</root> </group>
    <group role="mainrotor_mechanics" collection="MAINROTOR_MECHANICS_EXPORT+MAINROTOR_MECHANICS_EXPORT_OBJECTS"
           origin="MR_Empty_O" mechanics="Logo600SE_V3_mainrotor_mechanics.xml">
      <root>MR_Empty_Axes_A0</root> … <fixed>MR_Mairotor_Mechanics_001 - Servo_SAVOEX_SB_2271SG-3.002</fixed> … <rotating>MR_Empty_O</rotating> …
    </group>
    …
  </groups>
  <canopy_materials> <material slot="A">Canopy_A</material> <material slot="A">Canopy_A.001</material> </canopy_materials>
  <setups>
    <setup id="000" collection="SETUP_000_EXPORT">
      <root>Canopy</root> …
      <channel>gear_left_1</channel> <channel>gear_right_1</channel>
      <texture slot="A" map="color">setups/000/Logo600SE_V3_Canopy_000_A.ktx2</texture>
    </setup>
    …
  </setups>
  <channels>
    <channel id="gear_left_2" role="gear_left" setups="003" collections="SKIDS_LEFT_SETUP_003_EXPORT">
      <root>Setup_003_Armature_Skid_Left_Retractable</root>
      <root>Logo600SE_V3_Setup_000_Armature_Skid_Left.001</root>
      <clip animation="Setup_003_Armature_Skid_Left_Transition" kind="transition" input="Wheel_Status" mode="toggle" layer="0" blend="override" speed="3" speed_reverse="3" />
      <clip animation="Setup_003_Armature_Skid_Left_Deflection" kind="deflection" input="Wheel_Deflection" mode="driven" layer="1" blend="additive" />
    </channel>
    <channel id="gear_right_2" role="gear_right" setups="003" mirror_of="gear_left_2" mirror_plane="blender_xz" />
    …
  </channels>
  <anchors />                                <!-- objects with hh_ properties -->
  <lights />                                 <!-- Blender lights with hh_light -->
</stru_helicopter_pack>
```

Objects that are in no setup and no channel are always visible; setup objects are only visible in their setups.

Further elements (OH-6, 2026-12-21): channel parts (5.6) and array properties of anchors, written as numbers
separated by spaces:

```xml
<channel id="gear_left_1" role="gear_left" setups="000 001 002 003 004 005 006" collections="SKIDS_LEFT_SETUP_000_EXPORT+…">
  <root>Setup_000_Armature_Skid_Left</root>
  <part setups="002 003">USNTPS_Sensor</part>
  …
</channel>
<anchor node="FX_Heatwave" hh_fx="heatwave" />
<anchor node="Light_Skid" hh_light="position_blinking" hh_light_range="0.015" hh_light_intensity="100.0" hh_light_color_mirrored="0.00121517 1 0.00455605" />
<anchor node="Audio_Mainrotor" hh_audio="mainrotor" hh_audio_clip="OH-6_rotor.wav" />
```

## 7 Parameters

- Load order: schema defaults → `<Name>_parameter_file.xml` (hand-tuned, default set of the manifest) → the set the
  user selected (if any) → `<Name>_geometry_parameter.xml` (generated, wins for geometry keys).
- Loader: the default sets of the parameter menu (`<Name>_default_parameter.xml` and, for every further parameter file
  of the manifest, `<Name>_default_parameter_<variant>`, the same names - without extension - as made from `Resources`
  before step 6) are merged from the pack's parameter files over the full `default_parameter.xml` at start-up
  (`Helicopter_Packs_Prepare_Default_Parameter_Files`; a helicopter without pack folder gets none). While the pack is shown,
  the geometry file is laid over every helicopter parameter set that is loaded (start-up, `H` key, dropdown), and the
  rest poses of the compatibility hierarchy (5.2) are computed from it: a saved set with an outdated `posLH` neither
  moves the rotors nor shifts the pack's nodes against their containers.
- Generated keys: `posLH`/`oriLH` of `mainrotor`, `tailrotor`, `propeller` (rounded to 0.1 µm / 0.0001°). This
  removes the copy step from `rotor_export_info.txt`. `booster.oriLH` uses another Euler order (B123) and follows when
  a helicopter with booster empty can be checked. Contact points of skids/gear stay hand-tuned for now. The scan
  compares the generated values with every `<Name>_parameter_file*.xml` in `005_Parameter` and reports differences.
- Geometry keys (decision Q4) always come from the pack: they get a schema flag in `parameters.yaml` (like the
  existing `player_pref`), are shown read-only in the in-game parameter menu and are not taken from saved user sets.
  So a saved set can never keep an outdated `posLH`. Implemented so far: the overlay after every load (above); still
  to do: the schema flag and the read-only display (until then an edit in the menu lasts until the next load).
- The manifest declares `parameter_schema_version` (`schema_version` of `parameters.yaml`, in C#
  `ModelParamsMeta.SchemaVersion`). Same → load; older → migrate (known moves as in `fix_param_xml.py`; version 1 is
  the first, so there is nothing to migrate yet); newer → the pack is not used, message "please update HoverHere".
- Adding a parameter with a default never breaks a pack (missing = default). Only renamed or moved parameters need a
  migration. The exporter runs `hoverhere_params_check` on the pack if it is available.
- Rotor blur tuning is no physics: `visual_effects/mainrotor_blur`, `tailrotor_blur`, `propeller_blur` (34 values each:
  blade/hub transparency, spread, spreading, sigma and colour, rpm fade start/end, low-rpm threshold; the `initial_*`
  transparency/spread/spreading/sigma of blade and hub at and below `rpm_fade_start`; the blade shading (`blade_spec_color`,
  `_intensity`, `_sharpness`, `_threshold`, `blade_smoothness`, `blade_diffuse_strength`, `blade_ambient_strength`,
  `blade_env_reflection_intensity`); the hub shading (`hub_metallic`, `hub_smoothness`, `hub_specular_highlights`,
  `hub_environment_reflections`); `automatic_spreading`) in `Helicopter_Parameter.cs`, defaults = the template
  `Resources/HelicopterPack/Rotor_Blur`, tuned in the in-game menu and stored in the hand-tuned `<Name>_parameter_file.xml`
  (missing elements keep the defaults). The loader applies them to the `RotorBlurController` every frame; the blade count
  comes from the physics (`b`). The capture quality (spread samples, hub count, render texture sizes) stays in the
  template, because it sizes the buffers once at start. Blender only
  provides the blur geometry (`Rotor_Blade`, `Rotor_Blade_Bound`, `Rotor_Hub`, `Rotor_Hub_Bound` below `Empty_*_Blur`)
  and the low-rpm objects (tag collection `<ROTOR>_BLUR_LOW_RPM_OBJECTS_LIST`, chapter 5.1).
- Rotor cone animation is no physics either: `visual_effects/<rotor>_idle_deformation` [deg] and
  `<rotor>_running_deformation` [deg/N] for `mainrotor`, `tailrotor` and `propeller`. Above 150 rpm the cone angle is the
  rotor's thrust along its shaft times the running value; below, it goes from the negative idle value at 0 rpm to 0.
  Main rotor defaults: 2 and 0.02; tail rotor and propeller: 0. Tandem helicopters have to set the tail rotor values.
- 3D sound settings are no physics either: `audio_sources/motor`, `mainrotor`, `tailrotor`, `propeller`, `servo`
  (min/max distance, spatial blend, spread) in `Helicopter_Parameter.cs`, defaults = the Logo600SE_V3 scene values,
  stored in `<Name>_parameter_file.xml` and tunable in the in-game menu. They are applied to the audio sources of a pack
  every frame. OH-6 has them in its parameter file since step 2d (motor 10–50 m, spatial blend 0.995,
  spread 165°; main rotor 10–50 m, spatial blend 0.99, spread 0). Pitch and volume stay computed by the scripts.

## 8 Exporter (Blender)

Add-on `HelperFiles/Blender/io_export_helicopter_pack/` (version 0.6.2: licence id of the manifest from the first line
of `LICENSE.txt`; 0.6.1: `homepagelink` / `downloadlink`; 0.6.0: setup roughness/metallic maps packed into one
`roughness_metallic` texture, booster effects/sounds, `smoke`; 0.5.0: effects `hh_fx`, `hh_light_color_mirrored`,
channels merged by shared objects with parts, base pose keys; 0.4.0: KTX2 textures; 0.3.0: low-rpm tag collections,
transition speeds `hh_speed` / `hh_speed_reverse`; usage in its `README.md`). The old exporter
`HelperFiles/Blender/io_export_helicopter` (OBJ/FBX for the scene models) is removed since step 6; the standalone
mechanics exporters `io_export_helicopter_rotor_mechanics` are still there for reference.

| File | Content |
|---|---|
| `__init__.py` | add-on: File > Export > HoverHere Pack (option *Textures*: KTX2 / PNG-JPEG), sidebar panel "HoverHere" (Check Helicopter, Export, Procedural / Baked, Update Mechanics Frames; shows whether the KTX tool is found) |
| `run_hh_pack.py` | headless: `blender -b <file>.blend -P run_hh_pack.py -- report` or `-- export [--out <dir>] [--textures ktx2\|original]` |
| `hh_scan.py` | read-only scan: groups, setups, channels, clips, anchors, materials, paths, skinning, report |
| `hh_mechanics.py`, `hh_params.py` | kinematics XML, geometry XML, comparison with the parameter files |
| `hh_gltf.py`, `hh_manifest.py`, `hh_pack.py` | GLB export and check, manifest, pack folder |
| `hh_ktx2.py` | KTX2 / Basis Universal encoding of the GLB images and the setup textures (tool `ktx` of KTX-Software) |
| `hh_material_switch.py`, `hh_common.py` | procedural/baked switch, names and conversions |

- Output: the pack folder (default `<repository>/004_Pack/<Name>/`, configurable), not the Unity project. A previous
  pack of the same helicopter is replaced; any other non-empty folder is refused.
- All helicopters at once: `python HelperFiles/HelicopterPack/export_all_packs.py [--data <HoverHere-data>]
  [--blender <blender.exe>] [--only <id>…] [--report] [--textures ktx2|original]` runs `run_hh_pack.py` headless for
  every `HoverHere-Heli-*` folder (id from `005_Parameter/<id>_information_file.xml`; TEMPLATE and Common
  skipped). A Python error, a missing `.blend` or a missing KTX tool counts as failure; the Blender
  output of each helicopter goes to `004_Pack/export.log`.
- glTF settings: GLB, +Y up, apply modifiers, custom properties (extras), punctual lights, materials, images in their
  original format, animations as actions merged by action name (per armature, `export_anim_single_armature` off,
  slid to frame 0), skins with 4 influences, no cameras, no tangents (they produced validator errors on degenerate
  UVs; glTFast computes them), no mesh compression (later meshopt).
- Textures (V8, decided 2026-12-20): after the glTF export the images of the GLB are replaced by KTX2 / Basis
  Universal images (`KHR_texture_basisu` in `extensionsUsed` and `extensionsRequired`, no PNG fallback) and the setup
  textures are written as `.ktx2`. Tool: `ktx` of KTX-Software ≥ 4.3 (environment variable `HH_KTX`, `PATH` or
  `C:\Program Files\KTX-Software\bin`); without it the pack keeps PNG/JPEG and the report warns. Encoding: UASTC
  (quality 3, no RDO) with Zstandard 18 and a full mip chain (RDO was dropped 2026-12-20: it saved ~1 % size and cost
  quality; quality 4 takes 7× longer for 1 dB; the game transcodes to BC7, chapter 9); every file passes
  `ktx validate --gltf-basisu`. The texture type follows the use (rules of `KHR_texture_basisu`): base colour and
  emissive sRGB (BT.709), all other maps linear (primaries unspecified); RGB, RGBA only for a base colour with alpha on
  a non-opaque material (setup colour maps: on a non-opaque canopy material of the slot), red only for a standalone
  occlusion map. Sizes are resampled to a multiple of 4 (5462² → 5464²), 16-bit images are stored with 8 bits.
  Byte-identical images used the same way become one image (Blender writes one image per datablock, copies
  included); an image used as colour and as data is stored twice; a texture used both ways is split.
- No permanent change of the scene, the file is not saved. Temporary during the export: a collection that holds all
  exported objects (so hidden collections need no unhiding), local copies of collection instances, detached actions
  of objects outside channels, constant keys for the base pose of posed bones (5.6), the baked material look.
- After the export the GLB is checked against the manifest (every referenced node and clip exists), duplicate
  animation channels are removed and the report lists all files.
- Validation, reported in the console and the operator report:
  - error: two actions of the same clip kind in one channel; a missing origin empty, mechanics point or library; a
    material with only one of `HH_Procedural` / `HH_Baked`, or an `HH_Baked` that is no Principled BSDF;
  - warning: unrecognised `*EXPORT*` collection names; unrecognised `*LOW_RPM*` collection names (a misspelt tag
    collection leaves the blur without low-rpm objects); procedural material nodes; more than 4 bone influences;
    mechanics origin ≠ rotor empty (> 0.1 mm) or axes empties ≠ points; geometry ≠ parameter files; actions stashed
    twice; pilot clips that are not on the pilot armature; missing textures; absolute paths or paths leaving the
    repository (links into `HoverHere-Heli-Common` are allowed, Blender's own asset libraries are ignored); an
    unknown `hh_fx` or `hh_fx` on an object that is no empty; an unknown `hh_fx_trigger` or one without `hh_fx`; an
    unknown `hh_audio` role; an `hh_light_color_mirrored` that is no colour;
  - info: packed images (licence check), actions that are not exported, collection instances, merged channels with
    their parts, posed bones that get base pose keys, a light in a mirrored channel without
    `hh_light_color_mirrored` (both sides keep its colour) or with it outside a mirrored channel, the former spelling
    `hh_audio = booster_continous`.
- Test results 2026-12-19 (Blender 5.3.1): `Logo600SE_V3` → 15 files, 32 MB GLB in 3 s; `OH-6` (hh_scale 0.2) →
  26 MB GLB with pilot, doors and 8 clips. Khronos glTF Validator 2.0.0-dev.3.10: 0 errors for both (warnings: normal
  maps without tangents, skinned meshes below their armature, the 16-bit PNG `Scorpion_001.png`). Re-import into an
  empty Blender: all 175 objects of Logo600SE_V3, world positions within 1 µm, orientations of rotor empties and
  mechanics axes exact, NexusXR at the place of its instance.
- KTX2 test 2026-12-20 (add-on 0.4.0, KTX-Software 4.4.2): `Logo600SE_V3` → 20 GLB images become 16 KTX2 images (5
  identical copies stored once, the JPEG `Zahnrad` used as colour and normal map stored twice), plus 5 setup textures;
  21 files encoded in about 2 minutes (export 128 s in total), GLB 32.9 → 22.5 MB. glTF Validator: 0 errors (it does
  not know `KHR_texture_basisu` and warns about `image/ktx2`).
- Test 2026-12-21 (add-on 0.5.0, the `.blend` files after step 2d): `OH-6` 0 errors, 11 warnings (all data issues of
  chapter 13), GLB with 250 nodes, 10 lights, 8 clips; `Logo600SE_V3` 0 errors, 2 warnings (procedural material
  nodes, the missing setup 004 texture). Both `.blend` files are byte-identical after the export.

## 9 Unity loader (overview)

- `GltfImport` (glTFast) loads `<Name>.glb` asynchronously; a "Loading helicopter …" message is shown meanwhile and
  the simulation is paused until the pack is applied or has failed (flight input and the key actions that need a
  running simulation are blocked as in the pause menu).
- Instantiates below a root `<Name>` with the fixed axis compensation **[V1]**, builds the compatibility hierarchy
  (5.2), adds the components (audio sources with presets per role, lights with `Blinking`/`Landing_Lights`, rotor
  trigger boxes with `Helicopter_CollisionDetection`, `RotorBlurController`, effect prefabs, animation adapter),
  applies the setup and loads the parameters (chapter 7).
- glTFast finds its shaders with `Shader.Find` while it loads a pack, and a player only contains the shaders and
  keyword variants that assets of the build use. Placeholder materials in `Resources/HelicopterPack/glTFast_Variants`
  (one per glTFast shader, keyword set and render queue of the packs shown, plus the keyword sets of the low-rpm
  dither copies the rotor blur makes of pack materials) keep them in the build. Logo600SE_V3 needs three:
  `glTF-pbrMetallicRoughness` opaque without keywords and with `_TEXTURE_TRANSFORM` (KTX2 textures, see below), and
  `UnityGLTF/PBRGraphDither` with `_TEXTURE_TRANSFORM_ON`; OH-6 adds `glTF-pbrMetallicRoughness` transparent (queue 3000,
  `_SURFACE_TYPE_TRANSPARENT`) for the window glass. Materials with `KHR_materials_transmission` (glass) are built by
  `HelicopterPackMaterialGenerator` (glTFast's URP generator, passed to `GltfImport`) as alpha blending with the alpha
  of the glTF material: glTFast without the camera opaque texture picks a Premultiply mode it does not implement, so the
  glass would be opaque with a nearly invisible alpha. Development menu *Update glTFast Variant Materials From
  Shown Packs* (Play Mode, pack shown, all setups are inactive children and count) adds the placeholders of a pack
  with new material types (e.g. glass, alpha) and keeps the existing ones; a placeholder is a copy of the shown
  material without textures (a saved material takes its keywords from the toggle properties behind them). Creating
  assets in Play Mode reloads the scene materials the game fills at runtime (sky and ground turn grey until Play Mode
  is started again). **[V10]**
- Textures: the pack's KTX2 images (chapter 8) are decoded by glTFast with the package *KTX for Unity*
  (`com.unity.cloud.ktx`; transcoded in a job, mip chain from the file) through the glTFast add-on
  `HelicopterPackKtxLoader` (`HelicopterPackTextures.cs`), which transcodes to **BC7**. The package alone chooses by
  memory: RGB → DXT1 (BC1), RGBA → BC7. BC1 is too coarse for 4096² maps whatever the encoder does (UASTC quality and
  RDO change it by < 0.2 dB): Canopy_002_A 41.9 dB PSNR against the source PNG with BC1, 50.3 dB with BC7; the
  fuselage normal map 2.05° mean angle error with BC1, 0.77° with BC7; BC1 gives JPEG-like colour noise at labels. The
  loader keeps the package's choice for red-only maps (occlusion) and where BC7 is not supported; setup textures
  (`HelicopterPackSlot`) go through the same code. BC7 costs 21 MB per 4096² map with mip chain (BC1: 10.7 MB):
  Logo600SE_V3 14 textures, 94 MB on the GPU (BC1: 58 MB). KTX2 images keep the glTF orientation
  (top row first): glTFast shows them through a flipped texture transform (`_TEXTURE_TRANSFORM`, scale y −1), and
  everything that copies pack textures keeps that transform - the rotor blur materials (`_BaseMap_ST`) and the
  low-rpm dither copies (`_TEXTURE_TRANSFORM_ON` with its toggle property). PNG/JPEG images of older packs still load
  (mipmaps through `ImportSettings.GenerateMipMaps`, uncompressed). The project uses the gamma colour space, so
  textures are reported as `UNorm` and sampled without sRGB conversion, for PNG and KTX2 alike.
- Texture sampling (decided 2026-12-20): the scene model's textures have no mipmaps - they are always sampled at full
  resolution, which looks sharp (and aliased) - whereas the pack textures have a full mip chain and look blurred at
  distance (the label "Mikado" of the canopy). `HelicopterPackTextures.Apply_Sampling` sets `mipMapBias = -0.75` and
  `anisoLevel = 16` on every pack texture (GLB images after the load, setup textures when they are made;
  `ImportSettings.AnisotropicFilterLevel` is 16 too). −0.75 gives about the sharpness of the scene model without
  visible shimmering; −1 adds slight extra aliasing. The anisotropy level has an effect only in the quality
  levels that do not force it (*High*: per texture); where the quality level forces anisotropic filtering (*Ultra*,
  *Very High*) levels 1 and 16 look the same. `filterMode` is not the cause of the blur (the mip chain is).
- Diagnostics: glTFast reports through a `ConsoleLogger` (missing shaders, unsupported images; Logo600SE_V3 shows
  three informational notes about the optional Blender extensions `KHR_materials_specular`, `_anisotropy`, `_ior`).
  Every load logs one line (time per step, nodes, meshes, vertices, triangles, materials, textures with their GPU
  memory and formats, 16-bit textures by name, memory allocated) and an error if objects have no usable shader
  (magenta). Command line flag `-helicopter-pack-stats`: every 20 s the render counters, frame time and memory with
  the shown helicopter (scene model or pack, VR or not) - for the measurements on the VR PC; batches and draw calls
  are only counted by development players.
- The physics thread only receives numbers (parameters, positions); no Unity object is passed to it.
- Editor import of `.glb` assets: UnityGLTF (editor importer of the former scene helicopters) makes itself an
  override-only importer as soon as glTFast is installed, and glTFast would take over every `.glb` (new importer, new
  sub-asset ids, broken references). The Standalone scripting defines `GLTFAST_FORCE_DEFAULT_IMPORTER_OFF` and
  `UNITYGLTF_FORCE_DEFAULT_IMPORTER_ON` keep UnityGLTF the default importer; the runtime loader is not affected. Packs
  in `StreamingAssets` are not imported (`DefaultImporter`).
- Selection (since step 6; until then a switch `simulation/gameplay/helicopter_packs` chose between scene model and
  pack): when a helicopter is selected, its pack is loaded asynchronously into its empty slot (nothing is shown
  meanwhile - the GLB stays inactive until the stored setup's textures are read - and the simulation is paused; one pack loads at a time, a helicopter selected meanwhile is loaded
  afterwards), the compatibility hierarchy (5.2) is built and the helicopter is loaded again, the same sequence as the
  helicopter selection (`H` key). A pack that cannot be loaded or applied is reported and marked as failed; the default
  helicopter (Logo600SE_V3), else the next usable one, is loaded instead. Only the selected helicopter keeps its pack:
  selecting another helicopter releases the previous pack (meshes, materials, textures, sounds; `HelicopterPackSlot.Restore`);
  selecting it again loads the pack again. The last selection is saved as `active_helicopter_name` in the PlayerPrefs
  (the index `active_helicopter_id` of older versions is converted once). Tested 2027-01-01 with the 17 packs of the
  Step-4 batch: each loads (0.4–3.8 s in the editor) and switches all its setups, one slot active at a time.
- Mechanics: the mechanics scripts and the native physics read the kinematics XML of the pack (manifest `mechanics`
  of the group); without one the default kinematics `Resources/HelicopterPack/Default_*rotor_mechanics` (Logo600SE_V3)
  is used. The native physics is set up again after a pack is applied; this resets the motor state like a helicopter
  change. Until the first kinematics the parts keep their pose (the Blender rest pose) instead of the empty pose
  buffers (all parts at the rotor origin); mechanics objects created by a load get the current kinematics when they
  are attached, not only with the next physics step. Recorded per frame (reloads of scene model and pack, before
  step 6): no frame with a part at the origin.
- Setups: the `T` key cycles through the setups of the manifest and shows their objects
  (`LoadedHelicopterPack.Show_Setup`, through `HelicopterPackSlot.Apply_Setup` together with the textures, 5.4); no
  setup prefab of the scene model is instantiated. Tested with Logo600SE_V3, recorded per frame: 002 → 003 (other
  objects and texture) keeps 002 for 4–6 frames, then 003 appears with `003_A` in one frame; 003 → 004 (no file)
  switches at once with the embedded texture; 000 → 001 → 002 in quick succession shows only 002.
- Blur: each blur group gets its own `RotorBlurController` with the pack's blur meshes and low-rpm objects (5.2); the
  per-helicopter tuning comes from the parameters as before. Compared with the scene model at 0 and 1450 rpm.
- Lights: every manifest light gets range / intensity (5.3) and `Blinking` or `Landing_Lights`; a light in a mirrored
  channel exists twice (`LoadedHelicopterPack.Instances`), its copy gets `hh_light_color_mirrored`. Scene effects
  without geometry in a kept container stay in place while the pack has none of their kind (lights while the pack has
  no lights, particle systems while it has no `hh_fx`); the pack wrapper stays the first child
  (`Helicopter_Model.GetChild(0)` is the helicopter object). Tested with a test pack (3 lights added to the Logo in
  memory, exported to a temporary folder) and with OH-6 after step 2d: 11 lights (the skid light on both skids, red /
  green, following the skid bone), colour, range and intensity equal the scene lights; setup 000 shows the tail and
  landing lights, not the MD500E ones.
- Effects: every `hh_fx` anchor gets an instance of the game prefab (5.11), also in mirrored copies. Tested with OH-6:
  the heatwave plays behind the exhaust, lossy scale (0.3, 0.6, 1) as the scene's. Bell222 (2026-12-31): the
  afterburners are off after loading, on and off with the booster helpers, same direction as the scene's, the booster
  sounds play from the new `Booster` node; switching to another helicopter brings the scene `Booster` node back.
- Audio: the loader reads the pack's `audio/*.wav|ogg` (`UnityWebRequestMultimedia`). With sounds in the pack the
  scene model's `Audio Source …` objects wait in the holder and the pack's sources are created (5.3; motor and, with
  mechanics, servos 0–3 always, because the scripts look them up without a null check); without sounds the scene
  sources stay. Compared with the scene model: same clips, same pitch/volume from the scripts, same 3D values. OH-6
  (step 2d): the main rotor source plays `OH-6_rotor` at the hub (`hh_audio_clip`), the 3D values come from its
  `audio_sources`.
- Strike boxes: every `hh_collider` empty gets a trigger `BoxCollider` (edge length `hh_collider_size` × node scale),
  its own kinematic `Rigidbody` (so the crash is reported once) and `Helicopter_CollisionDetection`; the own box of the
  scene container above it is switched off while the pack is applied. Without boxes in the pack the scene boxes stay.
  Tested with a test pack whose box empties were computed from the scene boxes: corners equal within 0.000 mm while
  the rotors turn, an obstacle in the rotor disk ends the flight, the scene boxes are on again after switching off.
  With the boxes transferred into the `.blend` files (step 2d) the pack boxes equal the scene boxes (centre and size
  in the container frame; Logo600SE_V3 main rotor 1.3 × 0.02 × 0.1291 m, tail rotor 0.21 × 0.0198 × 0.0373 m; OH-6
  main rotor, tail rotor and fuselage) and the scene boxes are switched off.
- Canopy textures: after the setup objects the slot applies the setup's textures (5.4). In the editor the largest
  frame of a `T` press is 70–108 ms (38 ms without switching; measured with PNG files, decoded off the main thread, the
  upload of the 5462² textures stays on it), the new texture is on the material 5–8 frames later. A 5464² canopy
  texture as KTX2 (DXT1 with mipmaps) takes about 20 MB (BC7 since 2026-12-20: 40 MB), as PNG about 160 MB uncompressed. Setups 000–004 with KTX2
  files compared with the PNG pack (V2 views): equal apart from the rotor's rest angle.
- Animations: every channel of the manifest gets its node with a `HelicopterPackChannel` (5.6), mirrored channels
  a mirrored copy. The setup shows its channels (a setup-specific channel replaces the general one of the same role)
  and their parts of this setup (in the copies too) and hands their `HelicopterAnimator`s to `Helicopter_Main` by role
  (`gear_left` → `animator_wheels_left`, …, `pilot`, `doors`, `speed_brake`, `special`); gear, doors and speed brake
  get their current state at once. Tested with Logo600SE_V3 against the setup prefabs of the scene model (deflection
  driven directly, the gear raised through the game's `wheels_status`), see V4 and V9.
- Not yet in pack mode: `hh_gear_fixed_lowered` (5.4, replaces `Wheel_Only_Allowed_Lowered`; neither exporter nor
  loader yet, no Logo600SE_V3 setup needs it).
- Parameters (chapter 7): default sets from the pack's parameter files, geometry overlay after every load and for the
  rest poses, `parameter_schema_version` check. Tested with a test pack (marker `mass_total` in its default file,
  tail rotor moved by 5 mm in its geometry file) and a saved user set with another `mass_total` and tail rotor `posLH`:
  switched off the files equal the ones from `Resources` byte for byte and the user set is used as before; switched on
  (at runtime and at start-up) the default sets come from the pack, the user set keeps its `mass_total` but gets the
  pack's `posLH`, and with the exported geometry the rotor empties sit on their container origins within 0.0002 mm
  although the user set has an outdated `posLH`.
- Code: `Assets/Scripting/HelicopterPack/` (`HelicopterPackManifest`, `HelicopterPackLocator`, `HelicopterPackLoader`,
  `HelicopterPackSlot`, `HelicopterPackChannel`, `HelicopterAnimator`, `HelicopterPackEffect`,
  `HelicopterPackDiagnostics`, `Helicopter_Main_Packs` – the pack part of `Helicopter_Main`), effect prefabs in
  `Assets/Resources/HelicopterPack/Effects/` (with the heatwave material and textures), development menu
  *HoverHere > Helicopter Packs* (copy the Logo600SE_V3 pack from `HoverHere-data` into `StreamingAssets/Helicopters/`,
  glTFast variant materials). The V1/V3 reports and the "load next to the scene model" command were removed with the
  scene models in step 6.
- `HelperFiles/HelicopterPack/copy_packed_from_HoverHere_data.bat [HoverHere-data folder] [/nopause]` copies all
  exported packs (`HoverHere-Heli-*/004_Pack/<id>/` with `<id>_pack.xml`, except Common, TEMPLATE and the ids in
  `EXCLUDE_IDS`, currently none) into `StreamingAssets/Helicopters/<id>/`. It mirrors each pack folder
  (robocopy `/MIR`), so files of an older export are deleted, but it keeps Unity's `.meta` files; exit code 1 on error.

## 10 Distribution and repositories

- Per helicopter a public repository `HoverHere-Heli-<Name>` (`001_Documents/SOURCES.md` with links only,
  `002_3D_Model`, `003_Audio`, `004_Pack` (git-ignored, exporter output), `005_Parameter`, `006_Measurements`) and
  a private repository for research material (web images, manuals, third-party recordings).
- Parts used by several helicopters (e.g. the NexusXR receiver) live in the repository `HoverHere-Heli-Common`
  (`001_3D_Model/NexusXR.blend`). A helicopter `.blend` links them with a relative path
  (`//..\..\HoverHere-Heli-Common\001_3D_Model\NexusXR.blend`), so all repositories are cloned side by side into one
  folder (e.g. `HoverHere-data`). Only the Blender sources depend on Common: the exporter writes the linked objects
  into each GLB, so every pack stays self-contained.
- Each helicopter repository has a `.gitignore` for `004_Pack/` and Blender backups (`*.blend1`, `*_backup_*.blend`);
  OH-6 also ignores its reference images `002_3D_Model/Images/`.
- `HelperFiles/HelicopterPack/create_repositories.py` (Python 3.8+, git ≥ 2.31, 7-Zip) creates and updates these
  repositories from `HoverHere-data`; without `--execute` it only prints what it would do. Per folder it
  - takes the id from `005_Parameter/<id>_information_file.xml` and renames the folder to `HoverHere-Heli-<id>`
    (e.g. `HoverHere-Heli-Belll222` → `HoverHere-Heli-Bell222`); `TEMPLATE` is skipped
    (`--exclude`) unless it is named with `--only`, which selects repositories;
  - packs every `.psd` (GitHub rejects files over 100 MB) with 7-Zip Ultra into `<file>.psd.7z`, or into 90 MB volumes
    `<file>.psd.7z.001…` if the archive is larger than 95 MB; only new or changed PSDs are packed again. The `.psd`
    files themselves are git-ignored; `unzip_psds.bat` (generated) unpacks all archives after cloning and never
    overwrites existing PSDs (`-aos`);
  - writes the README header (title, name, preview image `005_Parameter/<id>_preview_image.jpg`), refuses files over
    95 MB, commits as `zulugithub <zgrad@web.de>` and pushes branch `master` without force.
  - Repositories are created **private**; `--public <id>…|all` creates them public. The visibility of an existing
    repository is never changed. The token comes from `GITHUB_TOKEN`, `GH_TOKEN` or `gh auth token`, must belong to
    the owner and is only passed to git through environment variables (never stored in `.git/config`).
  - Release downloads (below) need public repositories: the game reads release assets without a token.

### 10.1 Releases

- A release of `HoverHere-Heli-<Name>` has the tag `v<version>` (`<version>` of the manifest, i.e. of
  `005_Parameter/<Name>_information_file.xml`; letters, digits, `.`, `_`, `-`) on branch `master` and two attached
  files: `<Name>.zip` with the folder `<Name>/` (the whole pack `004_Pack/<Name>/`) and `<Name>_preview_image.jpg`.
  The zip is not part of the git history. A changed pack gets a new version: the game only offers versions that are
  newer than the installed one.
- `HelperFiles/HelicopterPack/create_releases.py` (Python 3.8+, no other tools) does this for all helicopters:
  reads the exported pack (run the exporter first), builds `<data>/_release_zips/<Name>.zip` (same files → same bytes
  and SHA-256), creates the release if its tag does not exist, uploads both files (files already uploaded with the same
  content are kept; a different file of the same name is refused, `--replace` overwrites it) and writes the catalog
  entry (10.2). Without `--execute` it only builds the zips and prints what it would do. Private repositories get their
  release but no catalog entry. It waits and retries when GitHub's (secondary) rate limit blocks a request, and waits
  one second between requests that create something. Options: `--only <Name>…` (also processes excluded ids),
  `--exclude` (default `TEMPLATE`, used without `--only`), `--min-game-version`, `--notes`,
  `--local-only` (no GitHub access: for releases made by hand it
  builds the zips and writes the catalog entries with the download addresses GitHub gives these files).
- Script, step by step (PowerShell, in `HelperFiles\HelicopterPack`):
  1. Export the packs (Blender exporter or `export_all_packs.py`); check `<version>` in the information files.
  2. `$env:GITHUB_TOKEN = "<token>"` (classic token with scope `repo`, or fine-grained with Contents read/write
     for the helicopter repositories; not needed if `gh auth login` was done).
  3. `python create_releases.py` – dry run: read the planned steps and warnings.
  4. `python create_releases.py --execute` (or `--only AH56_Cheyenne`).
  5. Commit and push `HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml`: the game reads it from GitHub.
- Launcher: `WorkflowHelper\Publish_Helicopters.bat [<Name>…] [/public] [/reposonly] [/releasesonly] [/yes]` runs
  `create_repositories.py` and then `create_releases.py`, each first as a dry run and then with `--execute` after a
  confirmation (`/yes` skips the questions). It first warns about packs older than their sources (`002_3D_Model`,
  `003_Audio`, `005_Parameter`) and about helicopters that were never exported, uses `HH_GITHUB_OWNER` as `--owner`
  if set, and finally prints the git commands for the changed `catalog.xml` (it does not commit it).
- By hand, per helicopter (GitHub web page):
  1. `python create_releases.py --local-only --only <Name>` builds `HoverHere-data\_release_zips\<Name>.zip`.
  2. Open `https://github.com/zulugithub/HoverHere-Heli-<Name>` → *Releases* (right side) → *Create a new release*
     (or *Draft a new release*).
  3. *Choose a tag*: type `v1.0` (the pack version with a leading `v`) → *Create new tag: v1.0 on publish*; target
     `master`. Title e.g. `AH-56 Cheyenne 1.0`, some text.
  4. Drag `<Name>.zip` and `004_Pack\<Name>\<Name>_preview_image.jpg` into *Attach binaries*; wait until both uploads
     are finished. Keep the file names.
  5. *Publish release* (not *pre-release*, not *draft*).
  6. `python create_releases.py --local-only --execute --only <Name>` writes the catalog entry with the zip's size and
     SHA-256 (the zip must be the uploaded one: do not export in between). Commit and push `catalog.xml`.
  7. To make a private repository public: *Settings* → *General* → at the bottom *Danger Zone* → *Change visibility*
     → *Make public*.
- A wrong file in a release: delete the asset in the release (*Edit* → the trash icon at the file) and upload the
  right one, or delete the whole release (its tag stays: delete it under *Tags*). Better: raise the version.

### 10.2 Catalog

`HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml` in the game repository (written by `create_releases.py`,
sorted by id, UTF-8 with LF):

```xml
<stru_helicopter_catalog format_version="1" updated="2027-01-02T10:00:00Z">
  <helicopter>
    <id>AH56_Cheyenne</id>  <name>AH-56 Cheyenne</name>  <author>zulu</author>  <version>1.0</version>
    <date>22.09.2020</date>  <info>…</info>  <license>CC-BY-NC-4.0</license>  <homepagelink>…</homepagelink>
    <format_version>1</format_version>  <parameter_schema_version>1</parameter_schema_version>
    <min_game_version>2027.01.01</min_game_version>   (optional)
    <zip_url>https://github.com/zulugithub/HoverHere-Heli-AH56_Cheyenne/releases/download/v1.0/AH56_Cheyenne.zip</zip_url>
    <zip_size>62972521</zip_size>  <zip_sha256>694c…</zip_sha256>
    <preview_url>…/v1.0/AH56_Cheyenne_preview_image.jpg</preview_url>   (optional)
  </helicopter>
</stru_helicopter_catalog>
```

- The game knows three copies: the built-in one (shipped with the build), the one cached from the last download
  (`<persistentDataPath>/HelicopterDownloads/catalog.xml`) and the one on GitHub
  (`https://raw.githubusercontent.com/zulugithub/HoverHere/master/HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml`,
  fetched in the background at start-up). The one with the latest `updated` (UTC) is used. New helicopters and
  updates appear without a game update.
- An entry is offered only if `format_version` equals the pack format of the game, `parameter_schema_version` is not
  newer than the game's parameter schema and `min_game_version` is not newer than `Application.version`; versions are
  compared number by number (`1.10` > `1.9`, a leading `v` is ignored).
- Command line: `-helicopter-catalog <url>` reads another catalog (`file:///…` for tests), `-helicopter-catalog none`
  does not download it.

### 10.3 Download and update in the game

- Helicopter selection (hold `H`): a helicopter of the catalog that is not installed is listed at the end with a faded
  preview and *Download (size)*; an installed helicopter with a newer version in the catalog gets *Update to X
  (size)*; with two or more helicopters to download, *Download all* is the first entry. At start-up a message names
  the helicopters that can be downloaded (once per helicopter, PlayerPrefs `helicopter_catalog_offered_ids`).
- Downloads run one after another (`Helicopter_Main_Packs_Download.cs`, `HelicopterPackInstaller.cs`): zip into
  `<persistentDataPath>/HelicopterDownloads/` with progress → size and SHA-256 check → unpacking on a worker thread
  into `HelicopterDownloads/staging/` (entries leaving the folder, more than 20000 entries or 8 GB are refused; the
  manifest id and the model file are checked) → the old folder `<persistentDataPath>/Helicopters/<Name>/` is moved to
  `HelicopterDownloads/trash/` and the new one moved in (undone on failure). A new helicopter gets its slot at the end
  of the list and its default parameter files; the shown helicopter is released before and loaded again after the
  update. Staging and trash are cleaned at the next start. Errors are shown as a message and on the button.
- Downloaded previews of helicopters that are not installed are cached in `HelicopterDownloads/previews/`.

### 10.4 Rescan and remove in the game

- Each time the helicopter selection opens, the pack folders are scanned again (`Helicopter_Main_Packs_Manage.cs`,
  `Helicopter_Packs_Rescan`). A new pack (copied by the exporter's *Copy to Game* or by hand) gets a slot at the end of
  the list and its default parameter files. A slot whose pack is gone is removed. A pack whose manifest changed
  (folder, time or size) gets new default parameter files, and it is loaded again if it is the shown helicopter.
- A downloaded pack (`<persistentDataPath>/Helicopters/<Name>/`) has a *Remove* button (two clicks within 4 s). The
  shown helicopter is released, the folder is moved to `HelicopterDownloads/trash/` and deleted
  (`HelicopterPackInstaller.Remove`), then the folders are scanned again: a built-in pack of the same id takes over,
  otherwise the slot disappears. The parameter files of the user are kept.
- The last entry, *Helicopter folders*, shows the download and built-in folders and opens them in the file manager.

### 10.5 Create a new helicopter

- `HelperFiles/HelicopterPack/new_helicopter.py <Id> --base <BaseId> [--name] [--author] [--info] [--data]
  [--blender] [--game-data] [--dry-run]` (launcher `WorkflowHelper\9_New_Helicopter.bat`, which asks for missing
  values, afterwards offers the export into the game and opens the new `.blend`) creates
  `HoverHere-data/HoverHere-Heli-<Id>/` from an existing helicopter.
- Checks before anything is written: `<Id>` contains only letters, digits, `_` and `-`, is not `common` or `template`
  and is not used yet (data folder or id of an information file, built-in pack in `StreamingAssets/Helicopters`, entry
  in `catalog.xml`, downloaded pack in `<persistentDataPath>/Helicopters`). The base needs `002_3D_Model/<BaseId>.blend`.
- Copied: the standard files of `HoverHere-Heli-TEMPLATE` (`README.md`, `.gitignore`, `001_Documents/SOURCES.md`,
  `006_Measurements/README.md`), `CREDITS.md` and `LICENSE.txt` of the base (the copied parts keep origin and licence;
  a licence other than the template's gives a warning to adapt the README licence section), and `002_3D_Model`,
  `003_Audio`, `005_Parameter` recursively. Files named `<BaseId>_…` or `<BaseId>.<ext>` (case-insensitive) are
  renamed to `<Id>_…` / `<Id>.<ext>`. Not copied: Blender backups (`*.blend1`, `*_backup_*.blend`, `quit.blend`),
  `*.psd.7z*`, `unzip_psds.bat` (the PSDs are copied unpacked – run `unzip_psds.bat` of the base first) and the base's
  information file.
- Written: a new `005_Parameter/<Id>_information_file.xml` (name, author of the base unless given, today's date,
  version 1.0, info "Based on <base name>.") and the README header (as `create_repositories.py`).
- Blender (`--blender`, default `HH_BLENDER`; the launcher finds an installed Blender itself) opens the copied `.blend`
  in the background and points all images named or stored as `<BaseId>_…` to the renamed files; it keeps relative paths,
  libraries (e.g. Common) and packed images, keeps the compression of the base file and warns about absolute paths,
  missing image files and libraries inside the base repository. Only images are renamed; objects and meshes keep
  their names.
- On any error the new folder is deleted again. `--dry-run` only prints the steps. The new repository is a local
  folder; `Publish_Helicopters.bat <Id>` (10.1) creates it on GitHub.

## 11 Source files and licences

- A public `.blend` must not contain packed third-party data (Blender: File → External Data → Report Missing / Unpack).
- Reference images stay external: `OH-6.blend` references `//Images/…` (not packed) – that folder belongs to the
  private repository.
- All paths in a `.blend` are relative; textures lie next to the `.blend` (`//<file>`). `Logo600SE_V3.blend` and
  `NexusXR.blend` were converted on 2026-12-19 (absolute `D:\…`, `F:\…`, `C:\Temp\…` paths and paths leaving the
  repository replaced by `//<file>`; backups `LOGO600SE_V3_backup_20261219.blend`, `NexusXR_backup_20261219.blend`).
  Still missing next to `Logo600SE_V3.blend` (state of this PC): the unused `Logo600SE_V3_Fuselage_AO.png`, the setup 004 canopy
  texture `Logo600SE_V3_Canopy_004_A.png` and `Logo600SE_V3_Fuselage_003.png` (the former scene's retractable skid of
  setup 003 used it - yellow struts -, in the `.blend` the skid has the common material `Fuselage.001`, so the pack
  shows white struts). Both exist in the git history of the game repository before step 6 (commit `c9da18c` removed
  `HoverHere/Assets/Helicopters_Available/Logo600SE_V3/Resources/Logo600SE_V3_Setup_003|004/Textures/`). Several Logo600SE_V3 textures are stand-ins
  copied from the Unity project until the originals arrive. `OH-6.blend`: none of its textures lie next to the file
  yet, and the rotor disk images still point into the old Unity project (`//..\..\Git\…`).
- `NexusXR.blend` still references the images `HP0157.0114-GRY*` (from a former folder `Meshy_AI`, probably
  manufacturer product images). No material uses them; they must not be added to the public repository.
- Every repository has `LICENSE.txt` (CC BY-NC 4.0 legal code), a licence section in `README.md` and `CREDITS.md`,
  which lists every third-party or unclear item with origin and licence; unknown origins are marked and replaced
  over time. Helicopters based on a ShareAlike model use CC BY-NC-SA 4.0 instead: AH-1W_Super_Cobra, Bell206 and
  SA342_Gazelle are based on Animium models (CC BY-NC-SA 3.0).

## 12 Verification items (pilot: Logo600SE_V3)

| Id | Check | Status |
|---|---|---|
| V1 | glTFast axis conversion: helicopter, rotors and mechanics match the current scene with the fixed root rotation | done 2026-12-19: rotor, blur and motor empties 0.000 mm, shafts 0.000°; `MR_Empty_O` 0.387 mm (5.8), `TR_Empty_O` 0.011 mm, `Empty_Maingear` 0.887 mm along the shaft |
| V2 | Canopy texture swap with the `T` key for setups 000–004 | done 2026-12-19: scene model and pack captured from the same view for setups 000–004, canopy, fins and setup objects match (remaining differences then: skids, since V4/V9 equal; shading, V5); a quick double press applies only the last setup, no texture is leaked; switching the packs off restores the scene model without errors |
| V3 | Mechanics part frames equal the old OBJ parts (servo arms, rods, swashplate move identically) | done 2026-12-19 (V3 report: mesh bounds in the frame of each part node): all parts within 0.008 mm; `…_Mechanics_Fixed` / `…_Rotating` 0.387 mm (`MR_Empty_O`, 5.8), `Mainrotor_Servoarm_B2A2` 0.279 mm (Q8); in Play Mode swashplate, servo arms and rods follow the sticks and stay connected; blur meshes see 5.2. The report also lists the objects the scene model hides by hand (Logo600SE_V3: the simple tail rotor, now deleted from the `.blend`; one material part of `Blattlagerwelle-1`, kept visible) |
| V4 | Legacy additive layers: skid deflection; gear transition + deflection + rolling on a wheeled helicopter | Logo600SE_V3 done 2026-12-19 (skid mesh in the helicopter frame, scene setup prefabs vs pack, extreme points in 14 directions): fixed skid (setup 000) at deflection 0 / 0.5 / 1 within 0.001 mm; retractable skid (setup 003) lowered 0.87 mm and raised 1.28 mm apart - the GLB's end poses equal the transition ends, the bones sit at the same places and the moving bone has the same angle, so the rest is in the old FBX export; the same movements (deflection 12.6 / 6.3 mm, raising 56.2 mm), raised after 1.39 s (speed 3) as the controller (again 1.388 s = 4.167 s / 3 on 2026-12-21, after `hh_speed` was set again - a later save of the `.blend` had lost it); mid-transition ≤ 2.7 mm (the controllers start the transition after their end-pose clip). Wheeled helicopter: open |
| V9 | Mirrored skid equals the current `…_Right Variant` | done 2026-12-19: right side equals the scene model's right prefab as the left side does (0.001 mm fixed skid, same values as left for the retractable one) and equals the left side mirrored left-right (Blender XZ plane) within 0.001 mm |
| V5 | Transparency and sorting of canopy, blades and blur | Unity |
| V6 | Pilot skinning with 4 influences (OH-6) | exported, look in Unity |
| V7 | Bezier wires and antennas arrive as meshes | done (Blender re-import) |
| V8 | Load time, memory (`Logo600SE_V3.glb` is 32 MB with embedded textures) and VR draw calls | load time and memory done 2026-12-20 (IL2CPP release player, RTX 2000 Ada over Remote Desktop, which caps the frame rate at ~32 fps): pack loaded in 2.43 s (glTF 2.28 s incl. mipmaps, sounds 0.12 s, compatibility hierarchy 0.03 s, editor 1.62 s), one frame of 235 ms during the load. 20 textures, uncompressed ARGB32 at their Blender size (canopy 5462²) with mipmaps: 646 MB on the GPU (scene model: 12 DXT1/DXT5 textures ≤ 2048, 20 MB); texture memory of the player 515 MB with the scene model, 1312 MB with the pack (the scene model's textures stay loaded, plus the setup canopy). Same player, scene model → pack: SetPass calls 87 → 92, triangles 1.17 M → 1.18 M, vertices 0.95 M → 1.09 M. KTX2 textures (chapter 8), measured 2026-12-20 with both players on the same PC in a disconnected Remote Desktop session (no frame cap, no audio device): PNG pack 1.94 s, 646 MB, player textures 1320 MB → KTX2 pack 1.28 s (glTF 1.23 s), 16 textures DXT1 with mipmaps, 58 MB on the GPU, player textures 599 MB (scene model alone 522 MB); GLB 32.9 → 22.5 MB. Texture quality 2026-12-20 (chapter 9: BC7, quality 3 without RDO): 14 textures BC7, 94 MB on the GPU, GLB 21.7 MB, pack loaded in 0.46 s in the editor. SetPass calls with the pack 32 → 38–40 (textured glTF materials now use the `_TEXTURE_TRANSFORM` variant, untextured ones not). VR draw calls: on the VR PC with `-helicopter-pack-stats` (a development player also counts batches and draw calls) |
| V10 | glTFast shaders survive shader stripping in a player build | done 2026-12-20: without measures the player contains no glTFast shader - `Shader.Find` fails, 127 objects of the pack get no material and render magenta; with the placeholder material (chapter 9) the pack renders as in the editor. Build with *Strict Shader Variant Matching* (only for the test): no missing glTF variant. Again with KTX2 textures (two more placeholders: glTF `_TEXTURE_TRANSFORM`, dither `_TEXTURE_TRANSFORM_ON`): the strict build misses exactly the variants it missed before. Side finding, independent of the packs: `Custom/ground` (`_MAIN_LIGHT_SHADOWS_CASCADE`) and `UnityGLTF/PBRGraphDither` (pass 1) miss variants that the player silently replaces |
| V11 | The 16-bit PNG `Scorpion_001.png` loads (convert to 8 bit when baking) | done 2026-12-20: glTFast decodes it (1707×1602, normal map of the motor material `Messing_Motor`) to ARGB32 in the editor and in the player, without a message; no conversion needed |
| V12 | Step 2d: lights, strike boxes, effects and sounds of the pack equal the scene model | done 2026-12-21 in Play Mode with packs exported from the saved `.blend` files (chapter 9: lights, effects, audio, strike boxes): OH-6 11 lights with the scene's colours, ranges and intensities, 3 strike boxes, heatwave, main rotor sound; Logo600SE_V3 2 strike boxes, unchanged sounds, retract speed (V4); no loader warnings |

## 13 Decisions and open questions

| Id | Question | Status |
|---|---|---|
| Q1 | Pilot figure: RenderPeople figure (passing on the 3D data forbidden) as game asset, a free figure, or ask RenderPeople? | a free figure: MakeHuman "Claudia" (CC0; jeans, boots and earrings CC BY 4.0) in `HoverHere-Heli-Common`, linked by the helicopters (chapter 5.9) |
| Q2 | OH-6 doors: which action is used, `Doors_Transition` or `Doors_Transition_002`? | both: `Doors_Transition` = front doors (short `A`), `Doors_Transition_002` = rear doors (long `A`), set with `hh_clip_transition` / `hh_clip_transition_rear` on `Animation_Doors` (chapter 5.6) |
| Q3 | Mechanics origin: `Empty_Mainrotor` (0.182387) or `MR_Empty_O` (0.182)? | `Empty_Mainrotor` is correct (chapter 5.8) |
| Q4 | May the user's saved parameter set override geometry parameters from Blender? | no, always from the pack, read-only in the menu (chapter 7) |
| Q5 | Licence for own models, textures and sounds in the packs | CC BY-NC 4.0 (the game code stays GPLv3; packs are separate data); CC BY-NC-SA 4.0 for helicopters based on ShareAlike models (chapter 11) |
| Q6 | `Armature_WELLE` (17 bones, in no collection) | not needed, ignored (chapter 5.1) |
| Q7 | OH-6 tail rotor: `OH-6.blend` gives z = −0.06574, `OH-6_parameter_file.xml` has −0.062 (3.7 mm) | open |
| Q8 | Logo600SE_V3 servo 3: the `.blend` differs from the committed `…_mainrotor_mechanics.xml` (0.6°) - is the `.blend` right? | the game and the `HoverHerePhysics` tests use the export from the `.blend` since step 6 (2027-01-01); confirmation by the author open |
| Q10 | Helper objects (`Controller_*` in Logo600SE_V3) end up in the pack: exporter rule or Blender? | Blender: only collection membership decides, no visibility rule in the exporter (5.1); remove them from the `*_EXPORT` collections |
| Q11 | OH-6 pilot shifted after the export (the glTF exporter puts bones that a clip does not key into their rest pose): fix in the `.blend` or in the exporter? | exporter: temporary base pose keys (5.6), the `.blend` stays as it is (2026-12-21) |
| Q12 | Lights on animated skids, effects such as the heatwave | lights parented to the skid bone, mirrored with the channel, `hh_light_color_mirrored` for the other side (5.3); effects are game prefabs placed at `hh_fx` empties (5.11) (2026-12-21) |
| Q13 | Channels of several setups that share an armature (OH-6 skids, doors) | one channel with parts per setup (5.6) (2026-12-21) |
| Q14 | Step 2d details for OH-6 | tail light on fin type A (setups 000–003); main rotor sound by `Audio_Mainrotor` with `hh_audio_clip`; `audio_sources` in the parameter files (2026-12-21) |

Found in `OH-6.blend` (state 2026-12-21, to fix in Blender; `hh_scale = 0.2` is set): collection names
`ANIMATION_DOORS_SETUP_001_EXPORT.` (trailing dot) and `_MAINROTOR_MECHANICS_EXPORT`, `…_OBJECTS`,
`_TAILROTOR_MECHANICS_EXPORT`, `…_OBJECTS` (leading underscore) are not recognised, so they are not exported;
`Stick_Forward` twice in the NLA of `Animation_Pilot`; `Stick_Right` is the active action of `Skids.003` instead of
being on the pilot armature; the NLA strips named `Yaw_Left` / `Yaw_Right` hold each other's action (the clips follow
the action names); `Stick_Collective` is also the action of `oh6_pedal_right` and `Window_Opening_Small_Front_Left`, `Yaw_Right`
of the pilot mesh (the glTF exporter prints about 1100 harmless "Invalid animation fcurve data path" lines, more since
the base pose keys); four meshes the glTF exporter reports as invalid (`Plane.010`, `Plane.012`, `Plane.013`,
`Plane.058`); the image `OH-6_Canopy_A_Bolts_Normal.jpg` is missing and the `Canopy` material uses a Bump node. The
main rotor strike box covers one blade pair, as the scene box does. The scene model's sound sources sit where the
Logo600SE_V3 ones are (probably copied), so the pack uses the defaults (5.3) instead.

## 14 Steps

1. Review of this specification; Q1 (pilot) is needed before OH-6, not before Logo600SE_V3.
2. Exporter for Logo600SE_V3 → pack in `004_Pack` – **done (add-on 0.1.0)**; the transfer of the scene's lights,
   strike boxes, effects, sounds and transition speeds into the `.blend` files (step 2d) – **done 2026-12-21** for
   Logo600SE_V3 and OH-6 (add-on 0.5.0, V12).
3. Unity loader next to the current path (switch in the settings), Logo600SE_V3 compared visually and in flight –
   **done**: loading (V1), compatibility hierarchy, switch, mechanics (V3), rotor blur, lights, audio, strike
   boxes, setups with canopy textures (V2), animations with mirrored channels (V4, V9), the parameters of the pack
   (chapter 7), the player build checks (V8, V10, V11), KTX2 textures and the release of unselected packs
   (chapter 9); flight/VR test by the user 2026-12-20.
4. Parity: setups, animations, lights, audio, blur, mechanics; OH-6 as second helicopter, then the batch –
   **done 2026-12-31** for 17 helicopters (all except RAH66_Comanche, unfinished): booster/afterburner, smoke,
   roughness/metallic setup maps, blur tuning parameters, pause while a pack loads, selection from the packs.
5. Repositories, releases, catalog, first-start download – repositories **created 2027-01-01**
   (`create_repositories.py`); `create_releases.py`, `catalog.xml`, the download and update in the helicopter
   selection **done 2027-01-02** (chapter 10, tested with local zips); the first releases are made by the user.
6. Remove the old path – **done 2027-01-01**: empty slots created at start-up (6b), no `Resources` fallbacks and no
   switch (6c), `Helicopters_Available` empty in `Main.unity` (6d), the scene models, missiles and the old exporter
   `io_export_helicopter` removed from the repository, the Logo600SE_V3 pack tracked, `HoverHerePhysics` tests and
   tools read it (6e).
