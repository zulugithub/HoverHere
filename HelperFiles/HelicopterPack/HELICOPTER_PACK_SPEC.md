# HoverHere Helicopter Pack – Specification

Status: **draft 0.4 for review** (decisions of 2026-12-19 included, chapter 13) – implemented so far: the material
switch of chapter 5.7.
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
  Logo600SE_V3_pack.xml                    manifest (generated)
  Logo600SE_V3.glb                         geometry, materials, embedded textures, animations, lights, anchors (generated)
  Logo600SE_V3_default_parameter.xml       hand-tuned physics overlay (from 005_Parameter)
  Logo600SE_V3_geometry_parameter.xml      rotor positions/orientations from Blender (generated)
  Logo600SE_V3_mainrotor_mechanics.xml     kinematics (generated, optional)
  Logo600SE_V3_tailrotor_mechanics.xml     kinematics (generated, optional)
  setups/000/Logo600SE_V3_Canopy_000_A.png per-setup swap textures, loaded when the setup is selected
  audio/Logo600SE_V3_motor.ogg             sounds (wav or ogg)
  Logo600SE_V3_preview_image.jpg
  LICENSE.txt
  CREDITS.md                               origin of every texture and sound
```

- `<Name>` is the helicopter id used today (`helicopter_name`, PlayerPrefs keys like
  `SavedSetting____Logo600SE_V3____...`). It must never change.
- The id is the file name of the `.blend` without extension, case-sensitive: `Logo600SE_V3.blend` → `Logo600SE_V3`,
  `OH-6.blend` → `OH-6`. The scene custom property `hh_name` overrides it, if ever needed.
- Built-in packs live in `StreamingAssets/Helicopters/<Name>/`, downloaded packs in
  `<persistentDataPath>/Helicopters/<Name>/`.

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
- glTFast converts right- to left-handed by mirroring one axis. The loader compensates with one fixed rotation of the
  pack root (expected: 180° about Unity Y). **[V1]**
- Note: the line "location, unity, left handed" in today's `rotor_export_info.txt` actually contains the physics
  (right-handed) value; that is the value that was copied into `posLH`.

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
| `MAINROTOR_EXPORT` + `Empty_Mainrotor` | main rotor (shaft = empty Y axis) | `Mainrotor_Model` |
| `TAILROTOR_EXPORT` + `Empty_Tailrotor` | tail rotor, or rear rotor of a tandem | `Tailrotor_Model` |
| `PROPELLER_EXPORT` + `Empty_Propeller` | pusher propeller (AH56 Cheyenne) | `Propeller_Model` |
| `*_BLUR_EXPORT` + `Empty_*_Blur` | rotor blur geometry | `<Rotor>_Blur` (+ `RotorBlurController`) |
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

Curves with geometry (wires, antennas) are exported as meshes. **[V7]**

### 5.2 Compatibility hierarchy

In the first step the loader creates the GameObject names the current scripts search for (table 5.1), so that
`Helicopter_Main`, `Helicopter_Rotor` and the mechanics scripts keep working. Mechanics parts are renamed by rule:
`MR_<Part>` → `<Name>_Mainrotor_<Part>`, `TR_<Part>` → `<Name>_Tailrotor_<Part>` (e.g. `MR_Servoarm_B0A0` →
`Logo600SE_V3_Mainrotor_Servoarm_B0A0`, the name `Helicopter_Mainrotor_Mechanics.cs` looks for). The node that gets the
part name is its axes empty (`MR_Empty_Axes_A0`), the mesh stays its child. **[V3]**

`Animator` calls in `Helicopter_Main.cs` are replaced by a small adapter with the same parameter names
(`Wheel_Status`, `Wheel_Deflection`, `Wheel_Rolling`, `Wheel_Steering`, `DoorsStatus`, `DoorsRearStatus`,
`Speed_Brake_Status`, `stick_forward`, …), because glTFast creates legacy `Animation` clips instead of Animator
controllers (chapter 5.6). Later the `GameObject.Find` lookups are replaced by one component per helicopter instance
(needed for several helicopters at once).

### 5.3 New: anchors via custom properties `hh_*`

Custom properties on objects are exported as glTF `extras` and read by the loader. Existing empties are reused; a new
empty is only added where Blender has nothing yet. An anchor inside a `SETUP_nnn_EXPORT` collection exists only in
that setup (this replaces e.g. the hard-coded "afterburner only in setup 0" in `Helicopter_Main.cs`).

| Property | On | Values | Replaces in Unity |
|---|---|---|---|
| `hh_audio` | empty | `motor`, `mainrotor`, `mainrotor_stall`, `tailrotor`, `tailrotor_stall`, `propeller`, `propeller_stall`, `servo_0`…`servo_3`, `booster`, `booster_continuous` | `Audio Source …` objects |
| `hh_audio_clip` | same | file name in `audio/` (default `<Name>_<role>`) | clip assigned in the inspector |
| `hh_light` | Blender light (point/spot) | `position_blinking` (0.5 s on / 1.0 s off), `landing` | `Point Light …` + `Blinking.cs`, `Landing_Lights.cs` |
| `hh_fx` | empty | `afterburner` (game prefab, +Y = exhaust direction) | `Booster/Afterburner_Left/Right` particle systems |
| `hh_fx_trigger` | same | `booster` | code that switches the afterburner on |
| `hh_mirror` | armature of a gear/skid channel | `Y` (mirror plane Blender XZ) | `…_Right Variant.prefab` (scale z −1, rotation 180°) |
| `hh_material` | material | `rotor_disk_top`, `rotor_disk_bottom`, `rotor_blades`, `rotor_blur` | special shaders/materials (chapter 5.7) |
| `hh_clip_<channel>` | armature | action name | explicit clip choice when the name rule (5.6) is ambiguous |

Defaults that make most anchors unnecessary:

- Audio without `hh_audio` empty: `motor` at `Empty_Motor`, `<rotor>` and `<rotor>_stall` at `Empty_<Rotor>`,
  servos at the servo arms of the mechanics.
- Rotor strike trigger boxes (today `BoxCollider` + `Helicopter_CollisionDetection` on `Mainrotor_Model` and
  `Tailrotor_Model`, e.g. 1.3 × 0.02 × 0.129 m) are generated from the bounding box of the rotor geometry.
- Missile pylons keep their names `missile_pylon_000` … inside the setup collection.

Lights: neither `Logo600SE_V3.blend` nor `OH-6.blend` contains Blender lights; the Unity point lights of
`Main.unity` can be transferred into the `.blend` files by script.

### 5.4 Setups (`T` key)

- Setup ids come from `SETUP_nnn_EXPORT`. Visible in setup nnn: all always-visible collections plus the objects of
  `SETUP_nnn_EXPORT` and of every `*_SETUP_nnn_EXPORT` collection.
- A setup-specific channel (e.g. `SKIDS_LEFT_SETUP_003_EXPORT`, retractable skid) replaces the general channel
  (`SKIDS_LEFT_EXPORT`) while that setup is active – the same rule as today.
- Optional collection properties, copied into the manifest: `hh_setup_name` (shown in the UI) and
  `hh_gear_fixed_lowered` (replaces the Animator parameter `Wheel_Only_Allowed_Lowered`).
- Canopy texture swap: materials named `Canopy_A` … `Canopy_F` (a Blender suffix `.001` is ignored), also on rotors,
  get the files `setups/nnn/<Name>_Canopy_nnn_X.png`, `_Canopy_Roughness_nnn_X`, `_Canopy_Metallic_nnn_X`,
  `_Canopy_AO_nnn_X` (today's names). A missing file keeps the texture embedded in the GLB. This also replaces the
  EC135 / AH56 special case in `Load_Helicopter_Different_Setups`. **[V2]**
- Setup-specific objects with their own material (e.g. `Canopy_NEW` in setup 003) carry their textures in the GLB.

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

- Candidate actions of an armature: its active action and its NLA strips (also stashed actions); further actions only
  via `hh_clip_<channel>`. The existing names already follow the rule (`Setup_001_Armature_Skid_Left_Deflection`,
  `Setup_003_Armature_Skid_Left_Transition`, `Stick_*`, `Yaw_*`). If a rule matches two actions (OH-6:
  `Doors_Transition` and `Doors_Transition_002`) the exporter stops and asks for `hh_clip_<channel>`. **[Q2]**
- Mirroring: for an armature with `hh_mirror` the exporter adds a mirrored copy (right side) with the same clips to the
  GLB. The copy only exists during the export; in Blender one animation is maintained, as with the Unity variants
  today. **[V9]**
- Unity side: glTFast creates legacy `Animation` clips at runtime. Layers via `AnimationState.layer`, additive via
  `AnimationState.blendMode`, driven clips with `speed = 0` and `normalizedTime` set every frame. Toggle clip speed
  follows `landing_gear_main_transition_time_gear` + `…_bay` as the collision detection does. **[V4]**

### 5.7 Materials

- Principled BSDF with image textures becomes glTF PBR (metallic-roughness). The look changes slightly against the
  current URP/Lit specular-setup materials; Blender becomes the reference.
- Not exportable: procedural nodes (Bevel, Noise, Bump from noise, Checker, Color Ramp, Mix Shader). In
  `Logo600SE_V3.blend` this concerns 10 of 76 materials: `Black`, `Hobbywing`, `Hobbywing_Metallic`, `Kugelgelenk`,
  `Kunstoff_Schwarz.001`, `Kunstoff_Schwarz.005`, `Messing_Motor`, `Schrauben_Schwarz`, `Wire_Tricolor`, `Zahnrad`.
  Options: bake them (`HelperFiles/Blender/bake_maps/bake.py`) or accept the simplified look. The exporter lists them.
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

- The two mechanics exporters (`io_export_mainrotor_mechanics_2_hoverhere.py`, `io_export_tailrotor_…`) become
  modules of the pack exporter. Kept: computing the axes frames from the point empties and writing the kinematics XML
  (format: `HoverHerePhysics/schema/mechanics.yaml`). Dropped: one OBJ per part, re-parenting, applying transforms.
- The export itself is read-only. Recomputing the axes frames (it changes the `*_Empty_Axes_*` transforms) becomes a
  separate button.
- The mechanics nodes are placed below `Mainrotor_Mechanics_Model` / `Tailrotor_Mechanics_Model`, relative to
  `MR_Empty_O` / `TR_Empty_O`; the scripts position that node with `posLH`/`oriLH` as today.
- Consistency check: the rotor empties are authoritative (`Empty_Mainrotor`, z = 0.182387, as in `parameters.yaml`).
  `MR_Empty_O` (z = 0.182) is 0.39 mm lower; the exporter warns when `MR_Empty_O` / `TR_Empty_O` differ from
  `Empty_Mainrotor` / `Empty_Tailrotor` by more than 0.1 mm, so the mechanics origin can be corrected in Blender. It
  does not move anything itself.
- Without mechanics collections the BEMT model uses the default kinematics (Logo600SE_V3) as today.

### 5.9 Pilot figure

- Armature + skinned mesh in `ANIMATION_PILOT_EXPORT` below `Empty_Animation_Pilot` (OH-6: armature `Animation_Pilot`,
  93 bones, mesh `rp_claudia_rigged_002_geo.001`); clips as in table 5.6.
- glTF allows 4 bone influences per vertex; the OH-6 pilot mesh has up to 5. The exporter keeps the 4 strongest and
  normalizes. **[V6]**
- License (no legal advice): the figure is the RenderPeople model *rp_claudia_rigged_002*. The RenderPeople terms
  allow real-time use in computer games (4.1 b) but forbid passing the 3D data on to third parties, also modified
  (4.2 b). A public `.blend` (OH-6.blend contains her 20 MB texture packed) and a downloadable GLB both pass the 3D data
  on. Options **[Q1]**:
  1. The pilot becomes a game asset (built into the game like the transmitter pilot `Pilot/Pilot`); packs contain only
     the seat anchor `Empty_Animation_Pilot` with `hh_crew = claudia` and the stick/pedal clips belong to the game
     asset. In Blender she moves to a private `.blend` that `OH-6.blend` links (File → Link).
  2. Replace her by a figure with a free license (e.g. a MakeHuman/MPFB export, CC0), which can be part of packs.
  3. Ask RenderPeople for written consent.

### 5.10 Booster / afterburner (Bell222 "Airwolf")

- The two afterburner particle systems become one game prefab `afterburner`. The pack places it with two empties
  (`hh_fx = afterburner`, `hh_fx_trigger = booster`) in the setup collection that has the booster.
- Booster sounds: `hh_audio = booster` / `booster_continuous`.
- `booster.posLH`/`oriLH` of the physics can be written from an empty in the same way as the rotors.

### 5.11 Effects provided by the game

The game owns a small effect library (prefabs referenced by `hh_fx`): `afterburner` now, more later. The vortex ring
state particles are dropped (the code in `Helicopter_Main.cs` is removed in a later step).

## 6 Manifest

XML, like the existing `*_information_file.xml` (read with `XmlSerializer`). Shortened example; the exact schema is
fixed together with the exporter.

```xml
<?xml version="1.0"?>
<stru_helicopter_pack format_version="1">
  <id>Logo600SE_V3</id>
  <name>Mikado Logo 600 V3 (6S)</name>
  <author>zulu</author>
  <version>2.1.0</version>
  <date>2026-12-19</date>
  <license>CC-BY-NC-4.0</license>
  <info>The LOGO 600 SE is a special version of the LOGO 600 series with a longer tail boom.</info>
  <parameter_schema_version>1</parameter_schema_version>
  <model>Logo600SE_V3.glb</model>
  <parameter_default>Logo600SE_V3_default_parameter.xml</parameter_default>
  <parameter_geometry>Logo600SE_V3_geometry_parameter.xml</parameter_geometry>
  <mechanics_mainrotor>Logo600SE_V3_mainrotor_mechanics.xml</mechanics_mainrotor>
  <mechanics_tailrotor>Logo600SE_V3_tailrotor_mechanics.xml</mechanics_tailrotor>
  <setups>
    <setup id="000" name="Standard">
      <node>Canopy</node> <node>Canopy_Gummi</node> <node>Fin_rear_large</node> <!-- … -->
      <channel>gear_left_setup_000</channel> <channel>gear_right_setup_000</channel>
    </setup>
    <setup id="003" name="Retractable skids"> <!-- … --> </setup>
  </setups>
  <channels>
    <channel id="gear_left_setup_000" role="gear_left" node="Setup_001_Armature_Skid_Left">
      <clip action="Setup_001_Armature_Skid_Left_Deflection" kind="driven" input="Wheel_Deflection" layer="0" blend="override"/>
    </channel>
    <channel id="gear_right_setup_000" role="gear_right" mirror_of="gear_left_setup_000"/>
  </channels>
</stru_helicopter_pack>
```

## 7 Parameters

- Load order: schema defaults → `<Name>_default_parameter.xml` (hand-tuned) → `<Name>_geometry_parameter.xml`
  (generated, wins for geometry keys) → the user's saved parameter set.
- Generated keys: `posLH`/`oriLH` of `mainrotor`, `tailrotor`, `propeller`, `booster`. This removes the copy step
  from `rotor_export_info.txt`. Contact points of skids/gear stay hand-tuned for now (possible later from empties).
- Geometry keys (decision Q4) always come from the pack: they get a schema flag in `parameters.yaml` (like the
  existing `player_pref`), are shown read-only in the in-game parameter menu and are not taken from saved user sets.
  So a saved set can never keep an outdated `posLH`.
- The manifest declares `parameter_schema_version` (`schema_version` of `parameters.yaml`). Same → load; older →
  migrate (known moves as in `fix_param_xml.py`); newer → message "please update HoverHere".
- Adding a parameter with a default never breaks a pack (missing = default). Only renamed or moved parameters need a
  migration. The exporter runs `hoverhere_params_check` on the pack if it is available.

## 8 Exporter (Blender)

New add-on `HelperFiles/Blender/io_export_helicopter_pack/io_export_hoverhere_pack.py`; the old exporters stay until
the new path has reached parity.

- Output: the pack folder (default `../004_Pack/<Name>/` next to `002_3D_Model`, configurable), not the Unity project.
- glTF settings: GLB, +Y up, apply modifiers, custom properties (extras), punctual lights, materials, images in their
  original format, animations as actions merged by action name, only mapped actions, skins with 4 influences,
  no cameras, no compression for now (later meshopt / KTX2).
- No permanent change of the scene: hidden collections are exported without unhiding them, temporary objects
  (mirrored skids, curve meshes) are removed afterwards, the file is not saved.
- Also runs headless: `blender -b <file>.blend -P io_export_hoverhere_pack.py -- --out <dir>` (batch re-export of all
  helicopters, like `HelperFiles/Blender/render/run_render_heli.bat`).
- Validation, reported in the console and the operator report:
  - error: two actions match one clip rule; a setup references a missing collection; a material with only one of
    `HH_Procedural` / `HH_Baked`, or an `HH_Baked` that is no Principled BSDF;
  - warning: procedural material nodes; more than 4 bone influences; mechanics origin ≠ rotor empty (> 0.1 mm);
    missing textures; absolute paths or paths leaving the repository (links into `HoverHere-Heli-Common` are allowed,
    Blender's own asset libraries such as the essentials brushes are ignored); packed images (licence check);
    texture > 4096 px.

## 9 Unity loader (overview)

- `GltfImport` (glTFast) loads `<Name>.glb` asynchronously; a "Loading helicopter …" message is shown meanwhile.
- Instantiates below a root `<Name>` with the fixed axis compensation **[V1]**, builds the compatibility hierarchy
  (5.2), adds the components (audio sources with presets per role, lights with `Blinking`/`Landing_Lights`, rotor
  trigger boxes with `Helicopter_CollisionDetection`, `RotorBlurController`, effect prefabs, animation adapter),
  applies the setup and loads the parameters (chapter 7).
- glTFast shaders must be included in builds (shader stripping). **[V10]**
- The physics thread only receives numbers (parameters, positions); no Unity object is passed to it.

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
- A release (git tag `vX.Y.Z`) carries the pack zip as attached file; the zip is not part of the git history.
- Catalog `Helicopters/catalog.xml` in the main repository, read via its raw URL: id, name, version, zip URL,
  SHA-256, size, license, minimum game version. New helicopters appear without a game update.
- First start: "Download N helicopters (≈ X MB)? – OK / Later / Choose". Download, progress and unzip reuse the
  scenery code (`IO_Heli_X.cs`), plus checksum test and protection against paths leaving the target folder.

## 11 Source files and licences

- A public `.blend` must not contain packed third-party data (Blender: File → External Data → Report Missing / Unpack).
- Reference images stay external: `OH-6.blend` references `//Images/…` (not packed) – that folder belongs to the
  private repository.
- All paths in a `.blend` are relative; textures lie next to the `.blend` (`//<file>`). `Logo600SE_V3.blend` and
  `NexusXR.blend` were converted on 2026-12-19 (absolute `D:\…`, `F:\…`, `C:\Temp\…` paths and paths leaving the
  repository replaced by `//<file>`; backups `LOGO600SE_V3_backup_20261219.blend`, `NexusXR_backup_20261219.blend`).
  Still missing next to `Logo600SE_V3.blend`: `mesh_Fuselage_normal.png`, `Logo600SE_V3_Tailrotor_yellow_tip.png`
  (and the unused `Logo600SE_V3_Fuselage_AO.png`); next to `NexusXR.blend`: `Nexus_XR_Normal.exr`. The other
  Logo600SE_V3 textures are stand-ins copied from the Unity project until the originals arrive.
- `NexusXR.blend` still references the images `HP0157.0114-GRY*` (from a former folder `Meshy_AI`, probably
  manufacturer product images). No material uses them; they must not be added to the public repository.
- Every repository has `LICENSE.txt` (CC BY-NC 4.0 legal code), a licence section in `README.md` and `CREDITS.md`,
  which lists every third-party or unclear item with origin and licence; unknown origins are marked and replaced
  over time.

## 12 Verification items (pilot: Logo600SE_V3)

| Id | Check |
|---|---|
| V1 | glTFast axis conversion: helicopter, rotors and mechanics match the current scene with the fixed root rotation |
| V2 | Canopy texture swap with the `T` key for setups 000–004 |
| V3 | Mechanics part frames equal the old OBJ parts (servo arms, rods, swashplate move identically) |
| V4 | Legacy additive layers: skid deflection; gear transition + deflection + rolling on a wheeled helicopter |
| V5 | Transparency and sorting of canopy, blades and blur |
| V6 | Pilot skinning with 4 influences (OH-6) |
| V7 | Bezier wires and antennas arrive as meshes |
| V8 | Load time, memory (`Logo600SE_V3_AO.png` is 9.5 MB) and VR draw calls |
| V9 | Mirrored skid equals the current `…_Right Variant` |
| V10 | glTFast shaders survive shader stripping in a player build |

## 13 Decisions and open questions

| Id | Question | Status |
|---|---|---|
| Q1 | Pilot figure: option 1, 2 or 3 of chapter 5.9? | open |
| Q2 | OH-6 doors: which action is used, `Doors_Transition` or `Doors_Transition_002`? | open, checked when OH-6 is converted |
| Q3 | Mechanics origin: `Empty_Mainrotor` (0.182387) or `MR_Empty_O` (0.182)? | `Empty_Mainrotor` is correct (chapter 5.8) |
| Q4 | May the user's saved parameter set override geometry parameters from Blender? | no, always from the pack, read-only in the menu (chapter 7) |
| Q5 | Licence for own models, textures and sounds in the packs | CC BY-NC 4.0 (the game code stays GPLv3; packs are separate data) |
| Q6 | `Armature_WELLE` (17 bones, in no collection) | not needed, ignored (chapter 5.1) |

## 14 Steps

1. Review of this specification; Q1 (pilot) is needed before OH-6, not before Logo600SE_V3.
2. Exporter for Logo600SE_V3 → pack in `004_Pack`.
3. Unity loader next to the current path (switch in the settings), Logo600SE_V3 compared visually and in flight.
4. Parity: setups, animations, lights, audio, blur, mechanics; OH-6 as second helicopter (pilot, doors).
5. Repositories, releases, catalog, first-start download.
6. Remove the old path (scene objects, `Resources` setups, OBJ/FBX exports, old exporters).
